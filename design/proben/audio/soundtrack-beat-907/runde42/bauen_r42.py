"""Runde 42 (Issue #907): Uebergang Phase 1 -> Chor-Riser -> Drop -> Phase 2 auf Basis von boss-r40-a (Arp -14 dB, Pumpe, 120 BPM, 68 s).
Drop bei 32,0 s (Takt 17, Taktgrenze). Riser (klang_r42): 16 s bis 32 s, Hallfahne danach (Hall wie r41: 5,5 s).
  a  Phase 1 mit vollem Beat (Basis, Kick, Hi-Hat, Arp wie r40-a), nur OHNE Pumpe
  b  Phase 1 zurueckgenommen: Basis, Hi-Hat, Arp, KEIN Kick; Kick und Pumpe setzen am Drop ein
  beide: im letzten Takt vor dem Drop (30 bis 32 s) kein Kick und keine Hi-Hat (Luecke im Schlagwerk); Pumpe bis zum Drop stumm, ab Drop sample-gleich zu r40-a;
  Phase 2 (ab 32 s) = r40-a (Kick, Hi-Hat, Arp, Basis, Pumpe), dazu nur die Hallfahne des Chors (ausgeblendet bis 41 s).
Pegel: Chor-Stem (roh, vor der Gesamtnormierung) im Hoehepunkt-Fenster 28 bis 32 s auf -24,9 LUFS (Runde 41: -21,90 LUFS im letzten Drittel, Auftrag: 3 dB leiser).
Aufruf (Pfade D:/...): python bauen_r42.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl> [--var a,b]
Schreibt boss-r42-<v>.ogg (+png), klang-chor-riser.ogg (+png); im Temp-Ordner info42-<v>.json, stems42-<v>.pkl, ref42.pkl (Referenz r40-a vor Normierung).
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
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent / "runde39"))
sys.path.insert(0, str(HERE.parent / "runde41"))
import bauen_r39 as R39  # noqa: E402
import klang_r41 as K41  # noqa: E402
import klang_r42 as K2  # noqa: E402
from synth import SR, lin, n_of  # noqa: E402

R38 = R39.R38
B = R39.B
BAR = B.BAR
ARP_DB = -14.0
HEAVY_LUFS = -24.2
DROP = K2.T_DROP
LUECKE = 2.0                 # ein Takt Luecke im Schlagwerk vor dem Drop
CHOR_ZIEL_LUFS = -24.9       # roh, Fenster 28 bis 32 s (Runde 41: -21,90, also 3 dB leiser)
FENSTER = (28.0, 32.0)
TAIL_FADE = (4.0, 9.0)       # Sekunden nach dem Drop: Hallfahne klingt bis 4 s natuerlich aus, dann Kosinus bis 9 s auf 0
HALL = K41 and dict(rt=5.5, share=0.55, damp=2500.0, hall_lp=4000.0)


def p_(x):
    return str(x).replace("\\", "/")


def f32(c):
    return array.array("f", c)


def rms(l, r, a, b):
    s = sum(x * x for x in l[a:b]) + sum(x * x for x in r[a:b])
    return math.sqrt(s / (2.0 * max(1, b - a)))


def ereignisse_fassung(orig, v):
    """Kick-/Hi-Hat-Listen mit Luecke (beide) und ohne Kick vor dem Drop (b)."""
    ev = {k: list(x) for k, x in orig.items()}
    g0 = DROP - LUECKE
    ev["hat"] = [e for e in ev["hat"] if not (g0 <= e[0] < DROP)]
    ev["kick"] = [e for e in ev["kick"] if not (e[0] < DROP and (v == "b" or e[0] >= g0))]
    return ev


def pumpe_roh(orig, tmp):
    cache = Path(tmp) / "pumpe42.pkl"
    if cache.exists():
        return pickle.loads(cache.read_bytes())
    n = n_of(B.BARS * BAR)
    m = R39.K.pumpe(orig["kick"], n)
    out = (m, list(m))
    cache.write_bytes(pickle.dumps(out))
    return out


def ab_drop(x, ramp=0.003):
    """Null vor dem Drop, ab dem Drop unveraendert (3 ms linear einblenden, damit nichts knackt)."""
    i0, nr = n_of(DROP), n_of(ramp)
    out = [0.0] * len(x)
    out[i0:] = x[i0:]
    for j in range(nr):
        out[i0 + j] *= j / nr
    return out


def riser_stem(tmp, n):
    """Chor-Stem (stereo, Laenge n, ungeaendert skaliert: Spitze 0,5). Gecacht. Siehe Kopf der Datei fuer den Aufbau."""
    cache = Path(tmp) / "riser42.pkl"
    if cache.exists():
        return pickle.loads(cache.read_bytes())
    nd = n_of(DROP)
    nh = n_of(DROP + TAIL_FADE[1] + 1.0)
    i0 = n_of(K2.T_RISER)
    roh = K2.riser_roh(nd)
    # A: konstanter Pegel, Hall, Pegel nach dem Hall glaetten (wie r41), dann Huellkurve -> Anschwellen bis zum Drop
    dry = roh + [0.0] * (nh - nd)
    l, r, *_ = R38.mit_hall(dry, HALL["rt"], HALL["share"], HALL["damp"], HALL["hall_lp"], 0.0)
    al, ar = K41.pegel_glaetten_st(l[:nd], r[:nd], i0)
    w = [K2.huellkurve(i / SR) for i in range(nd)]
    al = [x * y for x, y in zip(al, w)]
    ar = [x * y for x, y in zip(ar, w)]
    # B: Huellkurve VOR dem Hall, trocken bricht am Drop ab (5 ms Kosinus), die Hallfahne laeuft aus
    db = [x * y for x, y in zip(roh, w)]
    nf = n_of(0.005)
    for j in range(nf):
        db[nd - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / nf)
    db += [0.0] * (nh - nd)
    bl, br, *_ = R38.mit_hall(db, HALL["rt"], HALL["share"], HALL["damp"], HALL["hall_lp"], 0.0)
    fw = n_of(0.25)
    k = rms(al, ar, nd - fw, nd) / rms(bl, br, nd - fw, nd)
    fo = [1.0 if (i - nd) / SR < TAIL_FADE[0] else (0.5 + 0.5 * math.cos(math.pi * min(1.0, ((i - nd) / SR - TAIL_FADE[0]) / (TAIL_FADE[1] - TAIL_FADE[0])))) for i in range(nd, nh)]
    ol = list(al) + [k * v * f for v, f in zip(bl[nd:], fo)]
    orr = list(ar) + [k * v * f for v, f in zip(br[nd:], fo)]
    nx = n_of(0.015)
    for j in range(nx):
        u = j / nx
        i = nd - nx + j
        ol[i] = al[i] * (1 - u) + k * bl[i] * u
        orr[i] = ar[i] * (1 - u) + k * br[i] * u
    sp = 0.5 / max(max(abs(x) for x in ol), max(abs(x) for x in orr))
    ol = [x * sp for x in ol] + [0.0] * (n - nh)
    orr = [x * sp for x in orr] + [0.0] * (n - nh)
    out = (ol, orr, k)
    cache.write_bytes(pickle.dumps(out))
    return out


def lufs_ab(chans, tmp, name, von, bis):
    i0, i1 = n_of(von), n_of(bis)
    return R39.stem_lufs([list(c[i0:i1]) for c in chans], tmp, name)


def referenz(basis, orig, pumpe, tmp):
    """boss-r40-a neu gerendert (vor Normierung): Stems und Mischung fuer den Vergleich der Phase 2."""
    R38.ereignisse = lambda: orig
    L, R, info, ev, stems = R39.mischen(basis, pumpe, tmp, HEAVY_LUFS, "r42ref")
    sd = dict(kick=tuple(f32(c) for c in stems["kick"]), hat=tuple(f32(c) for c in stems["hat"]), arp=tuple(f32(c) for c in stems["arp"]),
              heavy=tuple(f32(c) for c in stems["heavy"]), mix=(f32(L), f32(R)))
    Path(tmp, "ref42.pkl").write_bytes(pickle.dumps(sd))
    return sd


def bauen(v, basis, orig, pumpe, chor, aus, tmp):
    n = n_of(B.BARS * BAR)
    ev_v = ereignisse_fassung(orig, v)
    R38.ereignisse = lambda: ev_v
    R39.ARP_DB = ARP_DB
    L, R, info, ev, stems = R39.mischen(basis, None, tmp, HEAVY_LUFS, "r42" + v)
    hl, hr = pumpe
    g1 = R39.stem_lufs([hl, hr], tmp, "pumpe42-" + v)
    gh = HEAVY_LUFS - g1
    hl = [x * lin(gh) for x in hl]
    hr = [x * lin(gh) for x in hr]
    pumpe_voll = (hl, hr)
    pl, pr = ab_drop(hl), ab_drop(hr)
    R38.blenden(pl, pr, n)
    cl, cr, k = chor
    lc = lufs_ab((cl, cr), tmp, "c42-" + v, *FENSTER)
    gc = CHOR_ZIEL_LUFS - lc
    cl = [x * lin(gc) for x in cl]
    cr = [x * lin(gc) for x in cr]
    mix0 = (L, R)
    L = [a + b + c for a, b, c in zip(L, pl, cl)]
    R = [a + b + c for a, b, c in zip(R, pr, cr)]
    (L, R), i, pk, g = B.normieren([L, R], -23.0, tmp, "kampf42-" + v, spitze_max=-1.0)
    info = dict(variante=v, drop_s=DROP, riser_beginn_s=K2.T_RISER, roh_lufs=round(i, 2), verstaerkung_db=round(g, 4), spitze_dbfs=round(pk + g, 2),
                chor_gain_db=round(gc, 3), pumpe_gain_db=round(gh, 3), riser_k=round(k, 4), chor_lufs_fenster_vor_anpassung=round(lc, 3))
    name = Path(aus) / ("boss-r42-%s.ogg" % v)
    B.ogg_schreiben([L, R], name, tmp, sha=False)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(name), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p_(name.with_suffix(".png"))], check=True)
    json.dump(info, open(Path(tmp) / ("info42-%s.json" % v), "w"), indent=1)
    sd = dict(kick=stems["kick"], hat=stems["hat"], arp=stems["arp"], pumpe=(pl, pr), pumpe_voll=pumpe_voll, chor=(cl, cr), mix_ohne_chor=(f32(mix0[0]), f32(mix0[1])))
    sd = {kk: tuple(f32(c) for c in x) for kk, x in sd.items()}
    sd["mix_ohne_chor"] = (f32([a + b for a, b in zip(mix0[0], pl)]), f32([a + b for a, b in zip(mix0[1], pr)]))
    sd["g_db"] = g
    sd["gesamt"] = (f32(L), f32(R))
    Path(tmp, "stems42-%s.pkl" % v).write_bytes(pickle.dumps(sd))
    print(v, json.dumps(info), flush=True)
    return gc, g


def probe_riser(chor, gc, aus, tmp):
    """Riser allein: 16 s bis 36 s (Anschwellen plus 4 s Hallfahne), Ende 1,5 s ausgeblendet, auf -23 LUFS."""
    cl, cr, _k = chor
    i0, i1 = n_of(K2.T_RISER), n_of(DROP + 4.0)
    l = [x * lin(gc) for x in cl[i0:i1]]
    r = [x * lin(gc) for x in cr[i0:i1]]
    n = len(l)
    nf = n_of(1.5)
    for j in range(nf):
        w = 0.5 - 0.5 * math.cos(math.pi * j / nf)
        l[n - 1 - j] *= w
        r[n - 1 - j] *= w
    (l, r), i, pk, g = B.normieren([l, r], -23.0, tmp, "riser42", spitze_max=-1.5)
    name = Path(aus) / "klang-chor-riser.ogg"
    B.ogg_schreiben([l, r], name, tmp, sha=False)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(name), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p_(name.with_suffix(".png"))], check=True)
    print("klang-chor-riser: roh %.1f LUFS, Verstaerkung %.1f dB, Spitze %.1f dBFS, Laenge %.1f s" % (i, g, pk + g, n / SR), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    ap.add_argument("--var", default="a,b")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    basis = B.basis_laden(a.basis)
    orig = R38.ereignisse()
    n = n_of(B.BARS * BAR)
    pumpe = pumpe_roh(orig, a.tmp)
    R39.ARP_DB = ARP_DB
    if not (Path(a.tmp) / "ref42.pkl").exists():
        referenz(basis, orig, pumpe, a.tmp)
        print("Referenz r40-a gerendert", flush=True)
    chor = riser_stem(a.tmp, n)
    print("Riser fertig, k=%.4f" % chor[2], flush=True)
    gcs = {}
    for v in a.var.split(","):
        gcs[v], _ = bauen(v, basis, orig, pumpe, chor, a.aus, a.tmp)
    probe_riser(chor, list(gcs.values())[0], a.aus, a.tmp)
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
