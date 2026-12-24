#!/usr/bin/env python3
"""Film zur Runde 2 von #1523 (hoerprobe-gittertuer-r2.mp4): Gittertuer alt A, neu A, neu B, je zweimal, dann die
Streuungen. Bilder, Karten und ffmpeg-Aufruf aus ../film.py; Ton wie dort mit Faktor 0,7.
    python design/proben/audio/prop-klang2-1523/runde-2/film.py
Ergaenzt messwerte.md um die Zeitmarken.
"""
import importlib.util
import shutil
import sys
import wave
from array import array
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
R1 = HERE.parent
spec = importlib.util.spec_from_file_location("film_r1", R1 / "film.py")
F = importlib.util.module_from_spec(spec)
spec.loader.exec_module(F)
SR, FPS = F.SR, F.FPS
F.TMP = F.REPO / "tmp" / "prop-klang2" / "film-r2"
ZIEL = HERE / "hoerprobe-gittertuer-r2.mp4"
VOR, NACH, ZWISCHEN, NOCHMAL = 0.7, 0.6, 0.3, 0.7

TUER = [("Vergleich: Fassung A aus Runde 1", "Gittertür bisher: ächzt dumpf, stößt dumpf an", F.GRAU, R1, "a"),
        ("Fassung A  -  Gittertür neu", "rostiger Riegel, ein langer Quietscher, Stäbe scheppern", F.BLAU, HERE, "a"),
        ("Fassung B  -  Gittertür neu", "Schloss schlägt an, drei ruckende Quietscher, hartes Scheppern", F.ROT, HERE, "b")]
STREU = [("stein", "Stein-Treffer (angenommen: A)", "b_stein.png"),
         ("sargstapel", "Sargstapel (angenommen: A)", "b_sarg.png"),
         ("stroh", "Strohbett (angenommen: B)", "b_stroh.png"),
         ("eisen", "Eisen-Treffer (angenommen: A)", "b_eisen.png"),
         ("kette", "Kettenklirren (angenommen: A)", "b_kette.png")]


def segmente():
    """[(Karte, [(Name, Zeilentext, Samples, Pause davor)])]"""
    out = []
    for nr, (titel, unter, farbe, ordner, f) in enumerate(TUER, 1):
        k = F.karte(f"t{nr}", "b_tuer.png", titel, unter, "Teil 1: Gittertür, jede Fassung zweimal  |  Issue #1523",
                    farbe)
        schloss, schwung = (F.lese(ordner / f"gitter-{t}-{f}.wav") for t in ("schloss", "schwung"))
        name = ("alt " if ordner == R1 else "neu ") + f.upper()
        teile = []
        for durchgang in (1, 2):
            teile.append((f"{name} Schloss ({durchgang}.)", f"{durchgang}. Mal: aufschließen", schloss,
                          0.0 if durchgang == 1 else NOCHMAL))
            teile.append((f"{name} Schwung ({durchgang}.)", f"{durchgang}. Mal: aufschwingen", schwung, ZWISCHEN))
        out.append((k, teile))
    for nr, (kurz, titel, grund) in enumerate(STREU, 1):
        k = F.karte(f"s{nr}", grund, f"Streuungen  -  {titel}", "vier Varianten für den Einbau, 1 ist die angenommene",
                    f"Teil 2: Streuungen {nr} von {len(STREU)}  |  Issue #1523", F.GRAU)
        out.append((k, [(f"{kurz}-{v}", f"Variante {v} von 4", F.lese(HERE / f"{kurz}-{v}.wav"),
                         0.0 if v == 1 else 0.4) for v in range(1, 5)]))
    return out


def main():
    F.TMP.mkdir(parents=True, exist_ok=True)
    F.bilder()
    ton, karten, marken, zeilen = [], [], [], []
    for k, teile in segmente():
        anfang = len(ton)
        puffer = [0.0] * round(VOR * SR)
        for name, zeile, x, pause in teile:
            puffer += [0.0] * round(pause * SR)
            a = (anfang + len(puffer)) / SR
            puffer += [v * F.MASTER for v in x]
            b = (anfang + len(puffer)) / SR
            marken.append((name, a, b))
            zeilen.append((zeile, a, b))
        bilderzahl = -(-int((len(puffer) / SR + NACH) * FPS * 1000) // 1000)
        puffer += [0.0] * (bilderzahl * SR // FPS - len(puffer))
        ton += puffer
        karten.append((k, bilderzahl))

    with wave.open(str(F.TMP / "ton.wav"), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", ""))
        w.writeframes(array("h", (max(-32767, min(32767, round(v * 32767))) for v in ton)).tobytes())

    ein = [a for k, n in karten for a in ("-loop", "1", "-framerate", str(FPS), "-t", f"{n / FPS:.6f}", "-i", k)]
    wann = "+".join(f"between(t,{a:.3f},{b:.3f})" for _, a, b in marken)
    (F.TMP / "ton_an.txt").write_text("TON", encoding="utf-8")
    kette = ("".join(f"[{i}:v]" for i in range(len(karten))) + f"concat=n={len(karten)}:v=1:a=0,"
             f"drawbox=x=764:y=14:w=72:h=46:color=0xe0a020:t=fill:enable='{wann}',"
             f"drawtext=fontfile='{F.FONT}':textfile=ton_an.txt:fontcolor=black:fontsize=24:x=775:y=25:enable='{wann}'")
    # Zeile unten: was gerade laeuft (gleiche Texte teilen sich einen Filter)
    nach_text = {}
    for zeile, a, b in zeilen:
        nach_text.setdefault(zeile, []).append(f"between(t,{a:.3f},{b:.3f})")
    for i, (zeile, spannen) in enumerate(nach_text.items()):
        (F.TMP / f"z{i}.txt").write_text(zeile, encoding="utf-8")
        kette += (f",drawtext=fontfile='{F.FONT}':textfile=z{i}.txt:fontcolor=0xffd070:fontsize=24:x=(w-tw)/2:y=424:"
                  f"enable='{'+'.join(spannen)}'")
    kette += ",format=yuv420p[v]"
    F.ffmpeg(*ein, "-i", "ton.wav", "-filter_complex", kette, "-map", "[v]", "-map", f"{len(karten)}:a", "-c:v",
             "libx264", "-preset", "medium", "-crf", "20", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k",
             "-movflags", "+faststart", "-shortest", str(ZIEL))

    zeit = ["## Film", "", f"`{ZIEL.name}`, {len(ton) / SR:.1f} s. Zeitmarken (Beginn und Ende des Tons):", "",
            "| ab s | bis s | Klang |", "|---|---|---|"] + [f"| {a:.1f} | {b:.1f} | {n} |" for n, a, b in marken]
    mw = HERE / "messwerte.md"
    alt = mw.read_text(encoding="utf-8").split("\n## Film")[0].rstrip("\n")
    mw.write_text(alt + "\n\n" + "\n".join(zeit) + "\n", encoding="utf-8", newline="\n")
    print("\n".join(zeit))
    shutil.rmtree(F.TMP)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
