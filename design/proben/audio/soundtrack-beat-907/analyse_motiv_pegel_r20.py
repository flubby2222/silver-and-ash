"""Runde 20 (Issue #907): Warum lag die Motivspur von Stueck 3 roh 14,6 dB unter der Chorflaeche?

Misst an den Zwischenspeichern von Runde 19 (roh-r19-N.pkl) den Effektivwert jeder Motivnote (nach der Vokalformung) und
rechnet daneben die Verstaerkung der drei Formantfilter (choir_post6) an den ersten Obertoenen der Note zum Zeitpunkt der Note.
Aufruf: python analyse_motiv_pegel_r20.py N [N ...]    (SILVERASH_MUSIK_CACHE nicht noetig, Cache-Ordner fest)
"""
import math
import os
import pickle
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
CACHE = Path(os.environ.get("SILVERASH_MUSIK_CACHE", "D:/SilverAsh-Audio-Cache-R19"))
MODUL = os.environ.get("SILVERASH_MODUL", "stuecke_r19")
STUECK_PREFIX = os.environ.get("SILVERASH_PKL", "roh-r19-%d.pkl")


def bp_gain(f, fc, q):
    """Betrag der Bandpass-Uebertragung (zweipoliges SVF-Bandpass, Spitze 1 bei fc)."""
    x = f / fc - fc / f
    return 1.0 / math.sqrt(1.0 + (q * x) ** 2)


def main():
    nrs = [int(a) for a in sys.argv[1:]] or [1, 2, 3, 4, 5]
    for nr in nrs:
        os.environ["SILVERASH_STUECK"] = str(nr)
        os.environ["SILVERASH_MODUL"] = MODUL
        import bauen_r7 as B7
        import bauen_r6 as B6
        import bauen_r3 as R
        import bauen_r5 as B5
        B7.setup()
        from synth import n_of
        rs0, motiv = pickle.loads((CACHE / (STUECK_PREFIX % nr)).read_bytes())
        choir = rs0["choir"]
        notes = B6.motiv_notes6()
        L = len(motiv)
        print("== Stueck %d, %d Motivnoten, Schleife %.1f s" % (nr, len(notes), L / 44100.0))
        zeilen = []
        for t, d, m, v in notes:
            i0 = n_of(t + 0.25)
            i1 = min(L, n_of(t + min(d, 1.2)))
            if i1 - i0 < 1000:
                continue
            seg = motiv[i0:i1]
            rms = math.sqrt(sum(x * x for x in seg) / len(seg))
            seg2 = choir[i0:i1]
            rc = math.sqrt(sum(x * x for x in seg2) / len(seg2))
            pos = (t + 0.25) * 44100.0
            ramp = 0.5 - 0.5 * math.cos(2.0 * math.pi * 3 * pos / L)
            f1 = 310.0 + 140.0 * ramp
            f2 = 870.0 + (800.0 - 870.0) * ramp
            f3 = 2250.0 + 580.0 * ramp
            f0 = 440.0 * 2 ** ((m - 69) / 12.0)
            g = 0.0
            for k in range(1, 9):
                fk = f0 * k
                gk = (R.FORMANT[0] * bp_gain(fk, f1, 5.0) + R.FORMANT[1] * bp_gain(fk, f2, 6.0) + R.FORMANT[2] * bp_gain(fk, f3, 8.0)) / math.sqrt(k)
                g += gk * gk
            g = math.sqrt(g)
            zeilen.append((m, v, 20 * math.log10(max(rms, 1e-9)), 20 * math.log10(max(g, 1e-9)), ramp, 20 * math.log10(rms / max(rc, 1e-9))))
        zeilen.sort()
        print("  MIDI  Anschlag  Motiv-RMS dBFS  Formant-Gewinn dB (Modell)  Vokalstellung  Motiv minus Flaeche dB (am Ort der Note)")
        for m, v, r, g, ramp, dd in zeilen:
            print("  %3d   %.2f      %7.1f          %7.1f                    %.2f        %7.1f" % (m, v, r, g, ramp, dd))
        # Mittel je MIDI-Lage (Oktavband)
        for lo, hi in ((55, 64), (65, 71), (72, 79), (80, 90)):
            sel = [z for z in zeilen if lo <= z[0] <= hi]
            if sel:
                print("  MIDI %d-%d: %d Noten, Mittel Motiv-RMS %.1f dBFS, Mittel Motiv minus Flaeche %.1f dB" % (lo, hi, len(sel), sum(z[2] for z in sel) / len(sel), sum(z[5] for z in sel) / len(sel)))
        for mod in ("bauen_r7", "bauen_r6", "bauen_r3", "bauen_r5", "stuecke_r19", "stuecke_r20", "bauen_r8", "bauen_r14", "bauen_r11", "bauen_r9", "bauen_r18", "bauen_r15", "bauen_r17"):
            sys.modules.pop(mod, None)


if __name__ == "__main__":
    main()
