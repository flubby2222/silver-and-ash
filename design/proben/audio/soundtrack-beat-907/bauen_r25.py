"""Hoerprobe Runde 25 (Issue #907): r23 mit mehr Akkordstufen (fuenf je Schleife), sonst unveraendert (Konfiguration stuecke_r25.py).

Aufruf:  python bauen_r25.py --stueck N --tmp <ordner> --aus <ordner> [--ziel -26]
Kette wie r18-b fuer das Bett: Chor-Ensemble (B6._chor_note, Vokalformung), Hochpass und Senken, Seite schmal, Hall, PS1-Kette, Lautheit auf --ziel.
Ohne Schlagwerk (kein Duck), ohne Tick, Motiv und Glocke.
"""
import argparse
import math
import os
import sys
import time
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
nr0 = None
for i, a in enumerate(sys.argv):
    if a == "--stueck":
        nr0 = sys.argv[i + 1]
if nr0:
    os.environ["SILVERASH_STUECK"] = nr0
    os.environ["SILVERASH_MODUL"] = "stuecke_r25"

import bauen_r17  # noqa: E402,F401,I001
import bauen_r14 as B14  # noqa: E402
import bauen_r9 as B9  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r6 as B6  # noqa: E402
import bauen_r3 as R  # noqa: E402
import stuecke_r25 as S  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import n_of  # noqa: E402


def senken(P):
    m = K.hz(P["roots"][0] + 24)
    B14.SENKEN["choir"] = [(241, 1.2, -1.5), (round(m * 1.025, 1), 0.9, -2.0)]


def flaeche(pool, nr, tmp, t0=None):
    """Wiederverwendbare unterste Schicht: die Ambience-Flaeche von Stueck nr als Stereo-Schleife ([L, R], Laenge R.N).

    Setzt voraus, dass B7.setup() lief und stuecke_r25.anwenden(nr) die Konfiguration gesetzt hat (Umgebung SILVERASH_STUECK / SILVERASH_MODUL).
    Spaetere Stuecke legen Beat und Instrumente ueber diese Rueckgabe; der Pegel entspricht dem Bett (Spitze/Mittel nach der PS1-Kette, ohne Lautheits-Nachregelung).
    """
    P = S.STUECKE[nr]
    senken(P)
    t0 = t0 or time.time()
    pad = 4.0
    notes, t = [], 0
    for ch, nb in P["plan"]:
        for m in P["chords"][ch]:
            notes.append((t * R.BAR, nb * R.BAR + 0.3, m, 0.9))
        t += nb
    if True:
        raw = B6.render_par(pool, notes, B6._chor_note)
        print("Chor gerendert (%.0f s), %d Toene, Schleife %.1f s" % (time.time() - t0, len(notes), R.N / 44100.0), flush=True)
        choir = B6.choir_post6(raw[-n_of(pad):] + raw, P["formant"], P["low"], pad, zyklen=P["zyklen"])
        sp = R.stereo(choir, R.MIX["choir"], 0.0, haas=True)
        x = B14.ff(sp, str(tmp), af=B14.eq_kette(B14.HP["choir"], B14.SENKEN["choir"]))
        x = B14.seite_schmal(x, str(tmp), B14.BETT_SEITE_HP, B14.BETT_SEITE_DB)
        r = B14.raum(x, B7.K.SEND, str(tmp))
        bett = R.kein_gleichanteil(B14.summe(x, r))
        peak = max(max(abs(v) for v in c) for c in bett)
        sc = R.lin(K.PEAK_DB) / peak
        total = pool.map(B6._kette, [[[v * sc for v in c] for c in bett]], chunksize=1)[0]
        mean_db = 10.0 * math.log10(sum(v * v for c in total for v in c) / (2 * R.N))
        pk = max(max(abs(v) for v in c) for c in total)
        g = min(R.lin(R.TARGET_MEAN_DB - mean_db), R.lin(R.PEAK_LIMIT_DB) / pk)
        res = [[v * g for v in c] for c in total]
    return res


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stueck", type=int, required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--ziel", type=float, default=-26.0)
    a = ap.parse_args()
    nr = a.stueck
    B7.setup()
    tmp, out = Path(a.tmp), Path(a.aus)
    tmp.mkdir(parents=True, exist_ok=True)
    out.mkdir(parents=True, exist_ok=True)
    t0 = time.time()
    with Pool(8) as pool:
        res = flaeche(pool, nr, str(tmp), t0)
    l0 = B9.lufs([c + c for c in res], str(tmp), "m")
    f = 10 ** ((a.ziel - l0) / 20.0)
    print("Lautheit vor Nachregelung %.2f LUFS, Ziel %.2f, Nachregelung %+.2f dB" % (l0, a.ziel, a.ziel - l0), flush=True)
    res = [[v * f for v in c] for c in res]
    doppelt = [c + c for c in res]
    print("Lautheit danach %.2f LUFS" % B9.lufs(doppelt, str(tmp), "n"), flush=True)
    print("Mittel %.2f dBFS, Spitze %.2f dBFS" % (10 * math.log10(sum(v * v for c in res for v in c) / (2 * R.N)), 20 * math.log10(max(abs(v) for c in res for v in c))), flush=True)
    print("Naht:", R.naht(res), flush=True)
    print(B6.pegel_je_teil(res, "Pegel je Teil"), flush=True)
    sha = []
    R.schreiben(out, "ambience-r25-%d-2x" % nr, doppelt, sha)
    with open(out / ("wav-r25-%d.sha256" % nr), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG (%.0f s)" % (time.time() - t0), flush=True)


if __name__ == "__main__":
    main()
