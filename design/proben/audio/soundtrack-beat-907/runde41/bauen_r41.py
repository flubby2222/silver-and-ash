"""Runde 41 (Issue #907): boss-r40-a (Basis, Kick, Hi-Hat, gezupfter Synth bei ARP_DB -14, Pumpe) plus CHOR.
Kick-, Hi-Hat-, Arp-, Basis- und Pumpe-Spur kommen unveraendert aus bauen_r39/bauen_r40 (Monkeypatch ARP_DB = -14). Neu:
  * Chor (klang_r41): Einsatz bei 34 s (Takt 17, Haelfte des Stuecks), Anschwellen (smootherstep) bis 52 s, danach voll; langer Hall (5,5 s).
    Pegel so, dass der Chor-Stem im letzten Drittel (ab 45,3 s) 3 LU ueber dem Pumpe-Stem liegt.
  * Pumpe UND Chor klingen gemeinsam aus: dieselbe Kosinus-Kurve von 58 s bis 68 s (klang_r41.ausklingen), beide enden bei 68 s.
    Kick, Hi-Hat, Arp und Basis behalten ihre Ausblendung wie in r40-a (Kosinus ab 64,5 s).
Aufruf (Pfade D:/...): python bauen_r41.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl> [--var a,b] [--probe]
Schreibt je Fassung boss-r41-<v>.ogg (+png), info41-<v>.json und stems41-<v>.pkl (Stems als float32, nur im Temp-Ordner), mit --probe klang-chor-<v>.ogg.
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
import bauen_r39 as R39  # noqa: E402
import klang_r41 as K  # noqa: E402
from synth import SR, lin, n_of, write_wav  # noqa: E402

R38 = R39.R38
B = R39.B
O = R38.O
BAR = B.BAR
ARP_DB = -14.0          # wie boss-r40-a
HEAVY_LUFS = -24.2
CHOR_UEBER_PUMPE = 3.0  # LU im letzten Drittel (Richtwert des Auftrags: 2 bis 4)
HALL = dict(rt=5.5, share=0.55, damp=2500.0, hall_lp=4000.0)
DRITTEL = 68.0 * 2.0 / 3.0


def p_(x):
    return str(x).replace("\\", "/")


def f32(ch):
    return array.array("f", ch)


def lufs_ab(chans, tmp, name, von, bis):
    """Stem-LUFS im Fenster von..bis (s)."""
    i0, i1 = n_of(von), n_of(bis)
    return R39.stem_lufs([list(c[i0:i1]) for c in chans], tmp, name)


def chor_stem(v, tmp, n):
    """Chor (L, R) mit Hall, nachgeglaettetem Pegel und Anschwellen, OHNE gemeinsames Ausklingen und ohne Pegelanpassung (Spitze der trockenen Spur 1). Roh wird gecacht."""
    cache = Path(tmp) / ("chor-roh-%s.pkl" % v)
    if cache.exists():
        roh = pickle.loads(cache.read_bytes())
    else:
        roh = K.chor_roh(v, n)
        cache.write_bytes(pickle.dumps(roh))
    l, r, dl, dr, wl, wr = R38.mit_hall(roh, HALL["rt"], HALL["share"], HALL["damp"], HALL["hall_lp"], 0.0)
    anteil = R38.anteil((l, r, dl, dr, wl, wr))
    # Pegel nach dem Hall glaetten (Akkord-/Vokalwechsel und Hallfahne ueberlagerten sonst das Anschwellen), erst danach die Anschwell-Huellkurve
    l, r = K.pegel_glaetten_st(l, r, n_of(K.T_EIN))
    w = [K.anschwellen(i / SR) for i in range(len(l))]
    l = [x * y for x, y in zip(l, w)]
    r = [x * y for x, y in zip(r, w)]
    return l, r, roh, anteil


def mit_ausklingen(l, r, n):
    """Blenden wie alle Spuren (Einblenden 10 ms, Kosinus ab 64,5 s) und die gemeinsame Kurve 58 s bis 68 s."""
    a, b = list(l), list(r)
    R38.blenden(a, b, n)
    e = [K.ausklingen(i / SR) for i in range(n)]
    return [x * w for x, w in zip(a, e)], [x * w for x, w in zip(b, e)]


def bauen(v, basis, heavy, aus, tmp):
    n = n_of(B.BARS * BAR)
    R39.ARP_DB = ARP_DB
    L, R, info, ev, stems = R39.mischen(basis, None, tmp, HEAVY_LUFS, "r41" + v)
    hl, hr = heavy
    g1 = R39.stem_lufs([hl, hr], tmp, "heavy41-" + v)
    gh = HEAVY_LUFS - g1
    hl = [x * lin(gh) for x in hl]
    hr = [x * lin(gh) for x in hr]
    pumpe_unfaded = (hl, hr)
    ph = mit_ausklingen(hl, hr, n)
    cl, cr, roh, hall_anteil = chor_stem(v, tmp, n)
    # Spitze auf 0,5 (die Wav-Messung wuerde sonst bei Pegeln ueber 1 abschneiden und den Chor zu leise messen)
    sp = 0.5 / max(max(abs(x) for x in cl), max(abs(x) for x in cr))
    cl = [x * sp for x in cl]
    cr = [x * sp for x in cr]
    ch = mit_ausklingen(cl, cr, n)
    ch_voll = (list(cl), list(cr))      # Chor ohne Blenden und ohne gemeinsames Ausklingen (fuer die Pruefung des Endes)
    # Pegel: Chor-Stem im letzten Drittel = Pumpe-Stem im letzten Drittel + CHOR_UEBER_PUMPE
    lp_ = lufs_ab(ph, tmp, "p41d-" + v, DRITTEL, 68.0)
    lc_ = lufs_ab(ch, tmp, "c41d-" + v, DRITTEL, 68.0)
    gc = lp_ + CHOR_UEBER_PUMPE - lc_
    ch = ([x * lin(gc) for x in ch[0]], [x * lin(gc) for x in ch[1]])
    ch_voll = ([x * lin(gc) for x in ch_voll[0]], [x * lin(gc) for x in ch_voll[1]])
    L = [a + b + c for a, b, c in zip(L, ph[0], ch[0])]
    R = [a + b + c for a, b, c in zip(R, ph[1], ch[1])]
    (L, R), i, pk, g = B.normieren([L, R], -23.0, tmp, "kampf41-" + v, spitze_max=-1.0)
    sl = lambda c, nm: R39.stem_lufs(list(c), tmp, nm)
    base = [(basis[0] * 3)[:len(L)], (basis[1] * 3)[:len(L)]]
    roh_l = {"kick": sl(stems["kick"], "k41"), "hat": sl(stems["hat"], "h41"), "arp": sl(stems["arp"], "a41"),
             "pumpe": sl(pumpe_unfaded, "p41"), "basis": sl(base, "b41")}
    info = dict(variante=v, arp_db_gegen_r38a=ARP_DB, roh_lufs=round(i, 2), verstaerkung_db=round(g, 4), spitze_dbfs=round(pk + g, 2),
                chor_gain_db=round(gc, 3), pumpe_gain_db=round(gh, 3), chor_hall_anteil=round(hall_anteil, 3),
                chor_hall_rt60_s=round(O.hall_rt60(HALL["rt"], HALL["damp"]), 2),
                stem_lufs_roh={k: round(x, 3) for k, x in roh_l.items()},
                stem_lufs_ausgabe={k: round(x + g, 3) for k, x in roh_l.items()})
    name = Path(aus) / ("boss-r41-%s.ogg" % v)
    B.ogg_schreiben([L, R], name, tmp, sha=False)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(name), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p_(name.with_suffix(".png"))], check=True)
    json.dump(info, open(Path(tmp) / ("info41-%s.json" % v), "w"), indent=1)
    sd = {"kick": stems["kick"], "hat": stems["hat"], "arp": stems["arp"], "pumpe": ph, "pumpe_unfaded": pumpe_unfaded, "chor": ch, "chor_voll": ch_voll, "chor_gain_lin": lin(gc)}
    sd = {k: (tuple(f32(c) for c in x) if isinstance(x, (tuple, list)) else x) for k, x in sd.items()}
    sd["g_db"] = g
    sd["gesamt"] = (f32(L), f32(R))
    Path(tmp, "stems41-%s.pkl" % v).write_bytes(pickle.dumps(sd))
    print(v, json.dumps(info), flush=True)
    return roh, gc


def probe(v, roh, aus, tmp):
    """Einzelprobe: nur der Chor, 11 s aus dem vollen Teil (51 bis 62 s: Em, Am, D), Hall laeuft 4 s aus. Auf -23 LUFS (Stereo)."""
    i0, i1 = n_of(51.0), n_of(62.0)
    seg = list(roh[i0:i1])
    nf_i, nf_o = n_of(1.5), n_of(1.0)
    for j in range(nf_i):
        seg[j] *= 0.5 - 0.5 * math.cos(math.pi * j / nf_i)
    for j in range(nf_o):
        seg[-1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / nf_o)
    mono = seg + [0.0] * n_of(4.0)
    l, r, *_ = R38.mit_hall(mono, HALL["rt"], HALL["share"], HALL["damp"], HALL["hall_lp"], 0.0)
    n = len(l)
    nf = n_of(1.5)
    for j in range(nf):
        w = 0.5 - 0.5 * math.cos(math.pi * j / nf)
        l[n - 1 - j] *= w
        r[n - 1 - j] *= w
    (l, r), i, pk, g = B.normieren([l, r], -23.0, tmp, "probe41-" + v, spitze_max=-1.5)
    name = Path(aus) / ("klang-chor-%s.ogg" % v)
    B.ogg_schreiben([l, r], name, tmp, sha=False)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(name), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p_(name.with_suffix(".png"))], check=True)
    print("klang-chor-%s: roh %.1f LUFS, Verstaerkung %.1f dB, Spitze %.1f dBFS, Laenge %.1f s" % (v, i, g, pk + g, n / SR), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    ap.add_argument("--var", default="a,b")
    ap.add_argument("--probe", action="store_true")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    basis = B.basis_laden(a.basis)
    heavy = R39.heavy_stems(a.tmp, R38.ereignisse())[3]
    for v in a.var.split(","):
        roh, _ = bauen(v, basis, heavy, a.aus, a.tmp)
        if a.probe:
            probe(v, roh, a.aus, a.tmp)


if __name__ == "__main__":
    main()
