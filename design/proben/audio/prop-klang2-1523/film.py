#!/usr/bin/env python3
"""Baut den Hoerprobenfilm zu #1523 (hoerprobe-prop-klang2.mp4): je Klang Modellbild, Beschriftung und Ton.

Braucht die WAV aus bauen.py. Bilder und Vergleichsklaenge kommen per git show aus den Probe-Branches
(props-paket2/3, zerbrechen-klang-1458), Zwischendateien liegen in tmp/prop-klang2 und werden am Ende geloescht.
    python design/proben/audio/prop-klang2-1523/film.py
Ergaenzt messwerte.md um die Zeitmarken. Alle Klaenge mit Faktor 0,7 (SoundBoard.MasterVolume), wie in #1458.
"""
import shutil
import subprocess
import sys
import wave
from array import array
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
TMP = REPO / "tmp" / "prop-klang2" / "film"
ZIEL = HERE / "hoerprobe-prop-klang2.mp4"
SR, FPS, MASTER = 44100, 30, 0.7
ZERB = "3cd30d7f"
P2 = "59d0be7f:design/proben/grafik/props-paket2-1465/runde2/blaetter"
P3 = "5a82f29f:design/proben/grafik/props-paket3-1473/blaetter"           # Kette, Tuer: Runde 1 gilt
P3R2 = "b9180ef6:design/proben/grafik/props-paket3-1473/runde2"           # Strohbett: Runde 2 gilt
ZFILM = f"{ZERB}:design/proben/audio/zerbrechen-1458/filme"
ZKLANG = f"{ZERB}:design/proben/audio/zerbrechen-1458/streuungen"
FONT = r"C\:/Windows/Fonts/arialbd.ttf"
VORN = "crop=330:286:0:24"            # Ansicht "vorn" im Ansichtenblatt
SCHRAEG = "crop=330:286:1005:24"      # Ansicht "schraeg oben"


def ffmpeg(*args):
    subprocess.run(["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", "-threads", "2", *args], check=True,
                   cwd=TMP)


def hole(spez, name):
    """spez = commit:pfad; schreibt die Datei nach tmp."""
    (TMP / name).write_bytes(subprocess.run(["git", "-C", str(REPO), "show", spez], capture_output=True,
                                            check=True).stdout)
    return name


def bild(name, teile, hoehe=370):
    """teile = [(Datei, crop)]; nebeneinander, aufgehellt, hoechstens 854 breit."""
    ein = [a for d, _ in teile for a in ("-i", d)]
    breite = min(854 // len(teile), 560)
    kette = "".join(f"[{i}:v]{c},scale={breite}:{hoehe}:force_original_aspect_ratio=decrease:flags=neighbor,"
                    f"pad={breite}:{hoehe}:(ow-iw)/2:(oh-ih)/2:color=0x100a14,eq=gamma=1.45[p{i}];"
                    for i, (_, c) in enumerate(teile))
    if len(teile) > 1:
        kette += "".join(f"[p{i}]" for i in range(len(teile))) + f"hstack=inputs={len(teile)}"
    else:
        kette += "[p0]null"
    ffmpeg(*ein, "-filter_complex", kette, "-frames:v", "1", name)
    return name


def bilder():
    for n in ("sarkophag_zu", "statue", "altar", "sargstapel", "kohlebecken"):
        hole(f"{P2}/ansicht_{n}.png", f"{n}.png")
    for n in ("eisenkaefig", "haengekette", "gittertuer"):
        hole(f"{P3}/ansicht_{n}.png", f"{n}.png")
    hole(f"{P3R2}/vergleich_r1_r2.png", "vergleich.png")
    for n in ("urne", "fass", "kuerbis"):
        hole(f"{ZFILM}/{n}-a.mp4", f"{n}.mp4")
        ffmpeg("-ss", "0.2", "-i", f"{n}.mp4", "-frames:v", "1", f"{n}_frame.png")
    bild("b_stein.png", [("sarkophag_zu.png", VORN), ("statue.png", VORN), ("altar.png", VORN)])
    bild("b_sarg.png", [("sargstapel.png", VORN), ("sargstapel.png", SCHRAEG)])
    bild("b_stroh.png", [("vergleich.png", "crop=424:285:428:2112")])
    bild("b_eisen.png", [("eisenkaefig.png", VORN), ("kohlebecken.png", VORN)])
    bild("b_kette.png", [("haengekette.png", VORN), ("vergleich.png", "crop=424:285:0:1794")])
    bild("b_tuer.png", [("gittertuer.png", VORN), ("gittertuer.png", SCHRAEG)])
    for n in ("urne", "fass", "kuerbis"):
        bild(f"b_{n}.png", [(f"{n}_frame.png", "null")])


def karte(name, grund, titel, unter, fuss, farbe):
    texte = []
    for i, t in enumerate((titel, unter, fuss)):
        (TMP / f"{name}_{i}.txt").write_text(t, encoding="utf-8")
        texte.append(f"{name}_{i}.txt")
    f = (f"color=c=0x2c2733:s=854x480[g];[g][0:v]overlay=(W-w)/2:78,"
         f"drawbox=x=0:y=0:w=854:h=74:color={farbe}:t=fill,"
         f"drawtext=fontfile='{FONT}':textfile={texte[0]}:fontcolor=white:fontsize=30:x=18:y=11,"
         f"drawtext=fontfile='{FONT}':textfile={texte[1]}:fontcolor=0xe8e0d0:fontsize=19:x=18:y=48,"
         f"drawtext=fontfile='{FONT}':textfile={texte[2]}:fontcolor=0xb8b0c0:fontsize=16:x=18:y=456")
    ffmpeg("-i", grund, "-filter_complex", f, "-frames:v", "1", f"{name}.png")
    return f"{name}.png"


def lese(pfad):
    with wave.open(str(pfad), "rb") as w:
        assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (SR, 1, 2), pfad
        return [v / 32768 for v in array("h", w.readframes(w.getnframes()))]


def mische(x, y):
    n = max(len(x), len(y))
    return [(x[i] if i < len(x) else 0) + (y[i] if i < len(y) else 0) for i in range(n)]


BLAU, ROT, GRAU = "0x2f3f5c", "0x5c2f34", "0x4a4550"
# Familie: (Titel, Bild, (Vergleichsdatei, Vergleichsname, Vergleichsbild), {Fassung: (Unterzeile, [WAV])})
FAMILIEN = [
    ("Stein-Treffer", "b_stein.png", ("ton-1", "Urne zerbricht", "b_urne.png"),
     {"A": ("Sarkophag, Statue, Altar: stumpfer schwerer Schlag", ["stein-a"]),
      "B": ("Sarkophag, Statue, Altar: Abplatzen, Krümel fallen nach", ["stein-b"])}),
    ("Sargstapel zerbricht", "b_sarg.png", ("holz-gross-1", "Fass zerbricht", "b_fass.png"),
     {"A": ("trocken wie das Fass, drei Schübe", ["sargstapel-a"]),
      "B": ("hohle Kisten, mehr Tiefe", ["sargstapel-b"])}),
    ("Strohbett zerfällt", "b_stroh.png", ("weich-1", "Kürbis zerplatzt", "b_kuerbis.png"),
     {"A": ("weich, raschelndes Zusammensacken", ["stroh-a"]),
      "B": ("Gestell bricht, Stroh rutscht nach", ["stroh-b"])}),
    ("Eisen-Treffer", "b_eisen.png", ("ton-1", "Urne zerbricht", "b_urne.png"),
     {"A": ("Käfig, Kohlebecken: massiver tiefer Eisenschlag", ["eisen-a"]),
      "B": ("Käfig, Kohlebecken: Stäbe scheppern kurz nach", ["eisen-b"])}),
    ("Ketten klirren", "b_kette.png", ("ton-1", "Urne zerbricht", "b_urne.png"),
     {"A": ("Hängekette: schwer, schwingt nach", ["kette-a"]),
      "B": ("Kerkerkette: kurzes Rasseln am Boden", ["kette-b"])}),
    ("Gittertür", "b_tuer.png", ("holz-gross-1", "Fass zerbricht", "b_fass.png"),
     {"A": ("aufschließen (Riegel), dann aufschwingen (Angeln ächzen)", ["gitter-schloss-a", "gitter-schwung-a"]),
      "B": ("aufschließen (Schloss fällt), dann aufschwingen (Eisen schleift)", ["gitter-schloss-b", "gitter-schwung-b"])}),
]
VOR, NACH, ZWISCHEN = 0.7, 0.9, 0.45


def segmente():
    """[(Kurzname, Karte, [Samples ...])]"""
    zv = TMP / "klang"
    zv.mkdir(exist_ok=True)
    for _, _, (ref, _, _), _ in FAMILIEN:
        hole(f"{ZKLANG}/{ref}.wav", f"klang/{ref}.wav")
    gesamt = len(FAMILIEN) + 1
    out = []
    for nr, (titel, grund, (ref, refname, refbild), fassungen) in enumerate(FAMILIEN, 1):
        fuss = f"Teil {nr} von {gesamt}  |  Issue #1523"
        k = karte(f"k{nr}v", refbild, f"Vergleich: {refname}", "angenommener Klang aus #1458 (schon abgenommen)",
                  fuss, GRAU)
        out.append((f"Vergleich {refname}", k, [lese(zv / f"{ref}.wav")]))
        for f, (unter, wavs) in fassungen.items():
            k = karte(f"k{nr}{f}", grund, f"Fassung {f}  -  {titel}", unter, fuss, BLAU if f == "A" else ROT)
            out.append((" + ".join(wavs), k, [lese(HERE / f"{w}.wav") for w in wavs]))
    klinge = lese(REPO / "assets" / "audio" / "p1-treffer-1.wav")
    fuss = f"Teil {gesamt} von {gesamt}  |  so klingt es im Spiel: Treffer und Waffe gleichzeitig"
    for klang, titel, grund in (("stein-a", "Stein A", "b_stein.png"), ("stein-b", "Stein B", "b_stein.png"),
                                ("eisen-a", "Eisen A", "b_eisen.png"), ("eisen-b", "Eisen B", "b_eisen.png")):
        k = karte(f"k9{klang}", grund, f"{titel}  mit Klingentreffer", "Waffenklang und Trefferklang zusammen",
                  fuss, BLAU if klang.endswith("a") else ROT)
        out.append((f"{klang} + Klinge", k, [mische(lese(HERE / f"{klang}.wav"), klinge)]))
    return out


def main():
    TMP.mkdir(parents=True, exist_ok=True)
    bilder()
    ton, teile, marken, an = [], [], [], []
    for name, k, klaenge in segmente():
        anfang = len(ton)
        puffer = [0.0] * round(VOR * SR)
        for i, x in enumerate(klaenge):
            if i:
                puffer += [0.0] * round(ZWISCHEN * SR)
            marken.append((name if len(klaenge) == 1 else name.split(" + ")[i], (anfang + len(puffer)) / SR,
                           len(x) / SR))
            an.append(((anfang + len(puffer)) / SR, (anfang + len(puffer) + len(x)) / SR))
            puffer += [v * MASTER for v in x]
        bilderzahl = -(-int((len(puffer) / SR + NACH) * FPS * 1000) // 1000)
        bilderzahl = max(bilderzahl, round(2.0 * FPS))
        puffer += [0.0] * (bilderzahl * SR // FPS - len(puffer))
        ton += puffer
        teile.append((k, bilderzahl))

    with wave.open(str(TMP / "ton.wav"), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", ""))
        w.writeframes(array("h", (max(-32767, min(32767, round(v * 32767))) for v in ton)).tobytes())

    ein = [a for k, n in teile for a in ("-loop", "1", "-framerate", str(FPS), "-t", f"{n / FPS:.6f}", "-i", k)]
    wann = "+".join(f"between(t,{a:.3f},{b:.3f})" for a, b in an)
    (TMP / "ton_an.txt").write_text("TON", encoding="utf-8")
    kette = ("".join(f"[{i}:v]" for i in range(len(teile))) + f"concat=n={len(teile)}:v=1:a=0,"
             f"drawbox=x=764:y=14:w=72:h=46:color=0xe0a020:t=fill:enable='{wann}',"
             f"drawtext=fontfile='{FONT}':textfile=ton_an.txt:fontcolor=black:fontsize=24:x=775:y=25:enable='{wann}',"
             "format=yuv420p[v]")
    ffmpeg(*ein, "-i", "ton.wav", "-filter_complex", kette, "-map", "[v]", "-map",
           f"{len(teile)}:a", "-c:v", "libx264", "-preset", "medium", "-crf", "20", "-pix_fmt", "yuv420p",
           "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", "-shortest", str(ZIEL))

    zeilen = ["## Film", "", f"`{ZIEL.name}`, {len(ton) / SR:.1f} s. Zeitmarken (Beginn des Tons):", "",
              "| ab s | Dauer s | Klang |", "|---|---|---|"]
    zeilen += [f"| {t:.1f} | {d:.2f} | {n} |" for n, t, d in marken]
    mw = HERE / "messwerte.md"
    alt = mw.read_text(encoding="utf-8").split("\n## Film")[0].rstrip("\n")
    mw.write_text(alt + "\n\n" + "\n".join(zeilen) + "\n", encoding="utf-8", newline="\n")
    print("\n".join(zeilen))
    shutil.rmtree(TMP)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
