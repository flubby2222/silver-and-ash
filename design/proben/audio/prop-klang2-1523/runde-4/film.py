#!/usr/bin/env python3
"""Film zur Runde 4 von #1523 (hoerprobe-gittertuer-r4.mp4): Bewegung Fassung A aus #1539 (Spielersicht, linke
Bildhaelfte) mit Klang A und Klang B, je zweimal, dann ein angenommener Klang aus #1458 zum Vergleich.

Braucht die WAV aus bauen.py. Film und Vergleich kommen per git show aus den Probe-Branches.
    python design/proben/audio/prop-klang2-1523/runde-4/film.py
Ergaenzt messwerte.md um die Zeitmarken. Ton mit Faktor 0,7 (SoundBoard.MasterVolume).
"""
import importlib.util
import math
import shutil
import subprocess
import sys
import wave
from array import array
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location("film_r1", HERE.parent / "film.py")
F = importlib.util.module_from_spec(spec)
spec.loader.exec_module(F)
spec = importlib.util.spec_from_file_location("messen_r4", HERE / "messen.py")
MS = importlib.util.module_from_spec(spec)
spec.loader.exec_module(MS)
SR, FPS = F.SR, 60
F.TMP = F.REPO / "tmp" / "prop-klang2" / "film-r4"
ZIEL = HERE / "hoerprobe-gittertuer-r4.mp4"
BEWEGUNG = "ad34081c:design/proben/animation/gittertuer-1539/spielersicht-echtzeit.mp4"
VORLAUF, BILDER = 12, 237                # Bilder vor Tick 0, Bilder des Clips
KARTE = 90                               # 1,5 s
FASSUNGEN = (("A", "gleichmäßig", "Tonhöhe fast eben, das Quietschen ist schnell voll da", F.BLAU),
             ("B", "zieht hoch und sackt ab", "knarrt tief an, steigt mit dem Schwung, sinkt vor dem Anschlag", F.ROT))


def samples(bilder):
    return bilder * SR // FPS


def pruefe(marken):
    """Tonspur des fertigen Films zurueckholen und gegen die Ticks messen; Bild auf Schwarz pruefen."""
    F.ffmpeg("-i", str(ZIEL), "-vn", "-ac", "1", "-ar", str(SR), "-c:a", "pcm_s16le", "zurueck.wav")
    x = F.lese(F.TMP / "zurueck.wav")
    zeilen = ["", "Im fertigen Film nachgemessen (Tick ab dem Druck auf F im Bild; Schloss: erster Ton über −45 dBFS, sonst stärkster Pegelsprung):", "",
              "| Stelle | Schloss (6) | Riegel (26) | Boden (36) | Anschlag (122) | zweiter (134) |",
              "|---|---|---|---|---|---|"]
    for name, t in marken:
        if not name.startswith("Klang"):
            continue
        ab = round(t * SR)
        teil = x[ab : ab + 160 * MS.TICK]
        ticks = []
        f = SR // 500                                              # 2 ms
        erster = next(i for i in range(0, len(teil) - f, f // 2) if MS.M.dbfs(MS.M.rms(teil[i : i + f])) > -45)
        for soll in (6, 26, 36, 122, 134):                         # 6: erster Ton ueberhaupt, sonst Pegelsprung
            wo = erster / MS.TICK if soll == 6 else MS.einsatz(teil, soll - 4, soll + 4)[0]
            assert abs(wo - soll) <= 1, (name, soll, wo)
            ticks.append(f"{wo:.1f}")
        zeilen.append(f"| {name.replace(' (Tick 0)', '')} | " + " | ".join(ticks) + " |")
    schwarz = subprocess.run(["ffmpeg", "-hide_banner", "-threads", "2", "-i", str(ZIEL), "-vf",
                              "blackdetect=d=0.05:pix_th=0.10", "-an", "-f", "null", "-"], capture_output=True,
                             text=True, errors="replace", check=True).stderr.count("black_start")
    assert schwarz == 0, schwarz
    strom = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=codec_name,pix_fmt", "-of",
                            "csv=p=0", str(ZIEL)], capture_output=True, text=True, check=True).stdout.split()
    assert strom == ["h264,yuv420p", "aac"] or strom[0].startswith("h264") and "aac" in strom[-1], strom
    spitze = 20 * math.log10(max(map(abs, x)))
    return zeilen + ["", f"Schwarze Abschnitte: {schwarz}. Spuren: {' und '.join(strom)}. Spitze der Tonspur "
                     f"{spitze:.1f} dBFS."]


def main():
    F.TMP.mkdir(parents=True, exist_ok=True)
    F.hole(BEWEGUNG, "bewegung.mp4")
    F.hole(f"{F.ZFILM}/urne-a.mp4", "urne.mp4")
    F.hole(f"{F.ZKLANG}/ton-1.wav", "ton-1.wav")
    F.ffmpeg("-i", "bewegung.mp4", "-vf", f"select='eq(n\\,{VORLAUF + 78})',crop=854:480:0:0,drawbox=x=307:y=0:w=240:h=40:color=black:t=fill",
             "-frames:v", "1",
             "frame.png")
    F.ffmpeg("-ss", "0.2", "-i", "urne.mp4", "-frames:v", "1", "urne.png")
    F.bild("b_tor.png", [("frame.png", "null")])
    F.bild("b_urne.png", [("urne.png", "null")])

    eingaben, ketten, ton, marken = [], [], [], []

    def ton_feld(an):
        return (f"drawbox=x=764:y=48:w=72:h=42:color=0xe0a020:t=fill:enable='{an}',"
                f"drawtext=fontfile='{F.FONT}':textfile=ton_an.txt:fontcolor=black:fontsize=22:x=777:y=58:enable='{an}',")

    def standbild(name, bilder, an=None):
        i = len(ketten)
        eingaben.extend(("-loop", "1", "-framerate", str(FPS), "-t", f"{bilder / FPS:.6f}", "-i", name))
        ketten.append(f"[{i}:v]{ton_feld(an) if an else ''}format=yuv420p,setsar=1[s{i}]")

    def lege(x, bei, gesamt):
        puffer = [0.0] * gesamt
        for k, v in enumerate(x):
            puffer[bei + k] += v * F.MASTER
        return puffer

    for f, kurz, unter, farbe in FASSUNGEN:
        standbild(F.karte(f"k{f}", "b_tor.png", f"Klang {f}  -  {kurz}", unter,
                          "Gittertür auf die Öffnungsbewegung, zweimal  |  Issue #1523, Runde 4", farbe), KARTE)
        ton += [0.0] * samples(KARTE)
        mix = F.lese(HERE / f"gitter-mischung-{f.lower()}.wav")
        for durchgang in (1, 2):
            i = len(ketten)
            (F.TMP / f"tick{i}.txt").write_text(f"Klang {f}    Tick %{{eif:max(n-{VORLAUF},0):d}}", encoding="utf-8")
            (F.TMP / f"unten{i}.txt").write_text(f"Klang {f}: {kurz}   ({durchgang}. Mal)", encoding="utf-8")
            (F.TMP / "ton_an.txt").write_text("TON", encoding="utf-8")
            an = f"between(n,{VORLAUF + 6},{VORLAUF + 146})"
            eingaben.extend(("-i", "bewegung.mp4"))
            ketten.append(
                f"[{i}:v]crop=854:480:0:0,drawbox=x=307:y=0:w=240:h=40:color=black:t=fill,"
                f"drawtext=fontfile='{F.FONT}':textfile=tick{i}.txt:fontcolor=white:fontsize=22:x=(w-tw)/2:y=10,"
                f"drawtext=fontfile='{F.FONT}':textfile=unten{i}.txt:fontcolor=0xffd070:fontsize=22:x=(w-tw)/2:y=418:"
                f"box=1:boxcolor=black@0.75:boxborderw=8,"
                f"{ton_feld(an)}format=yuv420p,setsar=1[s{i}]")
            anfang = len(ton)
            ton += lege(mix, samples(VORLAUF), samples(BILDER))
            marken.append((f"Klang {f}, {durchgang}. Mal (Tick 0)", (anfang + samples(VORLAUF)) / SR))

    urne = F.lese(F.TMP / "ton-1.wav")
    standbild(F.karte("kv", "b_urne.png", "Vergleich: Urne zerbricht", "angenommener Klang aus #1458, zweimal",
                      "gleiche Lautstärke wie im Spiel  |  Issue #1523, Runde 4", F.GRAU), 210,
              f"between(n,30,{30 + round(len(urne) * FPS / SR)})+between(n,120,{120 + round(len(urne) * FPS / SR)})")
    zweimal = lege(urne, samples(30), samples(210))
    for k, v in enumerate(urne):
        zweimal[samples(120) + k] += v * F.MASTER
    marken += [(f"Vergleich Urne, {n}. Mal", (len(ton) + samples(b)) / SR) for n, b in ((1, 30), (2, 120))]
    ton += zweimal

    with wave.open(str(F.TMP / "ton.wav"), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", ""))
        w.writeframes(array("h", (max(-32767, min(32767, round(v * 32767))) for v in ton)).tobytes())
    n = len(ketten)
    kette = ";".join(ketten) + ";" + "".join(f"[s{i}]" for i in range(n)) + f"concat=n={n}:v=1:a=0[v]"
    F.ffmpeg(*eingaben, "-i", "ton.wav", "-filter_complex", kette, "-map", "[v]", "-map", f"{n}:a", "-r", str(FPS),
             "-c:v", "libx264", "-preset", "medium", "-crf", "20", "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a",
             "192k", "-movflags", "+faststart", str(ZIEL))

    pruefung = pruefe(marken)
    zeit = ["## Film", "", f"`{ZIEL.name}`, {len(ton) / SR:.1f} s. Bild: `spielersicht-echtzeit.mp4` aus #1539, "
            "linke Hälfte (Bewegung A). Die Tick-Anzeige oben ist neu beschriftet (Klang A/B statt Bewegung A).", "",
            "| ab s | Stelle |", "|---|---|"] + [f"| {t:.2f} | {n} |" for n, t in marken] + pruefung
    mw = HERE / "messwerte.md"
    alt = mw.read_text(encoding="utf-8").split("\n## Film")[0].rstrip("\n")
    mw.write_text(alt + "\n\n" + "\n".join(zeit) + "\n", encoding="utf-8", newline="\n")
    print("\n".join(zeit))
    shutil.rmtree(F.TMP)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
