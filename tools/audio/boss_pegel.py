"""Misst, ob die Bossmusik mit einem Lautstaerke-Faktor zusammen mit Schuessen und Gorms Geraeuschen uebersteuert (#1251).

Aufruf: python boss_pegel.py <assets/audio> [Optionen] [Faktor ...]   (ohne Faktor: 1.41 1.99)

Rechnung wie im Spiel: je Stimme Lautstaerke x Pan-Gesetz von raylib je Kanal (raudio.c, MixAudioFrames: right = (pan+1)/2,
left = 1-right, Gewinn = 0,5*x*(3-x*x); Mitte also 0,6875 je Kanal, Pan +-1 gibt 1 auf der einen Seite), die Summe aller
Stimmen, danach x Master. Dahinter gibt es weder Clamp noch Limiter. Musik: Pan 0 (der Strom setzt nie einen Pan).
Geraeusche im vollen Pegel (SoundBoard.SoundVolume = 1; Abstand daempft nur, der Pan wird beim Abstand kleiner).

Alle Geraeusche eines Falls setzen im selben Sample ein (ausser mit --versatz), und zwar an jeder Stelle des Rasters der
Musikdatei (84 s); je Fall steht die schlechteste Spitze (nach dem
Master, beide Kanaele), die Zahl der Stellen ueber 0 dBFS und der groesste Faktor, bei dem der Fall an keiner Stelle ueber
0 dBFS geht (je Sample ist |f*m + s| <= 1/Master linear in f; Bloecke, die nichts mehr aendern koennen, werden uebersprungen).
Das gilt nur fuer die Rasterstellen: ein Einsatz auf ein beliebiges Sample, ein versetztes zweites Geraeusch oder die
Wandlung auf 48 kHz kann hoeher liegen (Review #1287: gleicher Fall sample-genau etwa +0,5 dBFS, Faktor etwa 1,67). Nur Standardbibliothek und ffmpeg.

Optionen:
  --raster S          Abstand der Einsatzstellen in Sekunden (Standard 0.01)
  --master M          Master-Lautstaerke (Standard 0.7 = SoundBoard.MasterVolume)
  --max-pan P         groesster Pan eines Geraeuschs aus der Lage im Raum (Standard 0.8 = balance.json hearing.maxPan)
  --sound NAME=DATEI  Geraeusch hinzufuegen oder ersetzen (nur die ersten 1,5 s zaehlen)
  --pan NAME=WERT     Pan eines Geraeuschs festlegen, -1..1 (Standard: schuss 0 - eigene Geraeusche liegen in der Mitte,
                      alle anderen +-max-pan; haken: 0, HookHit hat keinen Ort; beide Seiten werden gerechnet und die schlechtere gilt)
  --versatz TICKS     das zweite und jedes weitere Geraeusch setzt so viele Ticks (1/60 s) nach dem ersten ein (Standard 0)
  --fall A+B[+C]      Fall aus Geraeuschnamen (mit Musik), mehrfach; ohne --fall gelten die Standardfaelle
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
    "haken": "p1-gorm-haken-treffer.wav", "wurf": "p1-gorm-ankuendigung-wurf.wav",
}
CASES = ["schuss", "treffer", "kopf", "ansage", "aufschlag", "bruellen", "schuss+treffer", "schuss+kopf", "schuss+aufschlag",
         "schuss+ansage", "schuss+bruellen", "schuss+treffer+aufschlag"]


def law(x):
    """raylib: schneller Sinus-Naeherung 0,5*x*(3-x*x) auf [0..1]."""
    return 0.5 * x * (3.0 - x * x)


def gains(pan):
    """(links, rechts) fuer einen Pan von -1..1."""
    right = (pan + 1.0) / 2.0
    return law(1.0 - right), law(right)


def parse(argv):
    opts = {"raster": 0.01, "master": 0.7, "maxpan": 0.8, "sounds": dict(SOUNDS), "pans": {"schuss": 0.0, "haken": 0.0}, "cases": [], "factors": [], "versatz": 0}
    it = iter(argv)
    for arg in it:
        if arg == "--raster":
            opts["raster"] = float(next(it))
        elif arg == "--master":
            opts["master"] = float(next(it))
        elif arg == "--max-pan":
            opts["maxpan"] = float(next(it))
        elif arg == "--sound":
            name, _, file = next(it).partition("=")
            opts["sounds"][name] = file
        elif arg == "--pan":
            name, _, value = next(it).partition("=")
            opts["pans"][name] = float(value)
        elif arg == "--versatz":
            opts["versatz"] = int(next(it))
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


def music_max(blocks, start):
    """Obergrenze von |Musik| in [start, start+BLOCK) (Schleife)."""
    first, last = start // BLOCK, (start + BLOCK - 1) // BLOCK
    return max(blocks[b % len(blocks)] for b in range(first, last + 1))


def peak_at(music, sound, start, factor):
    n = len(music)
    return max(abs(factor * music[(start + j) % n] + s) for j, s in enumerate(sound))


def worst_peak(chans, offsets, factor, master):
    """chans: je Kanal (Musik, Musik-Bloecke, Geraeusch, Geraeusch-Bloecke). Schlechteste Spitze und Zahl der Stellen ueber 0 dBFS."""
    worst, over = 0.0, 0
    for off in offsets:
        position = 0.0
        for music, mblocks, sound, sblocks in chans:
            for k, smax in enumerate(sblocks):
                if (factor * music_max(mblocks, off + k * BLOCK) + smax) * master <= position:
                    continue
                chunk = sound[k * BLOCK:(k + 1) * BLOCK]
                position = max(position, peak_at(music, chunk, off + k * BLOCK, factor) * master)
        worst = max(worst, position)
        over += position > 1.0
    return worst, over


def largest_factor(chans, offsets, master):
    """Groesster Faktor f mit |f*m + s| * master <= 1 an jeder Stelle (None: das Geraeusch allein ist schon zu laut)."""
    limit = 1 / master
    best = math.inf
    for music, mblocks, sound, sblocks in chans:
        if max(sblocks) > limit:
            return None
        n = len(music)
        for off in offsets:
            for k, smax in enumerate(sblocks):
                mmax = music_max(mblocks, off + k * BLOCK)
                if mmax > 0 and (limit - smax) / mmax >= best:
                    continue
                for j in range(k * BLOCK, min(len(sound), (k + 1) * BLOCK)):
                    m = music[(off + j) % n]
                    if m:
                        best = min(best, (limit - math.copysign(1, m) * sound[j]) / abs(m))
    return best


def db(x):
    return 20 * math.log10(x) if x > 0 else -99.0


def channels_for(music, sounds, parts, pans, versatz=0):
    """Je Kanal: Musik mit Pan-Gesetz (Pan 0), Summe der Geraeusche mit ihrem Pan-Gewinn."""
    mid = gains(0.0)
    delay = {p: (0 if i == 0 else versatz * RATE // 60) for i, p in enumerate(parts)}
    length = max(len(sounds[p]) + delay[p] for p in parts)
    chans = []
    for c in range(2):
        mus = [v * mid[c] for v in music[c]]
        snd = [sum(sounds[p][j - delay[p]] * gains(pans[p])[c] for p in parts if 0 <= j - delay[p] < len(sounds[p])) for j in range(length)]
        chans.append((mus, block_maxima(mus), snd, block_maxima(snd)))
    return chans


def main():
    folder = sys.argv[1]
    opts = parse(sys.argv[2:])
    master = opts["master"]
    stereo = decode(folder, "musik-boss-r43.ogg", 2)
    music = [stereo[0::2], stereo[1::2]]
    step = max(1, round(opts["raster"] * RATE))
    offsets = range(0, len(music[0]), step)
    sounds = {name: decode(folder, file, 1)[:int(SECONDS * RATE)] for name, file in opts["sounds"].items()}
    print(f"Raster {opts['raster']} s ({len(offsets)} Stellen), Master {master}, max. Pan {opts['maxpan']}, Pan-Gesetz von raylib")
    for case in opts["cases"]:
        parts = case.split("+")
        sides = [1, -1] if any(p not in opts["pans"] for p in parts) else [1]
        results = {}
        for side in sides:
            pans = {p: opts["pans"].get(p, side * opts["maxpan"]) for p in parts}
            chans = channels_for(music, sounds, parts, pans, opts["versatz"])
            fmax = largest_factor(chans, offsets, master)
            peaks = {f: worst_peak(chans, offsets, f, master) for f in opts["factors"]}
            results[side] = (fmax, peaks)
        fmax_all = [r[0] for r in results.values()]
        fmax = None if None in fmax_all else min(fmax_all)
        text = "kein Faktor (ein Geraeusch allein ueberschreitet)" if fmax is None else f"{fmax:.3f}"
        print(f"Fall Musik+{case}: groesster Faktor unter 0 dBFS = {text}")
        for factor in opts["factors"]:
            worst, over = max((r[1][factor] for r in results.values()), key=lambda t: t[0])
            print(f"  Faktor {factor}: Spitze {db(worst):+.1f} dBFS, Stellen ueber 0 dBFS: {over}/{len(offsets)}")


main()
