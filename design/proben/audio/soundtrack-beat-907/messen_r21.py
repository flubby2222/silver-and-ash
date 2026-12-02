"""Runde 21: misst die drei neuen Motivklaenge (Stueck 4) gegen die r20-Chor-Stimme und erzeugt die Einzelproben.

Aufruf:  python messen_r21.py --messen            Einsatzzeit, Spektralschwerpunkt, Rohpegel zur Chorflaeche
         python messen_r21.py --einzel <ordner>   Einzelproben (Motiv allein, 9 Takte ab der ersten Note, Hall des Stuecks, gleicher Mischpegel wie im Stueck)
Liest die Zwischenstaende aus SILVERASH_MUSIK_CACHE (roh-r20-4.pkl, roh-r21-4-a|b|c.pkl) und die Mischpegel aus den Bau-Logs (--logs).
"""
import argparse
import math
import os
import pickle
import re
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
os.environ["SILVERASH_STUECK"] = "4"
os.environ["SILVERASH_MODUL"] = "stuecke_r21"

import bauen_r18 as B18  # noqa: E402,I001
import bauen_r14 as B14  # noqa: E402
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r6 as B6  # noqa: E402
import bauen_r3 as R  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import n_of  # noqa: E402


def laden(cache):
    d = {"r20 Chor": pickle.loads((Path(cache) / "roh-r20-4.pkl").read_bytes())}
    for v in "abc":
        d["r21-" + v] = pickle.loads((Path(cache) / ("roh-r21-4-%s.pkl" % v)).read_bytes())
    return d


def messen(d):
    notes = B6.motiv_notes6()
    erste = notes[0]
    letzte = max(notes, key=lambda n: n[0])
    lang = max(notes, key=lambda n: n[1])
    f_l = K.hz(lang[2])
    print("Messung: erste Note bei %.2f s (MIDI %d), laengste Note bei %.2f s (%.2f s lang, MIDI %d, %.1f Hz), Fenster Takte %s" % (erste[0], erste[2], lang[0], lang[1], lang[2], f_l, B8.FENSTER))
    for nm, (rs0, x) in d.items():
        harm, bands, zen, stark = B18.spektrum_messung(x, lang[0] + 0.6, 1.4, f_l)
        ri, ab = B18.anstieg_abfall(x, erste[0], letzte[0] + letzte[1])
        pk = max(abs(v) for v in x)
        rf = B8.rms_db(x, *B8.FENSTER)
        ch = B8.rms_db(rs0["choir"], *B8.FENSTER)
        print("%-9s Anstieg (10-90 %%) %4.0f ms, Abfall %4.0f ms; Schwerpunkt %4.0f Hz; Obertonpegel 1..6 (dB) %s; Bandanteile 0-0,5/0,5-1/1-2/2-4/>4 kHz: %s; Rohpegel Fenster %.1f dBFS, Chorflaeche roh %.1f dBFS (Abstand roh %+.1f dB); Spitze %.3f"
              % (nm, ri, ab, zen, " ".join("%.0f" % h for h in harm[:6]), " / ".join("%.1f" % b for b in bands), rf, ch, rf - ch, pk))


def mischpegel(logdir):
    """Liest aus den Logs 'Mischpegel Stueck 4 ...: {...}' (dB, positiv = leiser) je Fassung."""
    out = {}
    for v in "abc":
        t = (Path(logdir) / ("log4%s.txt" % v)).read_text(encoding="utf-8", errors="replace")
        m = re.findall(r"Mischpegel Stueck 4 .*?: (\{.*?\})", t)
        out[v] = eval(m[-1])["motiv"]
    return out


def einzel(d, logdir, out):
    B7.setup()
    B8.mit_stufe(B14.B_R9B)
    mp = mischpegel(logdir)
    notes = B6.motiv_notes6()
    t0 = notes[0][0] - 0.3
    a, b = n_of(t0), n_of(t0 + 9 * R.BAR)
    stuecke = {}
    for v in "abc":
        rs0, x = d["r21-" + v]
        pk = max(abs(s) for s in x)
        R.MIX["motiv"] = mp[v]          # Mischpegel wie im Stueck (R.MIX: positiv = leiser)
        s = B7.motiv_schicht(x, pk)
        stuecke[v] = [c[a:b] for c in s]
        print("Einzelprobe %s: Mischpegel motiv im Stueck %.2f dB (leiser), Spitze roh %.3f" % (v, mp[v], pk))
    gew = 10 ** (-3.0 / 20.0) / max(abs(s) for st in stuecke.values() for c in st for s in c)
    sha = []
    for v, st in stuecke.items():
        y = [[s * gew for s in c] for c in st]
        n = len(y[0])
        fade = n_of(0.05)
        for c in y:
            for i in range(fade):
                c[i] *= i / fade
                c[n - 1 - i] *= i / fade
        R.schreiben(Path(out), "motiv-allein-r21-%s" % v, y, sha)
    with open(Path(out) / "wav-r21-einzel.sha256", "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("Einzelproben: gemeinsamer Gewinn %.2f dB, Spitze -3 dBFS" % (20 * math.log10(gew)))


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--messen", action="store_true")
    ap.add_argument("--einzel")
    ap.add_argument("--logs", default="D:/SilverAsh-Audio-Tmp-R21")
    a = ap.parse_args()
    B7.setup()
    d = laden(os.environ["SILVERASH_MUSIK_CACHE"])
    if a.messen:
        messen(d)
    if a.einzel:
        einzel(d, a.logs, a.einzel)
