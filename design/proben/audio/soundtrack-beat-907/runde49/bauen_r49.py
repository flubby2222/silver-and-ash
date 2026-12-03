"""Runde 49 (Issue #907): drei Schlagzeug-Saetze auf der UNVERAENDERTEN Basis assets/audio/musik-katakomben.ogg (60 BPM, e-Moll, 64 s).
Je Stueck genau ein Satz (klang_r49.py), sonst nichts: kein Herzschlag-Element, kein Synth, keine Gegenstimme, kein Puls, keine Melodie. Kein Ducking, keine Pegelkurve.
Die Schlaege liegen auf dem Raster der Basis (Takt 2,0 s, 16 Schritte; Basis-Herzschlag auf Taktbeginn).
Hall: der Hall der Basis (musik_klang.REVERB, Seeds 6/7), je Klang mit eigenem Hall-Anteil; Einbettung wie r47 (trocken 1,0, Hall 0,70); danach dieselbe PS1-Kette wie die Basis.
Vorverstaerkung auf Spitze 0,5 VOR der Kette (Ursache des Knisterns in Runde 47, siehe messwerte.md Runde 48). Pegel des Satzes: Lautheit des Stems = Lautheit der Basis + REL_DB.
Ausgabe je Satz: kampf-r49-<v>.ogg (64 s, -23,0 LUFS, Spitze <= -1 dBFS) und drums-r49-<v>.ogg (8 s, der Satz allein, Schleife aus 4 Takten, ebenfalls -23,0 LUFS).
Aufruf: python bauen_r49.py --tmp <ordner> --aus <ordner> [--var a,b,c] [--rel -5]
"""
import argparse
import json
import math
import pickle
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
for p in ("runde47", "runde46", "runde45", "runde44"):
    sys.path.insert(0, str(HERE.parent / p))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
sys.path.insert(0, str(HERE))
import bauen_r47 as R  # noqa: E402
import klang_r49 as K  # noqa: E402
from synth import SR, lin, n_of  # noqa: E402

BA = R.BA
B = R.B
R44 = R.R44
VOR_SPITZE = 0.499
KURZ_TAKTE = 4
REL_DB = -5.0


def trocken_kanal(v, ch, bars):
    """Trockenes Signal und Hall-Eingang eines Kanals (gepolstert), alle Klaenge des Satzes v."""
    n = n_of(bars * K.BAR)
    stm = K.stimmen(v)
    dry, wi = BA.leer(n), BA.leer(n)
    for t, nm, g in K.ereignisse(v, bars):
        _f, pegel, pan, hall = K.SAETZE[v][nm]
        ang = (pan + 1.0) * math.pi / 4.0
        gc = (math.cos(ang) if ch == 0 else math.sin(ang)) * math.sqrt(2.0)
        BA.legen(dry, stm[nm], t, g * pegel * gc)
        BA.legen(wi, stm[nm], t, g * pegel * gc * hall)
    return dry, wi


def hall_job(a):
    v, ch, bars = a
    dry, wi = trocken_kanal(v, ch, bars)
    wet = R._hall1(wi, 6 if ch == 0 else 7)
    print("Hall", v, ch, bars, "fertig", flush=True)
    return (v, ch, bars), R.f32(dry), wet


def stem_job(a):
    """Einbetten, Vorverstaerkung auf Spitze 0,5, PS1-Kette. Rueckgabe (key, stem, pk_roh, vor)."""
    key, d, w, n = a
    mix = BA.einbetten([list(d[0]), list(d[1])], [list(w[0]), list(w[1])], R.EIN["dry_g"], R.EIN["wet_g"], R.EIN["lp_misch"], n)
    pk = max(max(abs(x) for x in c) for c in mix)
    vor = VOR_SPITZE / pk
    st = BA.kette([[x * vor for x in c] for c in mix])
    return key, [R.f32(c) for c in st], pk, vor


def stems_rechnen(tmp, saetze):
    pf = Path(tmp) / "stems49-roh.pkl"
    if pf.exists():
        return pickle.loads(pf.read_bytes())
    jobs = [(v, ch, bars) for v in saetze for bars in (K.BARS, KURZ_TAKTE) for ch in (0, 1)]
    hall = {}
    with ProcessPoolExecutor(max_workers=6) as ex:
        for key, d, w in ex.map(hall_job, jobs):
            hall[key] = (d, w)
    sj = []
    for v in saetze:
        for bars in (K.BARS, KURZ_TAKTE):
            sj.append(((v, bars), (hall[(v, 0, bars)][0], hall[(v, 1, bars)][0]), (hall[(v, 0, bars)][1], hall[(v, 1, bars)][1]), n_of(bars * K.BAR)))
    res = {}
    with ProcessPoolExecutor(max_workers=6) as ex:
        for key, st, pk, vor in ex.map(stem_job, sj):
            res[key] = dict(stem=st, pk_roh=pk, vor=vor)
            print("Stem", key, "Spitze roh %.3f, Vorverstaerkung %.3f" % (pk, vor), flush=True)
    pf.write_bytes(pickle.dumps(res))
    return res


def png(name):
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", R.p_(name), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", R.p_(Path(name).with_suffix(".png"))], check=True)


def bauen(v, basis, aus, tmp, roh, rel_db):
    n = n_of(K.BARS * K.BAR)
    st = roh[(v, K.BARS)]["stem"]
    bas_l = BA.stem_lufs_([list(basis[0]), list(basis[1])], tmp, "b49-basis")
    r = BA.stem_lufs_(st, tmp, "s49-%s-drums" % v)
    ziel = bas_l + rel_db
    g = ziel - r
    gl = lin(g)
    xl, xr = [s * gl for s in st[0]], [s * gl for s in st[1]]
    L = [a + b for a, b in zip(basis[0], xl)]
    R_ = [a + b for a, b in zip(basis[1], xr)]
    pk0 = max(max(abs(x) for x in L), max(abs(x) for x in R_))
    vor = VOR_SPITZE / pk0
    (Ln, Rn), i, pk, g2 = B.normieren([[x * vor for x in L], [x * vor for x in R_]], -23.0, tmp, "kampf49-" + v, spitze_max=-1.0)
    g_ges = g2 + 20 * math.log10(vor)
    name = Path(aus) / ("kampf-r49-%s.ogg" % v)
    B.ogg_schreiben([Ln, Rn], name, tmp, sha=False)
    png(name)
    # Satz allein, 8 s
    sk = roh[(v, KURZ_TAKTE)]["stem"]
    (Dl, Dr), i2, pk2, g3 = B.normieren([list(sk[0]), list(sk[1])], -23.0, tmp, "drums49-" + v, spitze_max=-1.0)
    dn = Path(aus) / ("drums-r49-%s.ogg" % v)
    B.ogg_schreiben([Dl, Dr], dn, tmp, sha=False)
    png(dn)
    info = dict(variante=v, name=K.NAMEN[v], laenge_s=K.BARS * K.BAR, basis_lufs_roh=round(bas_l, 3), stem_lufs_roh=round(r, 3), stem_ziel_lufs=round(ziel, 3), rel_db=rel_db,
                stem_gewinn_db=round(g, 3), roh_lufs=round(i, 3), spitze_roh_dbfs=round(pk, 2), verstaerkung_db=round(g_ges, 4),
                stem_lufs_ausgabe=round(ziel + g_ges, 3), basis_lufs_ausgabe=round(bas_l + g_ges, 3), vorverstaerkung=dict(pk_roh=round(roh[(v, K.BARS)]["pk_roh"], 4), vor=round(roh[(v, K.BARS)]["vor"], 4)),
                drums_allein=dict(roh_lufs=round(i2, 3), spitze_roh_dbfs=round(pk2, 2), verstaerkung_db=round(g3, 3)), ereignisse=len(K.ereignisse(v)))
    json.dump(info, open(Path(tmp) / ("info49-%s.json" % v), "w"), indent=1)
    json.dump([(round(t, 4), nm, g_) for t, nm, g_ in K.ereignisse(v)], open(Path(tmp) / ("ereignisse49-%s.json" % v), "w"))
    sd = dict(basis=(R.f32(basis[0]), R.f32(basis[1])), g_db=g_ges, stem_gain_db=g, stem=(R.f32(xl), R.f32(xr)), stueck=(R.f32(Ln), R.f32(Rn)), vor_mix=vor,
              drums_allein=(R.f32(Dl), R.f32(Dr)))
    Path(tmp, "stems49-%s.pkl" % v).write_bytes(pickle.dumps(sd))
    print(v, json.dumps(info), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", default=str(R.BASIS_PFAD))
    ap.add_argument("--var", default="a,b,c")
    ap.add_argument("--rel", type=float, default=REL_DB)
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    basis = R44.basis_dekodieren(a.basis)
    assert len(basis[0]) == n_of(K.BARS * K.BAR)
    vs = a.var.split(",")
    roh = stems_rechnen(a.tmp, vs)
    for v in vs:
        bauen(v, basis, a.aus, a.tmp, roh, a.rel)
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
