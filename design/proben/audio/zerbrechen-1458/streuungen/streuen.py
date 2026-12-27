#!/usr/bin/env python3
"""Streuungen der gewählten Zerbrech-Klänge (#1458): Fassung 1 ist der gewählte Klang, 2 bis 4 sind die Streuungen.

Nur Python-Standardbibliothek und ffmpeg. Aufruf:
    python design/proben/audio/zerbrechen-1458/streuungen/streuen.py

holz-gross (Fass) und holz-klein (Eimer, Stuhl) kommen aus astra_bruch.py (Fassung c von Astra),
ton (Urne) und weich (Kürbis) aus ../bauen.py (Fassung B). Feste Seeds, zwei Läufe sind bytegleich.
Was streut: Einsatz und Stärke der Bruchstücke nach dem Bruch, Verteilung der Splitter (neuer Seed), Tonhöhe.
Was bleibt: Treffer bei Sample 0, Bruch-Zeitpunkt, Aufbau, Länge, Pegel.
"""
import hashlib
import math
import random
import struct
import subprocess
import sys
import wave
from array import array
from pathlib import Path

sys.dont_write_bytecode = True
HIER = Path(__file__).resolve().parent
REPO = HIER.parents[4]
sys.path[:0] = [str(HIER), str(HIER.parent)]
import astra_bruch as astra  # noqa: E402
import bauen as b  # noqa: E402

SR = b.SR
PAUSE = 0.8
# Fassung -> Tonhöhe (Faktor). Höchstens gut ein Halbton.
TONHOEHE = {2: 0.94, 3: 1.06, 4: 0.97}
# Prüfsumme der gewählten Originale: Astra aus b1f6f60a, B aus ../wav.sha256
ORIGINAL = {"holz-gross": "holz-gross-c", "holz-klein": "holz-klein-c", "ton": "ton-b", "weich": "weich-b"}
ASTRA_SHA = {"holz-gross": "fe7851af97894ddb4ee0f949031358ad82d3769579db327d9dbf1bfb87c1924b", "holz-klein": "7fcf8e7339414101b1d6618f2469c021b1e5fb8a09d06dda93d91db8477db4be"}
EIGENE = {"ton": (b.ton_b, -16.0, 14586, 1), "weich": (b.weich_b, -16.5, 14588, 4)}
# Waffen des Spiels (Standard-Klangpaket 1), dazu die alten Klänge nur für die Tabelle
WAFFEN = {"Klinge": "p1-treffer-1", "Pistole": "p1-schuss-1", "Axttreffer": "axt-treffer-hart"}
WEITERE = ["p1-treffer-2", "p1-treffer-3", "p1-schuss-2", "p1-schuss-3", "axt-treffer-fleisch", "klinge-1", "pistole",
           "saeule-bruch"]
NAMEN = {"holz-gross": "Fass", "holz-klein": "Eimer/Stuhl", "ton": "Urne", "weich": "Kürbis"}
MASTER = 0.7  # SoundBoard.MasterVolume

ORIGINALE = {"stoss": b.stoss, "moden": b.moden, "wumms": b.wumms, "setze": b.setze}


def db(v):
    return 20 * math.log10(v) if v > 1e-10 else -200.0


def lesen(pfad):
    with wave.open(str(pfad), "rb") as w:
        assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (SR, 1, 2), pfad
        return [v / 32768 for v in array("h", w.readframes(w.getnframes()))]


def schreibe_roh(pfad, x):
    with wave.open(str(pfad), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", ""))
        w.writeframes(x.tobytes())


def eigene(name, fassung):
    """ton-b / weich-b mit gestreuten Einsätzen, Stärken und Tonhöhe. Fassung 1 = unverändert."""
    bau, ziel_db, seed, bruch = EIGENE[name]
    if fassung == 1:
        return b.abschluss(bau(), ziel_db)
    seed = seed * 100 + fassung
    p = TONHOEHE[fassung]
    v = random.Random(seed * 10 + 7)

    def setze(ziel, stueck, tick, gain, rng=None, streu=0.0):
        if tick > bruch:  # Treffer und Bruch-Einsatz bleiben liegen
            tick += v.uniform(-0.5, 0.5) if tick < 8 else v.uniform(-1.4, 1.4)
            gain *= v.uniform(0.75, 1.3)
        ORIGINALE["setze"](ziel, stueck, tick, gain, rng, streu)

    b.setze = setze
    b.stoss = lambda rng, dauer, f, *a, **k: ORIGINALE["stoss"](rng, dauer, f * p, *a, **k)
    b.moden = lambda rng, teile, *a, **k: ORIGINALE["moden"](rng, [(f * p, t, g) for f, t, g in teile], *a, **k)
    b.wumms = lambda f0, f1, *a, **k: ORIGINALE["wumms"](f0 * p, f1 * p, *a, **k)
    try:
        roh = bau(seed)
    finally:
        for n, f in ORIGINALE.items():
            setattr(b, n, f)
    return abschluss_fest(roh, ziel_db, len(b.abschluss(bau(), ziel_db)))


def abschluss_fest(x, ziel_db, laenge):
    """Wie b.abschluss, aber auf die Länge des Originals."""
    x = b.s.pad(b.s.svf(x, 45, 0.707, "hp"), laenge)
    x = b.s.normalize(b.s.fade_edges(x, 1.0, 110.0), 1.0)
    drive = 0.8
    while True:
        y = [math.tanh(v * drive) / math.tanh(drive) for v in x]
        g = b.s.lin(ziel_db) / b.lautestes(y)
        if b.s.db(g) <= b.HOECHSTE_SPITZE or drive > 6.0:
            return b.s.scale(y, g)
        drive += 0.3


def baue(name, fassung, pfad):
    if name in EIGENE:
        b.schreibe(pfad, eigene(name, fassung))
        return
    if fassung == 1:
        schreibe_roh(pfad, astra.synth(name))
        return
    original = astra.loud([v / 32768 for v in astra.synth(name)])
    schreibe_roh(pfad, astra.synth(name, {"seed": astra.SEED_C[name] * 100 + fassung, "tonhoehe": TONHOEHE[fassung],
                                          "ziel": db(original), "spitze": 0.75}))


def fenster(x, dauer=0.1):
    f = int(SR * dauer)
    s = best = sum(v * v for v in x[:f])
    for a, c in zip(x, x[f:]):
        s += c * c - a * a
        best = max(best, s)
    return db(math.sqrt(best / f))


def huelle(x):
    f = SR // 100
    return [max(-60.0, db(math.sqrt(sum(v * v for v in x[i:i + f]) / f))) for i in range(0, len(x) - f, f)]


def unterschied(x, y):
    """Mittlerer Abstand der 10-ms-Hüllkurven in dB (nur wo eine von beiden über -60 dBFS liegt)."""
    d = [abs(a - c) for a, c in zip(huelle(x), huelle(y)) if a > -60 or c > -60]
    return sum(d) / len(d)


def schreibe_folge(pfad, stuecke, faktor=1.0):
    """stuecke = [(Name, Samples)]; gibt die Zeitmarken zurück."""
    alle, marken = [], []
    for name, x in stuecke:
        marken.append((name, len(alle) / SR, (len(alle) + len(x)) / SR))
        alle += [v * faktor for v in x] + [0.0] * int(SR * PAUSE)
    del alle[-int(SR * PAUSE):]
    # Hördateien als AAC in mp4, damit das Repository schlank bleibt
    pcm = array("h", (max(-32768, min(32767, round(v * 32768))) for v in alle)).tobytes()
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "s16le", "-ar", str(SR), "-ac", "1", "-i", "-", "-c:a", "aac",
                    "-b:a", "192k", "-flags:a", "+bitexact", "-fflags", "+bitexact", str(pfad)], input=pcm, check=True)
    return marken


def mische(x, y):
    n = max(len(x), len(y))
    return [(x[i] if i < len(x) else 0) + (y[i] if i < len(y) else 0) for i in range(n)]


def bild(namen, ziel):
    """Ein Bild je Klang: die vier Fassungen als Spektrogramme übereinander."""
    ein = [a for n in namen for a in ("-i", str(HIER / f"{n}.wav"))]
    kette = "".join(f"[{i}:a]apad=whole_dur=1,showspectrumpic=s=560x150:legend=0:scale=log[s{i}];" for i in range(4))
    kette += "[s0][s1][s2][s3]vstack=inputs=4"
    subprocess.run(["ffmpeg", "-y", "-v", "error", *ein, "-filter_complex", kette, "-frames:v", "1", str(ziel)],
                   check=True)


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    (HIER / "bilder").mkdir(exist_ok=True)
    klang, summen, zeilen = {}, [], []
    for name, quelle in ORIGINAL.items():
        for fassung in range(1, 5):
            pfad = HIER / f"{name}-{fassung}.wav"
            baue(name, fassung, pfad)
            summe = hashlib.sha256(pfad.read_bytes()).hexdigest()
            summen.append(f"{summe}  {pfad.name}")
            if fassung == 1:
                soll = ASTRA_SHA.get(name) or hashlib.sha256((HIER.parent / f"{quelle}.wav").read_bytes()).hexdigest()
                assert summe == soll, f"{pfad.name} weicht vom gewählten Original {quelle} ab"
            x = klang[name, fassung] = lesen(pfad)
            spitze, ende = db(max(map(abs, x))), db(math.sqrt(sum(v * v for v in x[-SR // 20:]) / (SR // 20)))
            assert spitze <= -1.0 and ende <= -50.0, (pfad.name, spitze, ende)
            anders = "-" if fassung == 1 else f"{unterschied(klang[name, 1], x):.1f}"
            ton = "1.00" if fassung == 1 else f"{TONHOEHE[fassung]:.2f}"
            zeilen.append(f"| `{pfad.name}` | {NAMEN[name]} | {len(x) / SR:.2f} | {spitze:.1f} | {fenster(x):.1f} | "
                          f"{'still' if ende < -150 else round(ende)} | {ton} | {anders} |")
        schreibe_folge(HIER / f"folge-{name}.mp4", [(f, klang[name, f]) for f in range(1, 5)])
        bild([f"{name}-{f}" for f in range(1, 5)], HIER / "bilder" / f"{name}.png")

    waffen = {k: lesen(REPO / "assets" / "audio" / f"{v}.wav") for k, v in WAFFEN.items()}
    stuecke = list(waffen.items())
    for name in ORIGINAL:
        stuecke.append((f"{NAMEN[name]} allein", klang[name, 1]))
        stuecke += [(f"{NAMEN[name]} mit {w}", mische(klang[name, 1], x)) for w, x in waffen.items()]
    summe_spitze = max(max(map(abs, x)) for _, x in stuecke)
    faktor = min(MASTER, 10 ** (-1.2 / 20) / summe_spitze)
    marken = schreibe_folge(HIER / "gesamt-mit-waffen.mp4", stuecke, faktor)

    pegel = ["| Datei in `assets/audio/` | Spitze dBFS | lautestes 100-ms-Fenster dBFS |", "|---|---|---|"]
    for datei in [*WAFFEN.values(), *WEITERE]:
        x = lesen(REPO / "assets" / "audio" / f"{datei}.wav")
        pegel.append(f"| `{datei}.wav` | {db(max(map(abs, x))):.1f} | {fenster(x):.1f} |")

    kopf = ["| Datei | Klang | Länge s | Spitze dBFS | lautestes 100-ms-Fenster dBFS | letzte 50 ms dBFS | Tonhöhe | "
            "Abstand zu Fassung 1 dB |", "|---|---|---|---|---|---|---|---|"]
    zeit = ["| ab s | Inhalt |", "|---|---|"] + [f"| {von:.1f} | {n} |" for n, von, _ in marken]
    (HIER / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")
    print("\n".join(kopf + zeilen), "\n")
    print("\n".join(pegel), "\n")
    print(f"gesamt-mit-waffen.mp4: Faktor {faktor:.3f} ({db(faktor):.1f} dB), größte Summe {db(summe_spitze):.1f} dBFS\n")
    print("\n".join(zeit))


if __name__ == "__main__":
    main()
