"""Hoerprobe Soundtrack mit Beat, Runde 21 (Issue #907): die Stuecke 3 (Marsch), 4 (Puls), 5 (Pedal) harmonisch bereinigt und vereinfacht (Konfiguration stuecke_r21.py).

Aufruf:  python bauen_r21.py --stueck N --pruefen                         Teile- und Fensterpruefung ohne Bau
         python bauen_r21.py --stueck N --tmp <ordner> --aus <ordner>    Stueck N bauen (braucht SILVERASH_MUSIK_CACHE als festen Ordner ausserhalb des Repositorys)
Rezept (unveraendert aus r18-b): Klangquellen und Mischung Runde 14, kurzer Tick statt Snare/Geisterschlag (Runde 17, +6 dB, Kit "a"),
Chor-Motiv als acht Stimmen (r18 "b"), Motiv hinter der Chorflaeche, Lautheit auf die von runde15/hub-r15-c-2x.ogg.
Neu je Stueck (stuecke_r19.py): Tonart, Akkorde, Motiv, Glocken, Tempo, Laenge, Gewichtskurven, Schlagmuster, Teile.
Die Mischpegel (R.MIX) werden je Stueck so abgeglichen, dass die Abstaende zur Chorflaeche im Fenster die von r18-b sind (siehe ZIELE).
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

nr0 = None
for i, a in enumerate(sys.argv):
    if a == "--stueck":
        nr0 = sys.argv[i + 1]
if nr0:
    os.environ["SILVERASH_STUECK"] = nr0          # vor den Importen und vor dem Pool: Worker erben es
    os.environ["SILVERASH_MODUL"] = "stuecke_r21"

import bauen_r17 as B17  # noqa: E402,I001
import bauen_r18 as B18  # noqa: E402
import bauen_r15 as B15  # noqa: E402
import bauen_r14 as B14  # noqa: E402
import bauen_r11 as B11  # noqa: E402
import bauen_r9 as B9  # noqa: E402
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r6 as B6  # noqa: E402
import bauen_r5 as B5  # noqa: E402
import bauen_r3 as R  # noqa: E402
import stuecke_r21 as S  # noqa: E402
import klaenge_r21 as Q  # noqa: E402
import stuecke_r19 as S19  # noqa: E402
from synth import n_of  # noqa: E402
import musik_klang as K  # noqa: E402

REF = HERE / "runde15" / "hub-r15-c-2x.ogg"
# Abstaende zum Fensterpegel der Chorflaeche (dB), gemessen an r18-b (Chorflaeche -23,1 dBFS im Fenster vor der Kette)
ZIELE = {"Kick": -1.4, "Bass": -0.7, "Glocke": -3.1, "Chor-Motiv": -6.3}
R18B_MIX = dict(bell=-6.0, choir=-1.0, bass=-11.0, drums=-1.8, motiv=-10.0)


def tom_kit(P, kit0):
    """Toene der Toms je Tonart (Hub: E2/H1) und die gestimmten Stoesse des Bass-Solos."""
    kit0["tomE"] = R.tom3(P["toms"][0], 24)
    kit0["tomB"] = R.tom3(P["toms"][1], 25)
    import bauen_musik as M
    for m in S19.bass_midi(P):
        kit0["bm%d" % m] = M.sub(m, 0.22, 1.9)
    return kit0


def senken_anpassen(P):
    """Die Senken von r14 hingen an E-Moll (Bass-Quinte 61 Hz, Motiv 332 Hz); hier wandern sie mit der Tonart (gleicher Abstand zu den Toenen)."""
    r0 = P["roots"][0]
    q = K.hz(r0 - 12 + 7)
    m = K.hz(r0 + 24)
    B14.SENKEN["kick"] = [(round(q, 1), 1.5, -3.0)]
    B14.SENKEN["choir"] = [(241, 1.2, -1.5), (round(m * 1.025, 1), 0.9, -2.0)]
    B14.SENKEN["bell"] = [(round(m, 1), 2.5, -4.0)]
    print("Senken mit der Tonart: Kick %.1f Hz (Bass-Quinte), Chor %.1f Hz, Glocke %.1f Hz (Motiv-Grundton %d)" % (q, m * 1.025, m, r0 + 24), flush=True)


def ev_kit(P):
    ev = [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]
    return ev


_reduktion0 = B14.reduktion


def _reduktion_leer(ein, aus, block=882):
    """Stueck 3 ohne Motiv: eine stumme Spur hat keine Gain-Reduktion (B14.reduktion rechnet log10(0))."""
    if max(abs(v) for v in ein[0]) == 0.0:
        return 0.0, 0.0, 0.0, 0.0
    return _reduktion0(ein, aus, block)


B14.reduktion = _reduktion_leer


def rohbau(pool, P, cache, nr, var):
    """Rohspuren: Chorbett, Glocke, Bass, Schlagwerk unveraendert aus Runde 20 (Cache); nur das Motiv wird neu gerendert.
    Stueck 3 (Basis r19, Nachtrag der Leitung): das echte r19-Motiv (die Kalibrierung braucht es; es wird erst danach stummgeschaltet).
    Stueck 4: eine der drei Stimmen aus klaenge_r21.py statt Chor-Stimme, ohne Chor-Nachfilter.
    Stueck 5: die Chor-Stimme (r18 "b") mit den vereinfachten Phrasen."""
    rs0, motiv_b = pickle.loads((Path(cache) / ("roh-r%d-%d.pkl" % (19 if nr == 3 else 20, nr))).read_bytes())
    if nr == 3:
        return rs0, motiv_b
    pk = Path(cache) / ("roh-r21-%d%s.pkl" % (nr, "-" + var if var else ""))
    if pk.exists():
        return pickle.loads(pk.read_bytes())
    pad = 4.0
    mn = B6.motiv_notes6()
    if nr == 4:
        motiv_b = B6.render_par(pool, mn, Q.FN[var])
    else:
        m_raw = B6.render_par(pool, mn, B18.FN["b"])
        motiv_b = B6.choir_post6(m_raw[-n_of(pad):] + m_raw, R.FORMANT, B5.LOW_MOTIV, pad)
    rs0 = dict(rs0, motiv=motiv_b)
    res = (rs0, motiv_b)
    pk.write_bytes(pickle.dumps(res))
    return res


def tick_pruefen(kit0, ev):
    """Misst die Frequenz des Ticks (Spitze der ersten 40 ms, Suchlauf 150-400 Hz in 1-Hz-Schritten) im fertigen Kit."""
    kit, _ = B15.kit_fassung(kit0, ev, "a")
    x = kit["snare"]
    x = x[0] if x and not isinstance(x[0], float) else x
    seg = x[:n_of(0.040)]
    best = max(range(150, 400), key=lambda f: abs(sum(v * complex(math.cos(2 * math.pi * f * i / 44100.0), -math.sin(2 * math.pi * f * i / 44100.0)) for i, v in enumerate(seg))))
    print("Tick im Kit: Spitze bei %d Hz (gewollt %.0f Hz, B15.F0 %.0f)" % (best, B15.F0, B15.F0), flush=True)


def kalibrieren(pool, rs0, motiv_b, pk_a, kit0, ev):
    """MIX0 so verschieben, dass die Abstaende (Kick, Bass, Glocke, Motiv) zur Chorflaeche im Fenster die von r18-b sind."""
    for lauf in range(2):
        mix = B8.mit_stufe(B14.B_R9B)
        kit, _ = B15.kit_fassung(kit0, ev, "a")
        rs, k, _, _ = B11.drums_neu(rs0, kit, ev)
        mixd = dict(mix, drums=mix["drums"] + 20 * math.log10(k))
        roh = B8.trocken_roh(rs, motiv_b, pk_a, kit)
        v = B8.trocken_pegel(roh, B8.einheiten(pool, roh), mixd)
        ch = v["Chorfläche"]
        tab = {i: d - ch for i, d in v.items()}
        print("Abstaende zur Chorflaeche (Lauf %d, Fenster %s, Chorflaeche %.1f dBFS): %s" % (lauf, B8.FENSTER, ch, {i: round(d, 1) for i, d in tab.items()}), flush=True)
        if lauf == 1:
            return tab
        for key, nm in (("bass", "Bass"), ("bell", "Glocke"), ("motiv", "Chor-Motiv"), ("drums", "Kick")):
            B8.MIX0[key] += ZIELE[nm] - tab[nm]


def pruefen(P, nr):
    zeilen, bar = B7.teil_gewichte()
    print("Stueck %d (%s, %s, %d BPM, %d Takte = %.0f s, Runde %d Takte):" % (nr, P["name"], P["tonart"], P["bpm"], P["bars"], P["bars"] * 240.0 / P["bpm"], P["cycle"]))
    for name, a, b, row in zeilen:
        fehlt = [lab for k, lab in B7.NAMEN if B7.status(k, row[k]).startswith("fehlt")]
        print("  Teil %-18s Takt %2d-%2d: fehlt %s%s" % (name, a + 1, b, fehlt, "   ZU VIELE" if len(fehlt) > 2 else ""))
    ev = B7.drum_events7()
    mn = B6.motiv_notes6()
    a, b = P["fenster"]
    ok = []
    for s in range(0, P["bars"] - 3):
        e = s + 3
        w = [B7.W[k]((s + e) / 2.0) for k in ("kick", "snare", "hat", "bass", "flaeche")]
        if min(B7.W[k](x / 4.0 + s) for k in ("kick", "snare", "hat", "bass", "flaeche") for x in range(13)) < 0.95:
            continue
        glocke = any(s <= (c * B7.CYCLE + bb) < e for c in range(B7.BARS // B7.CYCLE) for bb, _, _ in B7.BELLS if (c, bb) not in B7.BELL_SKIP)
        motiv = sum(max(0.0, min(e * R.BAR, t + d) - max(s * R.BAR, t)) for t, d, _, _ in mn) / R.BAR
        toms = any(n in ("tomE", "tomB") and s * R.BAR <= t < e * R.BAR for t, n, _ in ev)
        ghost = any(n == "ghost" and s * R.BAR <= t < e * R.BAR for t, n, _ in ev)
        if glocke and motiv >= 1.2 and toms and ghost:
            ok.append((s, e, round(motiv, 2)))
    print("  Fenster gewaehlt %s; alle Instrumente da: %s" % (P["fenster"], [(s, e, m) for s, e, m in ok if (s, e) == tuple(P["fenster"])]))
    print("  moegliche Fenster (Start, Ende, Motiv-Takte):", ok[:12])


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--stueck", type=int, required=True)
    ap.add_argument("--aus")
    ap.add_argument("--tmp")
    ap.add_argument("--pruefen", action="store_true")
    ap.add_argument("--pegel", action="store_true")
    ap.add_argument("--var", default="", help="Stueck 4: a|b|c (Motivklang); Stueck 5: a (Motiv -2 dB) | b (Motiv -4 dB)")
    ap.add_argument("--trim", type=float, help="Abgleich-Trimm des Ticks in dB (Standard 0, Stueck 4: Ausgleich des Kick-Zusammenfalls)")
    a = ap.parse_args()
    nr = a.stueck
    B7.setup()                                   # wendet stuecke_r21 an (ersetzt die r19-Daten)
    P = S.STUECKE[nr]
    B15.F0 = S.TICK_HZ[nr]                       # Tick-Frequenz (Hann-Sinusstoss liest B15.F0 zur Laufzeit)
    if a.trim is not None:
        B15.TRIM_DB["a"] = B17.TRIM["a"] = a.trim
    if a.pruefen:
        pruefen(P, nr)
        return
    out, tmp = Path(a.aus), Path(a.tmp)
    cache = os.environ["SILVERASH_MUSIK_CACHE"]
    tag = "%d-%s" % (nr, a.var) if a.var else "%d" % nr
    B15.NAME = "ruhig-r21-%s-2x%%.0s" % tag
    senken_anpassen(P)
    t0 = time.time()
    with Pool(8) as pool:
        B8.MIX0.update(R.MIX)
        rs0, motiv_b = rohbau(pool, P, cache, nr, a.var)
        print("Rohspuren fertig (%.0f s)" % (time.time() - t0), flush=True)
        pk_a = max(abs(v) for v in motiv_b)
        kit0 = tom_kit(P, R.kit())
        ev = ev_kit(P)
        tick_pruefen(kit0, ev)
        tab = kalibrieren(pool, rs0, motiv_b, pk_a, kit0, ev)
        if nr == 5:
            B8.MIX0["motiv"] -= {"a": 2.0, "b": 4.0}[a.var]
            print("Motiv-Mischpegel um %.0f dB gesenkt (Fassung %s)" % ({"a": 2.0, "b": 4.0}[a.var], a.var), flush=True)
        if nr == 3:                                  # Motiv entfernen: erst nach der Kalibrierung, damit alle anderen Stimmen genau wie in r20 stehen
            rs0 = dict(rs0, motiv=[0.0] * len(motiv_b))
            motiv_b = [0.0] * len(motiv_b)
            print("Stueck 3: Motivspur auf Stille gesetzt (pk_a bleibt %.4f)" % pk_a, flush=True)
        mix_fin = dict(B8.mit_stufe(B14.B_R9B))
        print("Mischpegel Stueck %d (R.MIX vor Schlagwerk-Korrektur, dB, positiv = leiser): %s" % (nr, {k: round(v, 2) for k, v in mix_fin.items()}), flush=True)
        print("Mischpegel r18-b zum Vergleich: %s" % R18B_MIX, flush=True)
        print("Abweichung gegen r18-b: %s" % {k: round(mix_fin[k] - R18B_MIX[k], 2) for k in R18B_MIX}, flush=True)
        if a.pegel:
            return
        ziel = B9._lufs_datei(["-i", str(REF)])
        print("Ziel-Lautheit (%s) %.2f LUFS" % (REF.name, ziel), flush=True)
        sha = []
        B17._ev.clear()
        B17._ev.extend(ev)
        B15.stueck("a", rs0, motiv_b, pk_a, kit0, ev, tmp, out, ziel, sha, pool)
        print("=== Stueck %d fertig (%.0f s)" % (nr, time.time() - t0), flush=True)
    with open(out / ("wav-r21-%s.sha256" % tag), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
