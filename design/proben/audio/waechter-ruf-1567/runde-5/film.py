"""Hoerprobenfilm der Runde 5 (#1567): heute, L, M nacheinander, je erst der Ruf allein zur Bewegung, dann im Kampf.

    dotnet run tools/clip-sounds.cs -- --out tmp/film crypt-warden-summon crypt-warden-summon-fight
    python -B film.py <Ordner mit den csv> <Ordner mit ruf-fertig-*.mp4 und ruf-kampf-*.mp4> <ziel.mp4>

Die Bilder stammen aus den abgenommenen Filmen des Einbaus (Stand b50acaefe): die ersten 161 Bilder von ruf-fertig sind
die Szene crypt-warden-summon, ruf-kampf ist crypt-warden-summon-fight. Der Ton wird neu gemischt wie in
tools/audio/klangfilm.py (Lautstaerke aus SoundCues x MasterVolume 0,7); nur die Datei des Rufs wird ausgetauscht.
"Allein": nur der Ruf, ohne Musik und ohne andere Klaenge. "Im Kampf": alle Klaenge und die Katakomben-Musik.
Gerechnet wird auch, wie nah der nachgemischte heutige Kampfton am Ton des abgenommenen Films liegt.
"""
import subprocess
import sys
import tempfile
import wave
from array import array
from pathlib import Path

HIER = Path(__file__).resolve().parent
STAMM = HIER.parents[4]
sys.path.insert(0, str(STAMM / "tools" / "audio"))
import klangfilm as k  # noqa: E402

SR = k.SR
RUF = "waechter-ruf.wav"
BILDER = {"summon": 161, "summon-fight": 361}           # Bilder je Szene, 30 je Sekunde
FASSUNGEN = (("HEUTE", "so wie im Spiel", None), ("L", "leicht dumpfer", HIER / "r5-l-ruf.wav"),
             ("M", "deutlich dumpfer", HIER / "r5-m-ruf.wav"))
SCHRIFT = "C\\:/Windows/Fonts/arialbd.ttf"


def mische(csv, bilder, nur_ruf, musik):
    alle, _ = k.einsaetze(csv)
    if nur_ruf:
        alle = [e for e in alle if e["name"] == RUF]
    laenge = round(bilder / 30 * SR)
    links, rechts = k.spur(alle, laenge)
    if musik:
        m = k.musik(laenge)[0]
        links = array("f", (v + w for v, w in zip(links, m)))
        rechts = array("f", (v + w for v, w in zip(rechts, m)))
    return links, rechts


def gleichlauf(film, links, rechts):
    """Korrelation des nachgemischten Tons mit dem Ton eines Films (beide als Summe mono)."""
    roh = subprocess.run(["ffmpeg", "-v", "error", "-i", str(film), "-ac", "2", "-ar", str(SR), "-f", "s16le", "-"],
                         capture_output=True, check=True, timeout=120).stdout
    f = array("h", roh)
    a = [f[2 * i] + f[2 * i + 1] for i in range(len(f) // 2)]
    b = [l + r for l, r in zip(links, rechts)]
    n = min(len(a), len(b))
    beste = 0.0
    for v in range(-2400, 2401, 16):                     # der AAC-Ton kann um wenige ms versetzt liegen
        xy = sum(a[i + v] * b[i] for i in range(2400, n - 2400, 7))
        xx = sum(a[i + v] ** 2 for i in range(2400, n - 2400, 7))
        yy = sum(b[i] ** 2 for i in range(2400, n - 2400, 7))
        beste = max(beste, xy / (xx * yy) ** 0.5)
    return beste


def main():
    meldungen, filme, ziel = (Path(a).resolve() for a in sys.argv[1:4])
    fertig, kampf = next(filme.glob("ruf-fertig-*.mp4")), next(filme.glob("ruf-kampf-*.mp4"))
    csv = {n: meldungen / f"crypt-warden-{n}.csv" for n in BILDER}
    ton = array("h")
    spitze = 0.0
    k.lies(RUF)
    heute = k._geladen[RUF]
    for name, _, datei in FASSUNGEN:
        if datei:
            with wave.open(str(datei), "rb") as w:
                k._geladen[RUF] = array("h", w.readframes(w.getnframes()))
        else:
            k._geladen[RUF] = heute
        for szene, nur_ruf, musik in (("summon", True, False), ("summon-fight", False, True)):
            links, rechts = mische(csv[szene], BILDER[szene], nur_ruf, musik)
            if not datei and szene == "summon-fight":
                print(f"Gleichlauf heute nachgemischt gegen Ton von {kampf.name}: {gleichlauf(kampf, links, rechts):.3f}")
            spitze = max(spitze, max(map(abs, links)), max(map(abs, rechts)))
            ton.extend(max(-32768, min(32767, round(v * 32767))) for paar in zip(links, rechts) for v in paar)
    print(f"Spitze im Film: {20 * __import__('math').log10(spitze):.1f} dBFS")

    teile, namen = [], []
    for eingang, bilder in ((0, BILDER["summon"]), (1, BILDER["summon-fight"])):
        teile.append(f"[{eingang}:v]trim=end_frame={bilder},setpts=PTS-STARTPTS,split=3"
                     + "".join(f"[q{eingang}{i}]" for i in range(3)))
    for i, (name, art, _) in enumerate(FASSUNGEN):
        for eingang, wo in ((0, "Ruf allein"), (1, "im Kampf")):
            teile.append(
                f"[q{eingang}{i}]drawtext=fontfile='{SCHRIFT}':text='{name}':fontsize=110:fontcolor=white:box=1:"
                f"boxcolor=black@0.65:boxborderw=18:x=40:y=36,"
                f"drawtext=fontfile='{SCHRIFT}':text='{art} - {wo}':fontsize=44:fontcolor=white:box=1:"
                f"boxcolor=black@0.65:boxborderw=12:x=40:y=184[v{i}{eingang}]")
            namen.append(f"[v{i}{eingang}]")
    teile.append("".join(namen) + "concat=n=6:v=1:a=0[v]")

    with tempfile.TemporaryDirectory() as ordner:
        wav = Path(ordner) / "ton.wav"
        with wave.open(str(wav), "wb") as w:
            w.setnchannels(2)
            w.setsampwidth(2)
            w.setframerate(SR)
            w.writeframes(ton)
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", str(fertig), "-i", str(kampf), "-i", str(wav),
                        "-filter_complex", ";".join(teile), "-map", "[v]", "-map", "2:a", "-r", "30", "-c:v", "libx264",
                        "-preset", "veryfast", "-crf", "23", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k",
                        "-threads", "2", str(ziel)], check=True, timeout=600)
    print(f"{ziel.name}: {ziel.stat().st_size / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
