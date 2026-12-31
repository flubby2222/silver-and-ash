"""Film zur Hoerprobe (#1581): die Spielersicht aus 7 m aus dem Film der Bewegungsprobe (Runde 5) mit den Klaengen.

    python design/proben/audio/ghul-sprung-1581/film.py <r5-ghul-sprung.mp4> <ziel.mp4>

Fuenf Abschnitte zu je 3,5 s: heutiges Ausholen zum Vergleich, a, b (alle Treffer), dann a und b mit Sprung daneben.
Ton wie im Spiel: Katakomben-Musik, Ansage mit der Lautstaerke aus 7 m, beim Treffer der Schmerz des Jaegers.
Die Bildnummern folgen dem Schnitt von film5.py auf chore/ghul-sprung-probe-1581 (60 Bilder je Sekunde, ein Bild je
Tick, je Abschnitt 122 Ticks Lauf vor der Ansage).
"""
import argparse
import math
import subprocess
import sys
import tempfile
import wave
from array import array
from pathlib import Path

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
import bauen as B  # noqa: E402  setzt auch die Arbeitsordner auf tmp/t

KF = B.KF
SR = KF.SR
TREFFER_7M, DANEBEN_7M = 1564 + 122, 1880 + 122   # Bild im Quellfilm, in dem die Ansage beginnt
VOR, LANG = 60, 210                                # Ticks je Abschnitt vor der Ansage und insgesamt
TREFFER_TICK = 66
FONT = r"C\:/Windows/Fonts/arialbd.ttf"

ABSCHNITTE = [  # (Klang, Ansagebild, Treffer, Zeichen, Zeile 1, Zeile 2)
    (B.AUSHOLEN, TREFFER_7M, True, "heute", "Zum Vergleich: heutiges Ausholen (Hieb)",
     "So klingt der Ghul heute vor dem Schlag, hier unter den Sprung gelegt"),
    (B.HIER / "ghul-sprung-a.wav", TREFFER_7M, True, "A", "Knurren, das hochzieht",
     "Sofort da, steigt bis zum Absprung und reißt dort ab"),
    (B.HIER / "ghul-sprung-b.wav", TREFFER_7M, True, "B", "Rasseln, das schneller wird",
     "Sofort da, die Stöße werden bis zum Absprung dichter und reißen ab"),
    (B.HIER / "ghul-sprung-a.wav", DANEBEN_7M, False, "A", "Noch einmal, diesmal springt er daneben",
     "Knurren, das hochzieht"),
    (B.HIER / "ghul-sprung-b.wav", DANEBEN_7M, False, "B", "Noch einmal, diesmal springt er daneben",
     "Rasseln, das schneller wird"),
]


def ton():
    """Stereo-Spuren des ganzen Films, nachgebildet wie SoundPlayer (tools/audio/klangfilm.py)."""
    ereignisse = []
    for nr, (klang, _, treffer, *_rest) in enumerate(ABSCHNITTE):
        ansage = (nr * LANG + VOR) / 60.0
        ereignisse.append({"name": str(klang), "start": ansage, "laut": B.ANSAGE_LAUT, "richtung": 0.0, "ende": None,
                           "blende": 0.0})
        if treffer:
            ereignisse.append({"name": "p1-schmerz.wav", "start": ansage + TREFFER_TICK / 60.0, "laut": B.KLANG,
                               "richtung": 0.0, "ende": None, "blende": 0.0})
    laenge = len(ABSCHNITTE) * LANG * SR // 60
    links, rechts = KF.spur(ereignisse, laenge)
    ab = round(B.MUSIK_AB * SR)
    musik = KF.musik(ab + laenge)[0][ab:]
    return (array("f", map(sum, zip(links, musik))), array("f", map(sum, zip(rechts, musik))))


def schreibe_wav(pfad, links, rechts):
    with wave.open(str(pfad), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(array("h", (max(-32768, min(32767, round(v * 32767))) for paar in zip(links, rechts) for v in paar)).tobytes())


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("quelle")
    p.add_argument("ziel")
    a = p.parse_args()
    links, rechts = ton()
    spitze = 20 * math.log10(max(max(abs(v) for v in links), max(abs(v) for v in rechts)) + 1e-12)
    with tempfile.TemporaryDirectory() as t:
        wav = Path(t) / "ton.wav"
        schreibe_wav(wav, links, rechts)
        kette = f"[0:v]split={len(ABSCHNITTE)}" + "".join(f"[q{i}]" for i in range(len(ABSCHNITTE))) + ";"
        for i, (_, ansage, _, zeichen, eins, zwei) in enumerate(ABSCHNITTE):
            for name, text in (("z", zeichen), ("o", eins), ("u", zwei)):
                (Path(t) / f"{name}{i}.txt").write_text(text, encoding="utf-8")
            links_x = 170 if zeichen == "heute" else 110
            zeichen_gr = 44 if zeichen == "heute" else 80
            text = f"drawtext=fontfile='{FONT}':expansion=none:textfile="
            kette += (f"[q{i}]trim=start_frame={ansage - VOR}:end_frame={ansage - VOR + LANG},setpts=PTS-STARTPTS,"
                      f"crop=1280:720:0:0,pad=1280:860:0:0:color=0x14101a,"
                      f"{text}z{i}.txt:fontsize={zeichen_gr}:fontcolor=0xffc860:x=24:y=720+(140-th)/2,"
                      f"{text}o{i}.txt:fontsize=34:fontcolor=white:x={links_x}:y=748,"
                      f"{text}u{i}.txt:fontsize=24:fontcolor=0xe8e0d0:x={links_x}:y=806,"
                      # Balken am oberen Rand, solange die Ansage laeuft (Tick 0 bis 42)
                      f"drawbox=x=0:y=0:w=1280:h=8:color=0xffc860:t=fill:enable='between(n,{VOR},{VOR + 41})'[v{i}];")
        kette += "".join(f"[v{i}]" for i in range(len(ABSCHNITTE))) + f"concat=n={len(ABSCHNITTE)}:v=1:a=0[v]"
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-nostdin", "-threads", "2", "-i", str(Path(a.quelle).resolve()),
                        "-i", str(wav), "-filter_complex", kette, "-map", "[v]", "-map", "1:a", "-fps_mode", "passthrough",
                        "-c:v", "libx264", "-preset", "medium", "-crf", "20", "-pix_fmt", "yuv420p", "-c:a", "aac",
                        "-b:a", "192k", "-movflags", "+faststart", str(Path(a.ziel).resolve())], check=True, cwd=t,
                       timeout=900)
    print(f"{a.ziel}: {len(ABSCHNITTE)} Abschnitte, {len(ABSCHNITTE) * LANG / 60:.1f} s, Spitze der Mischung {spitze:.1f} dBFS, "
          f"{Path(a.ziel).stat().st_size / 1e6:.1f} MB")


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
