"""Runde 44 (Issue #907): Kampf-Track fuer normale Kaempfe auf der Basis assets/audio/musik-katakomben.ogg (e-Moll, 60 BPM, 64 s, unveraendert im Klang).
Darueber nur die abgenommenen Klaenge des Boss-Tracks (boss-r43): Kick, Hi-Hat, gezupfter Synth (Arp, Staerke a, Pegel je Ton wie in boss-r40-a/boss-r43).
Kein Chor-Riser, keine Pumpe, kein Drop, keine Orgel. Der Beat laeuft mit 120 BPM (Takt 2,0 s) = genau doppelt so schnell wie die Basis (Schlag 1,0 s);
32 Takte = 64 s = eine Basis-Schleife, jeder Takt beginnt auf einem Schlag der Basis, die Akkordgrenzen (16, 32, 48 s) fallen auf Takt 9, 17, 25.
  a  Beat laeuft durch: Kick-Muster "9..7..9...7..8.." wie Phase 1 von boss-r42-a (Boss-Kick-Muster), Hi-Hat "9353735393537353" x 0,8 (Pegel wie dort bis Takt 8).
  b  ruhiger: Kick nur auf 1 und 3 ("9.......8......."), sonst (Hi-Hat, Synth, Basis, Hall) sample-gleich zu a.
Synth-Toene an die Katakomben-Akkorde angepasst (musik_erzeugen.KATA_CHORDS): Takt 1-8 Em (E G H), 9-16 C (C E G), 17-24 Am (A C E), 25-32 Hm (H D Fis);
Figur wie im Boss-Track (Wurzel +24, Terz, Quinte, Oktave, Oktave+Terz), je Akkordblock die ersten vier Takte aufgelockert (Achtel), die letzten vier dicht (Sechzehntel).
Schleife: Stems werden mit 6 s Vorlauf-/Nachlaufpuffer gerendert; was ueber das Ende ragt (Hall, Ausklang), klingt am Anfang weiter; Duck der Basis kreisfoermig.
Pegel: Kick/Hi-Hat nach B.ZIEL, Synth-Stem mit demselben Gewinn wie in boss-r42-a (gdb aus dem Boss-Ereignislauf: Stem-LUFS roh -40,3), dann Gesamtnormierung auf -23,0 LUFS.
Aufruf (Pfade D:/...): python bauen_r44.py --tmp <ordner> --aus <ordner> [--basis <musik-katakomben.ogg>] [--var a,b]
Schreibt <aus>/kampf-r44-<v>.ogg (+png); im Temp-Ordner stems44-<v>.pkl, info44-<v>.json, ref44.json.
"""
import argparse
import array
import json
import math
import pickle
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde39"))
import bauen_r39 as R39  # noqa: E402
from synth import SR, lin, n_of, reverb, write_wav  # noqa: E402

R38 = R39.R38
B = R39.B
BAR, STEP = B.BAR, B.STEP          # 2,0 s und 0,125 s
BARS = 32
LAENGE = BARS * BAR                # 64,0 s
PAD = 6.0
ARP_DB = -14.0                     # wie boss-r42-a (R42.ARP_DB), gegenueber r38-a
BASIS_PFAD = HERE.parents[4] / "assets" / "audio" / "musik-katakomben.ogg"

# Akkordblock je acht Takte: (Wurzel des Synths in MIDI, Terz in Halbtonschritten); passend zu KATA_CHORDS (Em, C/E, Am/E, Hm/Fis)
BLOECKE = [(40, 3), (48, 4), (45, 3), (47, 3)]
ARP_IDX = [0, 2, 3, 2, 1, 2, 3, 4, 0, 2, 3, 2, 1, 2, 3, 2]     # wie bauen_r37.ARP_IDX
KICK_A = "9..7..9...7..8.."        # Phase 1 von boss-r42-a (Muster aus bauen_r37.stueck3)
KICK_B = "9.......8......."
HAT = "9353735393537353"
HAT_SKALA = 0.8                    # wie Takte 3-8 des Boss-Tracks


def p_(x):
    return str(x).replace("\\", "/")


def f32(c):
    return array.array("f", c)


def basis_dekodieren(pfad):
    """Basis unveraendert aus der Spiel-Datei (ffmpeg -> float, stereo, 44,1 kHz). Rueckgabe (links, rechts) als Listen."""
    raw = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", p_(pfad), "-f", "f32le", "-ac", "2", "-ar", str(SR), "-"], capture_output=True, check=True).stdout
    a = array.array("f")
    a.frombytes(raw)
    return list(a[0::2]), list(a[1::2])


def pat(m, k, key, skala=1.0):
    return [(k * BAR + i * STEP, key, int(c) / 9.0 * skala) for i, c in enumerate(m) if c != "."]


def arp_takt(k):
    wurzel, terz = BLOECKE[k // 8]
    r = wurzel + 24
    noten = [r, r + terz, r + 7, r + 12, r + 12 + terz]
    dicht = (k % 8) >= 4
    out = []
    for i, ix in enumerate(ARP_IDX):
        if dicht or i % 2 == 0:
            g = 0.9 if i % 4 == 0 else (0.7 if i % 2 == 0 else 0.5)
            out.append((k * BAR + i * STEP, "arp:%d" % noten[ix], g))
    return out


def ereignisse(v):
    kick = KICK_A if v == "a" else KICK_B
    ev = {"kick": [], "hat": [], "arp": []}
    for k in range(BARS):
        ev["kick"] += pat(kick, k, "kick")
        ev["hat"] += pat(HAT, k, "hat", HAT_SKALA)
        ev["arp"] += arp_takt(k)
    return ev


def falten(x, n):
    """Ueberstand ueber n auf den Anfang addieren (Schleife)."""
    y = list(x[:n])
    for i, v in enumerate(x[n:n + n_of(PAD)]):
        y[i] += v
    return y


def stem_lufs(ch, tmp, name):
    return R38.stem_lufs(ch, tmp, name)


def lufs_stuecke(stem, stuecke, tmp, name):
    """LUFS ueber mehrere zusammengesetzte Zeitfenster (s) eines Stereo-Stems."""
    ch = [[], []]
    for a, b in stuecke:
        i0, i1 = n_of(a), n_of(b)
        ch[0] += list(stem[0][i0:i1])
        ch[1] += list(stem[1][i0:i1])
    return stem_lufs(ch, tmp, name)


def arp_gewinn(tmp):
    """Gewinn des Synth-Stems wie in boss-r42-a: aus dem Boss-Ereignislauf (r38-a, 34 Takte). Cache: ref44.json (+ Referenzfenster des Boss-Tracks)."""
    cache = Path(tmp) / "ref44.json"
    if cache.exists():
        return json.load(open(cache))
    ev = R38.ereignisse()
    nb = n_of(B.BARS * BAR)
    res = R38.arp_stem(ev["arp"], nb, "a")
    g0 = stem_lufs([res[0], res[1]], tmp, "arpref")
    gdb = (R39.ARP_STEM_R38A + ARP_DB) - g0
    gl = lin(gdb)
    al, ar = [x * gl for x in res[0]], [x * gl for x in res[1]]
    # Kick-Stem des Boss-Tracks (Takte 3-15 wie Phase 1)
    kl = B.Klaenge()
    kev = [e for e in ev["kick"] if e[0] < 30.0]
    km = B.stem_rendern(kev, kl, nb)
    kl_, kr_ = B.pan(km, B.PAN["kick"])
    fenster = {"gelockert": [(4.0, 16.0)], "dicht": [(16.0, 30.0)]}
    ref = dict(arp_gain_db=gdb, arp_stem_lufs_roh=round(stem_lufs([al, ar], tmp, "arprefm"), 3), fenster={})
    for nm, fl in fenster.items():
        a_ = lufs_stuecke((al, ar), fl, tmp, "ra" + nm)
        k_ = lufs_stuecke((kl_, kr_), fl, tmp, "rk" + nm)
        ref["fenster"][nm] = dict(arp=round(a_, 3), kick=round(k_, 3), abstand=round(a_ - k_, 3))
    ref["faktor_kick"] = kl.faktor("kick")
    ref["faktor_arp_roh"] = None
    json.dump(ref, open(cache, "w"), indent=1)
    return ref


def gemeinsam(tmp, ev_a):
    """Hi-Hat-Stem (trocken + Send-Hall) und Synth-Stem (roh, mit Hall nach r38-a), beide als Schleife gefaltet. Gecacht; in a und b identisch."""
    cache = Path(tmp) / "gemeinsam44.pkl"
    if cache.exists():
        return pickle.loads(cache.read_bytes())
    n = n_of(LAENGE)
    npad = n + n_of(PAD)
    kl = B.Klaenge()
    hat = B.stem_rendern(ev_a["hat"], kl, npad)
    hl, hr = B.pan(hat, B.PAN["hat"])
    send = [x * B.SEND["hat"] for x in hat]
    wl = reverb(send, rt60=1.3, size=1.0, damp_hz=4000.0, tail=0.5, seed=8)[:npad]
    wr = reverb(send, rt60=1.3, size=1.0, damp_hz=4000.0, tail=0.5, seed=9)[:npad]
    g = lin(-10.0)
    hat_l = falten(hl, n)
    hat_r = falten(hr, n)
    wet_l = falten([g * x for x in wl], n)
    wet_r = falten([g * x for x in wr], n)
    # Synth: Klang a aus r38 (Hall 1,8 s, Anteil 33 %), Pegel wie boss-r42-a
    c = R38.CFG["a"]
    mono = R38.arp_mono(ev_a["arp"], npad, "a")
    res = R38.mit_hall(mono, c["rt"], c["share"], c["damp"], c["hall_lp"], B.PAN["arp"])
    out = dict(hat=(hat_l, hat_r), hat_hall=(wet_l, wet_r), arp_roh=(falten(res[0], n), falten(res[1], n)))
    out["kick_faktor"] = kl.faktor("kick")
    cache.write_bytes(pickle.dumps(out))
    return out


def kick_stem(ev_kick):
    n = n_of(LAENGE)
    npad = n + n_of(PAD)
    kl = B.Klaenge()
    m = B.stem_rendern(ev_kick, kl, npad)
    l, r = B.pan(m, B.PAN["kick"])
    return falten(l, n), falten(r, n)


def duck_kurve(ev_kick):
    n = n_of(LAENGE)
    duck = [1.0] * n
    for t, _k, g in ev_kick:
        i0 = int(t * SR)
        for j in range(int(0.5 * SR)):
            w = 1.0 - (1.0 - lin(-B.DUCK_DB * g)) * math.exp(-(j / SR) / B.DUCK_TAU)
            i = (i0 + j) % n
            if w < duck[i]:
                duck[i] = w
    return duck


def bauen(v, basis, ref, gem, aus, tmp):
    n = n_of(LAENGE)
    ev = ereignisse(v)
    kl_, kr_ = kick_stem(ev["kick"])
    duck = duck_kurve(ev["kick"])
    bl = [a * d for a, d in zip(basis[0], duck)]
    br = [a * d for a, d in zip(basis[1], duck)]
    gl = lin(ref["arp_gain_db"])
    al = [x * gl for x in gem["arp_roh"][0]]
    ar = [x * gl for x in gem["arp_roh"][1]]
    hl, hr = gem["hat"]
    wl, wr = gem["hat_hall"]
    L = [a + b + c + d + e for a, b, c, d, e in zip(bl, kl_, hl, wl, al)]
    R = [a + b + c + d + e for a, b, c, d, e in zip(br, kr_, hr, wr, ar)]
    # Spitze vor der Lautheitsmessung begrenzen (write_wav schneidet ueber 1 ab)
    pk0 = max(max(abs(x) for x in L), max(abs(x) for x in R))
    vor = 0.5 / pk0
    (Ln, Rn), i, pk, g = B.normieren([[x * vor for x in L], [x * vor for x in R]], -23.0, tmp, "kampf44-" + v, spitze_max=-1.0)
    g_ges = g + 20 * math.log10(vor)          # Gesamtverstaerkung roh -> Ausgabe
    name = Path(aus) / ("kampf-r44-%s.ogg" % v)
    B.ogg_schreiben([Ln, Rn], name, tmp, sha=False)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(name), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p_(name.with_suffix(".png"))], check=True)
    sl = lambda ch, nm: stem_lufs(list(ch), tmp, nm + "-" + v)
    roh = dict(kick=sl((kl_, kr_), "k44"), hat=sl([[a + b for a, b in zip(hl, wl)], [a + b for a, b in zip(hr, wr)]], "h44"), arp=sl((al, ar), "a44"), basis=sl((bl, br), "b44"))
    info = dict(variante=v, laenge_s=LAENGE, roh_lufs=round(i, 3), spitze_roh_dbfs=round(pk, 2), verstaerkung_db=round(g_ges, 4), vor_skalierung_db=round(20 * math.log10(vor), 3),
                stem_lufs_roh={k: round(x, 3) for k, x in roh.items()}, stem_lufs_ausgabe={k: round(x + g_ges, 3) for k, x in roh.items()},
                arp_gain_db=round(ref["arp_gain_db"], 3), kick_zahl=len(ev["kick"]), hat_zahl=len(ev["hat"]), arp_zahl=len(ev["arp"]))
    json.dump(info, open(Path(tmp) / ("info44-%s.json" % v), "w"), indent=1)
    json.dump({s: [(round(t, 4), k, round(x, 3)) for t, k, x in ev[s]] for s in ev}, open(Path(tmp) / ("ereignisse44-%s.json" % v), "w"))
    sd = dict(kick=(f32(kl_), f32(kr_)), hat=(f32(hl), f32(hr)), hat_hall=(f32(wl), f32(wr)), arp=(f32(al), f32(ar)), basis_duck=(f32(bl), f32(br)),
              mix_roh=(f32(L), f32(R)), duck=f32(duck), g_db=g_ges)
    Path(tmp, "stems44-%s.pkl" % v).write_bytes(pickle.dumps(sd))
    print(v, json.dumps(info), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", default=str(BASIS_PFAD))
    ap.add_argument("--var", default="a,b")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    Path(a.tmp).mkdir(parents=True, exist_ok=True)
    basis = basis_dekodieren(a.basis)
    assert len(basis[0]) == n_of(LAENGE), len(basis[0])
    ref = arp_gewinn(a.tmp)
    print("Referenz Boss:", json.dumps(ref), flush=True)
    gem = gemeinsam(a.tmp, ereignisse("a"))
    print("gemeinsame Stems fertig", flush=True)
    for v in a.var.split(","):
        bauen(v, basis, ref, gem, a.aus, a.tmp)
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
