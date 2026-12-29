#!/usr/bin/env python3
"""Zerlegt „Jagd im Ascheregen" in Spuren und baut die Teile fuer die Uebergangs-Proben (Issue #1208).

    python -X utf8 design/proben/audio/musikuebergang-1208/spuren.py --ziel tmp/spuren

Quelle ist Astras Skript (nachtstuecke/bauen_sanfter.py, Commit bde2296d1, liegt nur auf dem lokalen Branch
feat/kampfmusik-codex-1201). Es wird mit git archive nach <ziel>/astra geholt und dort unveraendert geladen; nur die
Funktion, die jeden Ton setzt (hit), wird mitgeschrieben. Nichts wird heruntergeladen oder abgespielt.

Ergebnis in <ziel> (WAV, 44,1 kHz, stereo, 32-bit float; Pegel wie die Datei im Spiel, -23 LUFS):
    jagd.wav                 volle Mischung, neu gerechnet (Gegenprobe gegen die eingebaute OGG)
    schlagzeug/bass/melodie/flaeche.wav   die vier Spuren des Stuecks (Summe = jagd.wav)
    schluss.wav              neu aus denselben Stimmen: 1 Takt Trommel-Anlauf, dann Schlussschlag mit Ausklang
    abstieg.wav              neu aus denselben Stimmen: 3 Takte auf E-Moll, Schicht fuer Schicht weniger
    boden-schlagzeug/bass/melodie.wav     dieselben Muster, aber auf den Akkorden der Katakomben (64 s, 32 Takte)
    ereignisse.json          jeder gesetzte Ton (Zeit in Schlaegen, Art) je Teil
"""
import argparse
import json
import math
import re
import subprocess
import sys
from array import array
from pathlib import Path

sys.dont_write_bytecode = True
REPO = Path(__file__).resolve().parents[4]
COMMIT = "bde2296d1"
RUNDE = "design/proben/audio/soundtrack-beat-907"
S, SR_AUS, BEAT = 22050, 48000, 0.5
FILTER = ("volume=0.16,highpass=f=31,aecho=1:0.91:43|79|127|211|337|521|819:0.16|0.13|0.11|0.09|0.07|0.045|0.025,"
          "lowpass=f=8300,aresample=48000")
ARTEN = {"schlagzeug": ("kick", "hat", "tom"), "bass": ("bass", "ash"), "melodie": ("pluck",), "flaeche": ("pad", "sing", "bell")}
# Akkorde der Katakomben-Musik (tools/audio/musik_erzeugen.py, KATA_CHORDS), je 16 s = 8 Takte bei 120 BPM.
# (Grundton, mittlerer, hoher Ton) in MIDI, so wie Astras hunt() sie verwendet; C und a ueber dem Orgelpunkt E.
BODEN_AKKORDE = [(40, 47, 55), (40, 48, 55), (40, 48, 57), (42, 47, 50)]


def lade_astra(ziel):
    ordner = ziel / "astra"
    if not (ordner / RUNDE).exists():
        ordner.mkdir(parents=True, exist_ok=True)
        namen = subprocess.run(["git", "ls-tree", "-r", "--name-only", COMMIT, RUNDE, "tools/audio"], cwd=REPO, check=True,
                               capture_output=True, text=True).stdout.split()
        roh = subprocess.run(["git", "archive", COMMIT, *[n for n in namen if n.endswith(".py")]], cwd=REPO, check=True,
                             capture_output=True).stdout
        import io, tarfile
        tarfile.open(fileobj=io.BytesIO(roh)).extractall(ordner, filter="data")
    sys.path.insert(0, str(ordner / RUNDE / "nachtstuecke"))
    argv, sys.argv = sys.argv, ["x", "0"]          # kein Stueck bauen, nur die Funktionen laden
    try:
        import bauen_sanfter as A
    finally:
        sys.argv = argv
    A.beat = BEAT
    A.fn = A.hunt
    return A


def mitschreiben(A, lauf):
    """Die Liste der Toene (t, art, pegel, note, pan, laenge), die lauf() setzen wuerde."""
    liste, echt = [], A.hit
    A.hit = lambda t, k, g, n=40, p=0, l=.48: liste.append((t, k, g, n, p, l))
    try:
        lauf()
    finally:
        A.hit = echt
    return liste


def busse(A, toene, sekunden):
    A.N = round(S * sekunden)
    A.bus = [array("f", [0]) * A.N for _ in range(2)]
    for t in toene:
        A.hit(*t)
    return A.bus


def kette(bus, sekunden, schleife):
    """Raum und Filter wie in Astras Skript. schleife: Vorlauf aus dem Ende (nahtlos), sonst aus Stille."""
    n = len(bus[0])
    x = array("f")
    for i in range(-4 * S, n + S):
        if schleife or 0 <= i < n:
            x.append(bus[0][i % n])
            x.append(bus[1][i % n])
        else:
            x.append(0.0)
            x.append(0.0)
    f = FILTER + f",atrim=start_sample=192000:end_sample={192000 + round(SR_AUS * sekunden)}"
    return subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-f", "f32le", "-ar", str(S), "-ac", "2", "-i", "-", "-af", f,
                           "-f", "f32le", "-"], input=x.tobytes(), check=True, capture_output=True, timeout=600).stdout


def lautheit(roh):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-nostats", "-f", "f32le", "-ar", str(SR_AUS), "-ac", "2",
                        "-i", "-", "-af", "ebur128=framelog=quiet", "-f", "null", "-"], input=roh, check=True,
                       capture_output=True, timeout=600)
    return float(re.findall(r"I:\s+(-?[\d.]+) LUFS", r.stderr.decode("utf-8", "replace"))[-1])


def schreibe(pfad, roh, gain_db):
    subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-y", "-f", "f32le", "-ar", str(SR_AUS), "-ac", "2", "-i", "-",
                    "-af", f"volume={gain_db:.6f}dB,aresample=44100", "-c:a", "pcm_f32le", str(pfad)], input=roh, check=True,
                   timeout=600)


def schluss(A):
    """Ein Takt Trommel-Anlauf (beliebiger Akkord davor ist egal: keine Harmonie), dann der Schlag auf E-Moll."""
    def lauf():
        for j, g in enumerate([.9, .72, .82, .94]):                          # Kick auf jedem Schlag, kein Loch
            A.hit(j, "kick", g)
            A.hit(j + .06, "bass", .3 + .05 * j, 28, 0, .42)
        for i in range(16):                                                  # Hi-Hat durch den Takt, anschwellend
            A.hit(i / 4, "hat", [.145, .058, .095, .07][i % 4] * (.8 + i / 30), 40, .22)
        for i, (t, n, g) in enumerate([(0.75, 47, .24), (1.5, 45, .3), (2.0, 43, .34), (2.5, 42, .4), (3.0, 41, .45),
                                       (3.25, 40, .5), (3.5, 38, .55), (3.75, 36, .58)]):
            A.hit(t, "tom", g, n, .34 - i * .1)
        A.hit(4, "kick", 1.0)
        A.hit(4, "tom", .7, 35)
        A.hit(4, "bass", .62, 28, 0, 2.2)
        A.cloud(4, (40, 47, 55), .34, 3.4)
        A.hit(4, "bell", .3, 52, -.2)
    return mitschreiben(A, lauf)


def abstieg(A):
    """Auslaufen auf E-Moll, 3 Takte: Bass, Zupfer, Flaeche -> nur Zupfer (halb so viele) und Flaeche -> Flaeche."""
    def lauf():
        noten = [64, 59, 67, 59, 64, 55, 59, 67]
        for b in range(2):
            for j, n in enumerate(noten if b == 0 else noten[::2]):
                A.hit(b * 4 + j * (.5 if b == 0 else 1.0), "pluck", (.24 if j % 2 else .18) * (1 if b == 0 else .7), n,
                      .38 * (-1) ** j)
        for i in [0, 6, 10]:
            A.hit(i / 4 + .06, "bass", .42, 28, 0, .42)
        for b in range(3):
            A.cloud(b * 4, (40, 47, 55), [.18, .17, .13][b], 3.4)
        A.hit(8, "bell", .12, 52, -.2)
    return mitschreiben(A, lauf)


def boden(A):
    """Schlagzeug, Bass und Zupfer wie in hunt(), 32 Takte, Akkordwechsel alle 8 Takte wie die Katakomben."""
    def lauf():
        for b in range(32):
            r, m, h = BODEN_AKKORDE[b // 8]
            t = b * 4
            for j in ([0, 3, 6, 10, 13] if b % 2 == 0 else [0, 6, 8, 11, 14]):
                A.hit(t + j / 4, "kick", 1 if not j else .78)
            for i in range(16):
                A.hit(t + i / 4, "hat", [.145, .058, .095, .07][i % 4], 40, .22)
            low = r - 12 if r >= 40 else r
            for i in [0, 6, 10]:
                A.hit(t + i / 4 + .06, "bass", .47, low, 0, .42)
            noten = [r + 24, m + 12, h + 12, m + 12, r + 24, h, m + 12, h + 12]
            if b % 2:
                noten = noten[4:] + noten[:4]
            for j, n in enumerate(noten):
                A.hit(t + j * .5, "pluck", .24 if j % 2 else .18, n, .38 * (-1) ** j)
            if b % 8 == 7:
                for i in range(3):
                    A.hit(t + 3 + i * .25, "tom", .33, 46 - i * 4, .34 - i * .31)
    return mitschreiben(A, lauf)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--ziel", required=True)
    o = p.parse_args()
    ziel = Path(o.ziel).resolve()
    ziel.mkdir(parents=True, exist_ok=True)
    A = lade_astra(ziel)
    ereignisse = {}

    jagd = mitschreiben(A, A.hunt)
    voll = kette(busse(A, jagd, 80), 80, True)
    gain = -23 - lautheit(voll)
    schreibe(ziel / "jagd.wav", voll, gain)
    ereignisse["jagd"] = [(t, k) for t, k, *_ in jagd]
    print(f"jagd: {len(jagd)} Toene, Verstaerkung {gain:+.2f} dB", flush=True)
    for name, arten in ARTEN.items():
        teil = [e for e in jagd if e[1] in arten]
        schreibe(ziel / f"{name}.wav", kette(busse(A, teil, 80), 80, True), gain)
        print(f"{name}: {len(teil)} Toene", flush=True)

    ende = schluss(A)
    schreibe(ziel / "schluss.wav", kette(busse(A, ende, 10), 10, False), gain)
    ereignisse["schluss"] = [(t, k) for t, k, *_ in ende]

    ab = abstieg(A)
    schreibe(ziel / "abstieg.wav", kette(busse(A, ab, 9), 9, False), gain)
    ereignisse["abstieg"] = [(t, k) for t, k, *_ in ab]

    unten = boden(A)
    ereignisse["boden"] = [(t, k) for t, k, *_ in unten]
    for name, arten in ARTEN.items():
        teil = [e for e in unten if e[1] in arten]
        if teil:
            schreibe(ziel / f"boden-{name}.wav", kette(busse(A, teil, 64), 64, True), gain)
            print(f"boden-{name}: {len(teil)} Toene", flush=True)
    (ziel / "ereignisse.json").write_text(json.dumps(ereignisse), encoding="utf-8")
    print("FERTIG")


if __name__ == "__main__":
    main()
