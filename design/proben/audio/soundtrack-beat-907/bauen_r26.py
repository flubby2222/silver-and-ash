"""Hoerprobe Runde 26 (Issue #907): fuenf Lieder auf den Ambience-Flaechen von Runde 25 (Konfiguration stuecke_r26.py).

Aufruf:  python bauen_r26.py --stueck N --tmp <ordner> --aus <ordner> [--cache <ordner>] [--pegel]
Rezept r19/r21/r22: Chorflaeche (Kette wie r25: Ensemble, Vokalformung, Hall), Kick, Tick (Hann-Sinusstoss), Hi-Hat, leise Toms, Bass; Mischpegel
aus der Kalibrierung gegen die Chorflaeche im Fenster (Abstaende wie r18-b), danach Lautheit wie runde15/hub-r15-c-2x.ogg.
Keine Glocke, kein Chor-Motiv: beide Spuren stehen waehrend der Kalibrierung als kaum hoerbarer Sinus (vermeidet Division durch Null)
und werden danach auf exakte Stille gesetzt.
"""
import argparse
import math
import os
import pickle
import sys
import time
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
for i, a in enumerate(sys.argv):
    if a == "--stueck":
        os.environ["SILVERASH_STUECK"] = sys.argv[i + 1]      # vor den Importen und vor dem Pool: Worker erben es
os.environ["SILVERASH_MODUL"] = "stuecke_r26"

import bauen_r17 as B17  # noqa: E402,I001
import bauen_r15 as B15  # noqa: E402
import bauen_r14 as B14  # noqa: E402
import bauen_r11 as B11  # noqa: E402
import bauen_r9 as B9  # noqa: E402
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r6 as B6  # noqa: E402
import bauen_r3 as R  # noqa: E402
import stuecke_r25 as S25  # noqa: E402
import stuecke_r26 as S  # noqa: E402
from synth import n_of, SR  # noqa: E402
import musik_klang as K  # noqa: E402

REF = HERE / "runde15" / "hub-r15-c-2x.ogg"
ZIELE = {"Kick": -1.4, "Bass": -0.7}          # Abstaende zur Chorflaeche im Fenster (dB), gemessen an r18-b


def tom_kit(P, kit0):
    kit0["tomE"] = R.tom3(P["toms"][0], 24)
    kit0["tomB"] = R.tom3(P["toms"][1], 25)
    import bauen_musik as M
    for m in S.bass_midi(P):
        kit0["bm%d" % m] = M.sub(m, 0.22, 1.9)
    return kit0


def senken_anpassen(P):
    """Chor-Senken wie r25 (die Flaeche bleibt unveraendert), Kick-Senke an der Bass-Quinte der Tonart."""
    q = K.hz(P["bass_roots"][0] + 7)
    m = K.hz(P["roots"][0] + 24)
    B14.SENKEN["kick"] = [(round(q, 1), 1.5, -3.0)]
    B14.SENKEN["choir"] = [(241, 1.2, -1.5), (round(m * 1.025, 1), 0.9, -2.0)]
    print("Senken: Kick %.1f Hz (Bass-Quinte), Chor %.1f Hz" % (q, m * 1.025), flush=True)


def ev_kit(P):
    return [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]


_reduktion0 = B14.reduktion


def _reduktion_leer(ein, aus, block=882):
    """Eine stumme Spur hat keine Gain-Reduktion (B14.reduktion rechnet log10(0))."""
    if max(abs(v) for v in ein[0]) == 0.0:
        return 0.0, 0.0, 0.0, 0.0
    return _reduktion0(ein, aus, block)


B14.reduktion = _reduktion_leer


def chor_roh(pool, P, cache):
    """Rohe Chorflaeche der r25-Flaeche (unabhaengig vom Tempo: gleiche Zeiten in Sekunden), je Flaeche einmal im Zwischenspeicher."""
    f = P["flaeche"]
    pk = Path(cache) / ("raw-chor-r26-f%d.pkl" % f)
    if pk.exists():
        return pickle.loads(pk.read_bytes())
    S25P = S25.STUECKE[f]
    bar60 = 240.0 / 60.0
    notes, t = [], 0
    for ch, nb in S25P["plan"]:
        for m in S25P["chords"][ch]:
            notes.append((t * bar60, nb * bar60 + 0.3, m, 0.9))
        t += nb
    raw = B6.render_par(pool, notes, B6._chor_note)
    pk.write_bytes(pickle.dumps(raw))
    return raw


def rohbau(pool, P, cache):
    pad = 4.0
    raw = chor_roh(pool, P, cache)
    choir = B6.choir_post6(raw[-n_of(pad):] + raw, P["formant"], P["low"], pad, zyklen=P["zyklen"])
    kit0 = tom_kit(P, R.kit())
    ev = ev_kit(P)
    drums = R.hits([e for e in ev if e[1] != "hat"], kit0, 101, 1.5)
    hats = R.hits([e for e in ev if e[1] == "hat"], kit0, 201, 1.5)
    bass = R.hits(B7.bass_events7(), kit0, 301, 0.0)
    tiny = [1e-4 * math.sin(2 * math.pi * 220.0 * i / SR) for i in range(R.N)]
    rs0 = dict(bell=list(tiny), choir=choir, bass=bass, drums=drums, hats=hats, motiv=list(tiny))
    return rs0, tiny


def tick_pruefen(kit0, ev):
    kit, _ = B15.kit_fassung(kit0, ev, "a")
    x = kit["snare"]
    x = x[0] if x and not isinstance(x[0], float) else x
    seg = x[:n_of(0.040)]
    best = max(range(150, 400), key=lambda f: abs(sum(v * complex(math.cos(2 * math.pi * f * i / 44100.0), -math.sin(2 * math.pi * f * i / 44100.0)) for i, v in enumerate(seg))))
    print("Tick im Kit: Spitze bei %d Hz (gewollt %.0f Hz)" % (best, B15.F0), flush=True)


def kalibrieren(pool, rs0, motiv_b, pk_a, kit0, ev):
    """MIX0 so verschieben, dass die Abstaende (Kick, Bass) zur Chorflaeche im Fenster die von r18-b sind."""
    for lauf in range(2):
        mix = B8.mit_stufe(B14.B_R9B)
        kit, _ = B15.kit_fassung(kit0, ev, "a")
        rs, k, _, _ = B11.drums_neu(rs0, kit, ev)
        mixd = dict(mix, drums=mix["drums"] + 20 * math.log10(k))
        roh = B8.trocken_roh(rs, motiv_b, pk_a, kit)
        v = B8.trocken_pegel(roh, B8.einheiten(pool, roh), mixd)
        ch = v["Chorfläche"]
        tab = {i: d - ch for i, d in v.items() if i not in ("Glocke", "Chor-Motiv")}
        print("Abstaende zur Chorflaeche (Lauf %d, Fenster %s, Chorflaeche %.1f dBFS): %s" % (lauf, B8.FENSTER, ch, {i: round(d, 1) for i, d in tab.items()}), flush=True)
        if lauf == 1:
            return tab
        for key, nm in (("bass", "Bass"), ("drums", "Kick")):
            B8.MIX0[key] += ZIELE[nm] - tab[nm]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stueck", type=int, required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--cache", default=os.environ.get("SILVERASH_MUSIK_CACHE"))
    ap.add_argument("--pegel", action="store_true")
    ap.add_argument("--flaeche-db", type=float, default=0.0, help="Chorflaeche nach der Kalibrierung um so viele dB leiser (Runde 27, positiv = leiser); 0 = Runde 26")
    ap.add_argument("--name", default=None, help="Dateiname ohne Endung (Standard song-r26-N-2x)")
    a = ap.parse_args()
    nr = a.stueck
    B7.setup()
    P = S.STUECKE[nr]
    B15.F0 = S.TICK_HZ[nr]
    out, tmp, cache = Path(a.aus), Path(a.tmp), a.cache
    out.mkdir(parents=True, exist_ok=True)
    tmp.mkdir(parents=True, exist_ok=True)
    Path(cache).mkdir(parents=True, exist_ok=True)
    B15.NAME = (a.name or "song-r26-%d-2x" % nr) + "%.0s"
    senken_anpassen(P)
    t0 = time.time()
    print("Lied %d (%s, %s, %d BPM, %d Takte = %.1f s, Flaeche %d), Tick %.1f Hz" % (nr, P["name"], P["tonart"], P["bpm"], P["bars"], P["bars"] * R.BAR, P["flaeche"], B15.F0), flush=True)
    with Pool(8) as pool:
        B8.MIX0.update(R.MIX)
        rs0, motiv_b = rohbau(pool, P, cache)
        print("Rohspuren fertig (%.0f s)" % (time.time() - t0), flush=True)
        pk_a = max(abs(v) for v in motiv_b)
        kit0 = tom_kit(P, R.kit())
        ev = ev_kit(P)
        print("Ereignisse: %s" % {n: sum(1 for e in ev if e[1] == n) for n in sorted({e[1] for e in ev})}, flush=True)
        B15.STIMMEN = tuple(n for n in B15.STIMMEN if any(e[1] == n for e in ev))      # ohne Geisterschlag: kein Ersatz, keine Abgleichs-Division durch Null
        tick_pruefen(kit0, ev)
        tab = kalibrieren(pool, rs0, motiv_b, pk_a, kit0, ev)
        B8.MIX0["choir"] -= a.flaeche_db      # R.MIX ist eine Verstaerkung in dB (kleiner = leiser); Kick, Bass und Tick behalten ihre Kalibrierung, die Lautheit gleicht B15.stueck danach aus
        print("Chorflaeche %+.1f dB gegenueber der Kalibrierung (MIX choir %.2f)" % (-a.flaeche_db, B8.MIX0["choir"]), flush=True)
        rs0 = dict(rs0, bell=[0.0] * R.N, motiv=[0.0] * R.N)
        motiv_b = [0.0] * R.N
        print("Glocke und Motiv auf Stille gesetzt (nach der Kalibrierung)", flush=True)
        mix_fin = dict(B8.mit_stufe(B14.B_R9B))
        print("Mischpegel (R.MIX vor Schlagwerk-Korrektur, dB, positiv = leiser): %s" % {k: round(v, 2) for k, v in mix_fin.items()}, flush=True)
        if a.pegel:
            return
        ziel = B9._lufs_datei(["-i", str(REF)])
        print("Ziel-Lautheit (%s) %.2f LUFS" % (REF.name, ziel), flush=True)
        sha = []
        B17._ev.clear()
        B17._ev.extend(ev)
        B15.stueck("a", rs0, motiv_b, pk_a, kit0, ev, tmp, out, ziel, sha, pool)
        print("=== Lied %d fertig (%.0f s)" % (nr, time.time() - t0), flush=True)
    with open(out / ("wav-%s.sha256" % ((a.name or "r26-%d" % nr).replace("song-", "").replace("-2x", ""))), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
