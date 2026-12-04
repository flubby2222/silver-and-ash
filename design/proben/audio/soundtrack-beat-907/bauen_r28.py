"""Hoerprobe Runde 28 (Issue #907): Kampf-Stueck in drei Tempi (Konfiguration stuecke_r28.py, Klaenge in klang_r28.py).

Aufruf:  python bauen_r28.py --bpm 120|140|160 --tmp <ordner> --aus <ordner> [--cache <ordner>] [--flaeche-db X] [--pegel]
Gleiche Pipeline wie r26/r27 (Chorflaeche mit Kette wie r25, Kalibrierung gegen die Chorflaeche im Fenster, Lautheit wie runde15/hub-r15-c-2x.ogg),
aber: verzerrte Gitarre im Motiv-Platz (eigene Kalibrierung), verzerrter Bass, harte Kick und Snare, Flaeche je Tempo neu gerendert.
Glocke ist stumm (kaum hoerbarer Sinus waehrend der Kalibrierung, danach exakte Stille).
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
    if a == "--bpm":
        os.environ["SILVERASH_STUECK"] = sys.argv[i + 1]      # vor den Importen und vor dem Pool: Worker erben es
os.environ["SILVERASH_MODUL"] = "stuecke_r28"

import bauen_r17 as B17  # noqa: E402,I001
import bauen_r15 as B15  # noqa: E402
import bauen_r14 as B14  # noqa: E402
import bauen_r11 as B11  # noqa: E402
import bauen_r9 as B9  # noqa: E402
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r6 as B6  # noqa: E402
import bauen_r3 as R  # noqa: E402
import stuecke_r28 as S  # noqa: E402
import klang_r28 as KL  # noqa: E402
from synth import n_of, SR  # noqa: E402
import musik_klang as K  # noqa: E402

REF = HERE / "runde15" / "hub-r15-c-2x.ogg"
ZIELE = {"Kick": -1.4, "Bass": -0.7, "Chor-Motiv": -3.0}      # Gitarre: Anfangswert, Runde 28          # Abstaende zur Chorflaeche im Fenster (dB), gemessen an r18-b


def kit_bauen(P, ev_g, ev_b):
    """R.kit() mit harter Kick und Snare, Toms nach P, Gitarren- und Bass-Toenen (nur die, die das Stueck braucht)."""
    kit0 = R.kit()
    kit0["kick"] = KL.kick_hart()
    kit0["snare"] = KL.snare_hart()
    kit0["tomE"] = R.tom3(P["toms"][0], 24)
    kit0["tomB"] = R.tom3(P["toms"][1], 25)
    for m in S.namen(ev_g, "gp"):
        kit0["gp%d" % m] = KL.kraftakkord(m, 0.07, 0.24, dunkel=True, seed=m)
    for m in S.namen(ev_g, "go"):
        kit0["go%d" % m] = KL.kraftakkord(m, 0.55, 1.4, seed=m)
    for m in S.namen(ev_g, "gl"):
        kit0["gl%d" % m] = KL.gitarre([m], 0.9, 2.0, vib=0.006, seed=m)
    for m in S.namen(ev_b, "bm"):
        kit0["bm%d" % m] = KL.bass_ton(m, 0.10, 0.35)
    for m in S.namen(ev_b, "bl"):
        kit0["bl%d" % m] = KL.bass_ton(m, 0.45, 1.4)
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
    """Rohe Chorflaeche (r25-1) fuer dieses Tempo: Takte aus dem Plan, Takt = 240/BPM Sekunden; je Tempo einmal im Zwischenspeicher."""
    pk = Path(cache) / ("raw-chor-r28-%d.pkl" % P["bpm"])
    if pk.exists():
        return pickle.loads(pk.read_bytes())
    notes, t = [], 0
    for ch, nb in P["plan"]:
        for m in P["chords"][ch]:
            notes.append((t * R.BAR, nb * R.BAR + 0.3, m, 0.9))
        t += nb
    raw = B6.render_par(pool, notes, B6._chor_note)
    pk.write_bytes(pickle.dumps(raw))
    return raw


def rohbau(pool, P, cache, kit0, ev, ev_g, ev_b):
    pad = 4.0
    raw = chor_roh(pool, P, cache)
    choir = B6.choir_post6(raw[-n_of(pad):] + raw, P["formant"], P["low"], pad, zyklen=P["zyklen"])
    drums = R.hits([e for e in ev if e[1] != "hat"], kit0, 101, 1.5)
    hats = R.hits([e for e in ev if e[1] == "hat"], kit0, 201, 1.5)
    bass = R.hits(ev_b, kit0, 301, 0.0)
    gitarre = R.hits(ev_g, kit0, 401, 0.0)
    tiny = [1e-4 * math.sin(2 * math.pi * 220.0 * i / SR) for i in range(R.N)]
    rs0 = dict(bell=list(tiny), choir=choir, bass=bass, drums=drums, hats=hats, motiv=gitarre)
    return rs0, gitarre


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
        tab = {i: d - ch for i, d in v.items() if i != "Glocke"}
        print("Abstaende zur Chorflaeche (Lauf %d, Fenster %s, Chorflaeche %.1f dBFS): %s" % (lauf, B8.FENSTER, ch, {i: round(d, 1) for i, d in tab.items()}), flush=True)
        if lauf == 1:
            return tab
        for key, nm in (("bass", "Bass"), ("drums", "Kick"), ("motiv", "Chor-Motiv")):
            B8.MIX0[key] += ZIELE[nm] - tab[nm]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--bpm", type=int, required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--cache", default=os.environ.get("SILVERASH_MUSIK_CACHE"))
    ap.add_argument("--pegel", action="store_true")
    ap.add_argument("--flaeche-db", type=float, default=0.0, help="Chorflaeche nach der Kalibrierung um so viele dB leiser (positiv = leiser)")
    ap.add_argument("--gitarre-ziel", type=float, default=None, help="Abstand der Gitarre zur Chorflaeche im Fenster in dB (Standard -3,0)")
    ap.add_argument("--name", default=None, help="Dateiname ohne Endung (Standard kampf-r28-BPM-2x)")
    a = ap.parse_args()
    bpm = a.bpm
    if a.gitarre_ziel is not None:
        ZIELE["Chor-Motiv"] = a.gitarre_ziel
    B7.setup()
    P = S.STUECKE[bpm]
    out, tmp, cache = Path(a.aus), Path(a.tmp), a.cache
    out.mkdir(parents=True, exist_ok=True)
    tmp.mkdir(parents=True, exist_ok=True)
    Path(cache).mkdir(parents=True, exist_ok=True)
    B15.NAME = (a.name or "kampf-r28-%d-2x" % bpm) + "%.0s"
    senken_anpassen(P)
    B14.HP["motiv"] = 90                                  # Gitarre: Hochpass 90 Hz statt 150 Hz des frueheren Motivs
    t0 = time.time()
    print("Kampf-Stueck %d BPM (%s, %d Takte = %.1f s je Durchlauf, Takt %.3f s)" % (bpm, P["tonart"], P["bars"], P["bars"] * R.BAR, R.BAR), flush=True)
    ev_g, ev_b = S.gitarre_events(P), S.bass_events(P)
    kit0 = kit_bauen(P, ev_g, ev_b)
    ev = ev_kit(P)
    print("Ereignisse: Schlagwerk %s, Gitarre %d, Bass %d" % ({n: sum(1 for e in ev if e[1] == n) for n in sorted({e[1] for e in ev})}, len(ev_g), len(ev_b)), flush=True)
    B14.schlagwerk_bus = B17._orig_bus                    # die Tick-Messung von r17 teilt durch null, wenn es keinen Ersatz-Tick gibt
    B15.STIMMEN = ()                                      # keine Ersatz-Snare: die harte Snare steht im Kit
    with Pool(8) as pool:
        B8.MIX0.update(R.MIX)
        rs0, motiv_b = rohbau(pool, P, cache, kit0, ev, ev_g, ev_b)
        print("Rohspuren fertig (%.0f s)" % (time.time() - t0), flush=True)
        pk_a = max(abs(v) for v in motiv_b)
        tab = kalibrieren(pool, rs0, motiv_b, pk_a, kit0, ev)
        B8.MIX0["choir"] -= a.flaeche_db      # R.MIX ist eine Verstaerkung in dB (kleiner = leiser)
        print("Chorflaeche %+.1f dB gegenueber der Kalibrierung (MIX choir %.2f)" % (-a.flaeche_db, B8.MIX0["choir"]), flush=True)
        rs0 = dict(rs0, bell=[0.0] * R.N)
        mix_fin = dict(B8.mit_stufe(B14.B_R9B))
        print("Mischpegel (R.MIX vor Schlagwerk-Korrektur, dB): %s" % {k: round(v, 2) for k, v in mix_fin.items()}, flush=True)
        if a.pegel:
            return
        ziel = B9._lufs_datei(["-i", str(REF)])
        print("Ziel-Lautheit (%s) %.2f LUFS" % (REF.name, ziel), flush=True)
        sha = []
        B17._ev.clear()
        B17._ev.extend(ev)
        B15.stueck("a", rs0, motiv_b, pk_a, kit0, ev, tmp, out, ziel, sha, pool)
        print("=== Kampf-Stueck %d BPM fertig (%.0f s)" % (bpm, time.time() - t0), flush=True)
    with open(out / ("wav-kampf-r28-%d.sha256" % bpm), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
