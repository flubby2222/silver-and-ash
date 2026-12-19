"""Misst, ob die Bossmusik mit einem Lautstaerke-Faktor zusammen mit Schuessen und Gorms Geraeuschen uebersteuert (#1251).

Aufruf: python boss_pegel.py <assets/audio> [Optionen] [Faktor ...]   (ohne Faktor: 1.41 1.99)

Rechnung wie im Mischer: Musik x Faktor + Geraeusche im vollen Pegel (SoundBoard.SoundVolume = 1), alles x Master. Jedes
Geraeusch setzt an jeder Stelle des Rasters der 40-s-Schleife ein; je Fall steht die schlechteste Spitze (nach dem
Master), die Zahl der Stellen ueber 0 dBFS und der groesste Faktor, bei dem der Fall an keiner Stelle ueber 0 dBFS geht
(exakt: je Sample ist die Bedingung |f*m + s| <= 1/Master linear in f; Bloecke, die nichts mehr ändern koennen, werden
uebersprungen). Nur Standardbibliothek und ffmpeg.

Optionen:
  --raster S        Abstand der Einsatzstellen in Sekunden (Standard 0.01)
  --master M        Master-Lautstaerke (Standard 0.7 = SoundBoard.MasterVolume)
  --sound NAME=DATEI  Geraeusch hinzufuegen oder ersetzen (DATEI in der Audio-Ordner, nur die ersten 1,5 s zaehlen)
  --fall A+B[+C]    Fall aus Geraeuschnamen (mit Musik), mehrfach; ohne --fall gelten die Standardfaelle unten
  --mitte-daempfung G  zusaetzliche, UNBELEGTE Reihe: alles x G (Vermutung: raylib daempft mittig gepannte Stimmen auf
                    0,6875); Standard 1 = keine zweite Reihe
Standardgeraeusche: schuss, treffer, kopf, ansage, aufschlag, bruellen (alle Dateien p1-*).
"""
import array
import math
import subprocess
import sys

BLOCK = 441
SECONDS = 1.5
RATE = 44100
SOUNDS = {
    "schuss": "p1-schuss-1.wav", "treffer": "p1-gorm-treffer-2.wav", "kopf": "p1-gorm-treffer-kopf.wav",
    "ansage": "p1-gorm-ankuendigung-schwung.wav", "aufschlag": "p1-gorm-aufschlag.wav", "bruellen": "p1-gorm-bruellen.wav",
}
CASES = ["schuss", "treffer", "kopf", "ansage", "aufschlag", "bruellen", "schuss+treffer", "schuss+kopf", "schuss+aufschlag",
         "schuss+ansage", "schuss+bruellen", "schuss+treffer+aufschlag"]


def parse(argv):
    opts = {"raster": 0.01, "master": 0.7, "mitte": 1.0, "sounds": dict(SOUNDS), "cases": [], "factors": []}
    it = iter(argv[1:])
    for arg in it:
        if arg == "--raster":
            opts["raster"] = float(next(it))
        elif arg == "--master":
            opts["master"] = float(next(it))
        elif arg == "--mitte-daempfung":
            opts["mitte"] = float(next(it))
        elif arg == "--sound":
            name, _, file = next(it).partition("=")
            opts["sounds"][name] = file
        elif arg == "--fall":
            opts["cases"].append(next(it))
        else:
            opts["factors"].append(float(arg))
    opts["cases"] = opts["cases"] or CASES
    opts["factors"] = opts["factors"] or [1.41, 1.99]
    return opts


def decode(folder, name, channels):
    raw = subprocess.run(["ffmpeg", "-v", "quiet", "-i", f"{folder}/{name}", "-f", "s16le", "-ac", str(channels), "-ar", str(RATE), "-"],
                         capture_output=True, check=True).stdout
    samples = array.array("h")
    samples.frombytes(raw)
    return [v / 32768 for v in samples]


def block_maxima(values):
    return [max(abs(v) for v in values[i:i + BLOCK]) for i in range(0, len(values), BLOCK)]


def music_max(blocks, start, count):
    """Obergrenze von |Musik| in [start, start+count) (Schleife)."""
    first, last = start // BLOCK, (start + count - 1) // BLOCK
    return max(blocks[b % len(blocks)] for b in range(first, last + 1))


def peak_at(channels, sound, offset, factor):
    """Genaue Spitze der Summe (Musik x Faktor + Geraeusch) in beiden Kanaelen ab dem Frame offset."""
    peak = 0.0
    for music in channels:
        n = len(music)
        for j, s in enumerate(sound):
            peak = max(peak, abs(factor * music[(offset + j) % n] + s))
    return peak


def worst_peak(channels, blocks, sound, sblocks, offsets, factor, master):
    worst, over = 0.0, 0
    for off in offsets:
        position = 0.0
        for k, smax in enumerate(sblocks):
            bound = (factor * max(music_max(b, off + k * BLOCK, BLOCK) for b in blocks) + smax) * master
            if bound <= position:
                continue
            chunk = sound[k * BLOCK:(k + 1) * BLOCK]
            position = max(position, peak_at(channels, chunk, off + k * BLOCK, factor) * master)
        worst = max(worst, position)
        over += position > 1.0
    return worst, over


def largest_factor(channels, blocks, sound, sblocks, offsets, master):
    """Groesster Faktor f, bei dem |f*m + s| * master <= 1 an jeder Stelle gilt (None: schon das Geraeusch allein zu laut)."""
    limit = 1 / master
    if max(sblocks) > limit:
        return None
    best = math.inf
    for off in offsets:
        for k, smax in enumerate(sblocks):
            mmax = max(music_max(b, off + k * BLOCK, BLOCK) for b in blocks)
            if mmax > 0 and (limit - smax) / mmax >= best:
                continue
            for music in channels:
                n = len(music)
                for j in range(k * BLOCK, min(len(sound), (k + 1) * BLOCK)):
                    m = music[(off + j) % n]
                    if m:
                        best = min(best, (limit - math.copysign(1, m) * sound[j]) / abs(m))
    return best


def db(x):
    return 20 * math.log10(x) if x > 0 else -99.0


def main():
    folder = sys.argv[1]
    opts = parse(sys.argv[1:])
    master = opts["master"]
    stereo = decode(folder, "musik-boss-r43.ogg", 2)
    channels = [stereo[0::2], stereo[1::2]]
    blocks = [block_maxima(c) for c in channels]
    step = max(1, round(opts["raster"] * RATE))
    offsets = range(0, len(channels[0]), step)
    sounds = {name: decode(folder, file, 1)[:int(SECONDS * RATE)] for name, file in opts["sounds"].items()}
    print(f"Raster {opts['raster']} s ({len(offsets)} Stellen), Master {master}")
    for case in opts["cases"]:
        parts = case.split("+")
        sound = [sum(sounds[p][j] for p in parts if j < len(sounds[p])) for j in range(max(len(sounds[p]) for p in parts))]
        sblocks = block_maxima(sound)
        fmax = largest_factor(channels, blocks, sound, sblocks, offsets, master)
        text = "kein Faktor (das Geraeusch allein ueberschreitet)" if fmax is None else f"{fmax:.3f}"
        print(f"Fall Musik+{case}: groesster Faktor unter 0 dBFS (ohne Pan-Daempfung) = {text}")
        for factor in opts["factors"]:
            worst, over = worst_peak(channels, blocks, sound, sblocks, offsets, factor, master)
            line = f"  Faktor {factor}: Spitze {db(worst):+.1f} dBFS, Stellen ueber 0 dBFS: {over}/{len(offsets)}"
            if opts["mitte"] != 1.0:
                line += f"; [UNBELEGT, alles x {opts['mitte']}] Spitze {db(worst * opts['mitte']):+.1f} dBFS"
            print(line)


main()
