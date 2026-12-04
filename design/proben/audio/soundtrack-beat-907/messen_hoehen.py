"""Warum klangen die Hoehen der Runde 2 schraeg? Messung an je einem hohen Einzelton (#907 Runde 3).

Aufruf: python messen_hoehen.py [--neu]    (--neu nimmt zusaetzlich die Hochstimme der Runde 3 aus bauen_r3.py auf)
Je Ton: (1) Teiltoene gegen ganzzahlige Vielfache des Grundtons (Abweichung in Cent), (2) Energie ausserhalb der harmonischen Linien
(mehr als 50 Cent neben einem ganzzahligen Vielfachen) und ueber 11,025 / 16 kHz, staerkste unharmonische Spitze, (3) dasselbe nach
der PS1-Kette (ambiente_hp3.ps1_loop: 22,05 kHz, 4-Bit-ADPCM, Gauss-Wiedergabe). Dazu ein kritisches-Band-Vergleich fuer zwei Toene.
Gibt Markdown-Tabellen auf die Standardausgabe aus.
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))
import messlib as L  # noqa: E402
import ambiente_hp3 as AMB  # noqa: E402
import musik_klang as K  # noqa: E402
import bauen_musik2 as M2  # noqa: E402
from synth import SR  # noqa: E402

N = 16384


def zeitfenster(x, ab_s):
    return L.spektrum(x, int(ab_s * SR), N)


def analyse(x, f0, ab_s=0.05, bereich=45.0):
    sp = zeitfenster(x, ab_s)
    pk = L.spitzen(sp, SR, N, anzahl=14, bereich_db=bereich, fmin=100.0, fmax=SR / 2 - 200.0)
    top = max(p[1] for p in pk)
    teile = []
    for f, d in sorted(pk, key=lambda p: p[0]):
        k = max(1, round(f / f0))
        teile.append((f, d - top, k, L.cent(f, k * f0)))
    # Energie ausserhalb der harmonischen Linien (>50 Cent neben k*f0), 100 Hz bis 20 kHz, in dB gegen die Gesamtenergie
    tot = off = h11 = h16 = 0.0
    for kbin, v in enumerate(sp):
        f = kbin * SR / N
        if f < 100.0 or f > 20000.0:
            continue
        e = v * v
        tot += e
        k = max(1, round(f / f0))
        if abs(L.cent(f, k * f0)) > 50.0:
            off += e
        if f > 11025.0:
            h11 += e
        if f > 16000.0:
            h16 += e
    peaks_off = [(f, d - top) for f, d in sorted(pk, key=lambda p: -p[1]) if abs(L.cent(f, max(1, round(f / f0)) * f0)) > 50.0][:3]
    r = lambda v: 10 * math.log10(max(v / tot, 1e-12))
    return dict(teile=teile, off=r(off), h11=r(h11), h16=r(h16), off_peaks=peaks_off)


def ps1(x):
    n = len(x)
    pad = [0.0] * SR
    buf = pad + x + [0.0] * (SR * 4 - len(x))
    out = AMB.ps1_loop([buf[:], buf[:]], pad_s=1.0)[0]
    return out[SR:SR + n]


def kritisch(f):
    """Breite des kritischen Bandes (Zwicker/Terhardt) in Hz bei der Mittenfrequenz f."""
    return 25.0 + 75.0 * (1.0 + 1.4 * (f / 1000.0) ** 2) ** 0.69


def toene(neu):
    out = [("Runde 2 Glas E6 (K.bell, MIDI 88)", M2.glas(88, 3.0, 1.0, 1), 88),
           ("Runde 2 Harfe G6 (FM 1:2, MIDI 91)", M2.harfe(91, 2.0, 1.0, 1), 91),
           ("Runde 2 Harfe E6 (FM 1:2, MIDI 88)", M2.harfe(88, 2.0, 1.0, 1), 88),
           ("Runde 2 Stimme H5 (additiv, +-6 Cent, Vibrato, MIDI 83)", M2.stimme(83, 2.5, 1.0, 1), 83)]
    if neu:
        import bauen_r3 as R3
        out.append(("Runde 3 Hochstimme E5 (MIDI 76)", R3.hohe_stimme(76, 2.0, 1.0), 76))
        out.append(("Runde 3 Hochstimme B5 (MIDI 83)", R3.hohe_stimme(83, 2.0, 1.0), 83))
    return out


def main():
    neu = "--neu" in sys.argv
    z1 = ["| Ton | Grundton Hz | Teiltoene: Hz (Vielfaches k, Abweichung Cent, Pegel dB) |", "|---|---|---|"]
    z2 = ["| Ton | ausserhalb der harmonischen Linien dB | > 11,025 kHz dB | > 16 kHz dB | staerkste unharmonische Spitzen (Hz, dB) |", "|---|---|---|---|---|"]
    for name, x, m in toene(neu):
        f0 = K.hz(m)
        for tag, sig in (("", x), (" nach PS1-Kette", ps1(x))):
            a = analyse(sig, f0)
            if not tag:
                t = "; ".join("%.0f (k=%d, %+.0f, %.0f)" % (f, k, c, d) for f, d, k, c in a["teile"][:10])
                z1.append("| %s | %.1f | %s |" % (name, f0, t))
            op = "; ".join("%.0f Hz, %.0f dB" % p for p in a["off_peaks"]) or "-"
            z2.append("| %s%s | %.1f | %.1f | %.1f | %s |" % (name, tag, a["off"], a["h11"], a["h16"], op))
    print("\n".join(z1))
    print()
    print("\n".join(z2))
    print()
    print("Kritisches Band (Zwicker) und Abstand zweier Toene:")
    for m, ivl in ((83, 2), (83, 3), (88, 2), (88, 3), (76, 2), (76, 3)):
        f1, f2 = K.hz(m), K.hz(m + ivl)
        print("- MIDI %d und %d: Abstand %.0f Hz, kritisches Band %.0f Hz (%s)" % (m, m + ivl, f2 - f1, kritisch(f1),
              "Abstand kleiner: Schwebung/Rauheit" if f2 - f1 < kritisch(f1) else "Abstand groesser"))


if __name__ == "__main__":
    main()
