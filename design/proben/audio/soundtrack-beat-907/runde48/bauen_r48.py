"""Runde 48 (Issue #907): Kampfstueck r48 a und b auf der Basis assets/audio/musik-katakomben.ogg (unveraendert), Nachfolger von r47-a.

Teil 1, GEMESSENE URSACHE des Knisterns (siehe messwerte.md, Runde 48): Die rohe Summe aus Trocken- und Hall-Signal eines Elements (Synth) hat eine Spitze von 1,5 (ueber Vollaussteuerung).
Die PS1-Kette (ps1_loop: Ganzzahl 16 Bit, ffmpeg-Abtastratenwandlung ueber eine 16-Bit-WAV-Datei) BEGRENZT diese Spitzen hart; die Begrenzung erzeugt breitbandiges Knistern (Hochpass 4 kHz).
Behebung an der Quelle: jedes Element wird VOR der Kette auf Spitze 0,5 gebracht (Vorverstaerkung), die Kette gibt dieselbe Spitze zurueck, der Stem-Gewinn (aus der Lautheit) gleicht aus.

Teil 2, weniger Betrieb: kleine Schritte zurueck gegenueber r47-a, nur in der Gegenstimme (feste Figur und Takt-Raster unveraendert):
  a  Gegenstimme erst ab Takt 15 (r47: 13), Takte 15-20 zwei Toene (Stellen 0 und 2), Takte 21-29 drei Toene (ohne die vierte Stelle), Takte 30-31 ein Ton (Stelle 0)
  b  wie a in der Zahl der Toene, aber der Gipfel flacher: Gegenstimme zwei Toene bis Takt 24, drei erst im Gipfel (Takt 25-29), dazu der Synth-Takt 21-24 nicht auf 'dicht', sondern auf 'nach'
     (Synth-Muster und Gegenstimme verdichten sich nicht mehr gleichzeitig)
Aufruf: python bauen_r48.py --tmp <ordner> --aus <ordner> [--var a,b]
"""
import argparse
import array
import json
import math
import pickle
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde47"))
sys.path.insert(0, str(HERE.parent / "runde46"))
sys.path.insert(0, str(HERE.parent / "runde45"))
sys.path.insert(0, str(HERE.parent / "runde44"))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
import bauen_r47 as R  # noqa: E402
from synth import lin, n_of  # noqa: E402

BA = R.BA
B = R.B
R44 = R.R44
ELEMENTE48 = ("herz", "synth", "gegen")
VOR_SPITZE = 0.5


def gegen_schritte_a(k):
    if k < 14 or k >= 31:
        return []
    if k < 20:
        return [0, 2]
    if k < 29:
        return [0, 1, 2]
    return [0]


def gegen_schritte_b(k):
    if k < 14 or k >= 31:
        return []
    if k < 24:
        return [0, 2]
    if k < 29:
        return [0, 1, 2]
    return [0]


def gate_muster_b(k):
    """Wie r47, aber Takte 21-24 (Index 20-23) bleiben auf 'nach' statt 'dicht'."""
    if 20 <= k < 24:
        return R.GATE["nach"]
    return R.gate_muster(k)


def ereignisse_v(v):
    """Ereignisse der Fassung v: Herz wie r47; Synth in b mit flacherem Gipfelanlauf; Gegenstimme je Fassung."""
    schritte = gegen_schritte_a if v == "a" else gegen_schritte_b
    ev = R.ereignisse()
    ev["gegen"] = []
    for k in range(BA.BARS):
        akk = BA.PAD_NOTEN[min(3, k // 8)]
        for ix in schritte(k):
            ev["gegen"].append((k * BA.BAR + R.GEGEN_SCHRITTE[ix] * BA.STEP_B, "note:%d" % (akk[R.GEGEN_FIGUR[ix]] + 12), (1.0, 0.85, 0.95, 0.8)[ix]))
    if v == "b":
        ev["synth"] = []
        for k in range(BA.BARS):
            for st, c in enumerate(gate_muster_b(k)[:12]):
                if c != ".":
                    ev["synth"].append((k * BA.BAR + st * BA.STEP_B, "gate:" + c, BA.GATE_WERT[c]))
    ev.pop("puls", None)
    return ev


def hall_job(a):
    """Trocken + Hall eines Elements. Rueckgabe (schluessel, name, dry, wet)."""
    key, name, ev, n = a
    _n, d, w = R.job((name, ev, n))
    return key, d, w


def stem_job(a):
    """Element einbetten, VOR der Kette auf Spitze 0,5 (vor: Vorverstaerkung, Ergebnis ist bereits mit vor skaliert), PS1-Kette. Rueckgabe (key, stem, pk_roh)."""
    key, d, w, n, vor_in = a
    mix = BA.einbetten([list(d[0]), list(d[1])], [list(w[0]), list(w[1])], R.EIN["dry_g"], R.EIN["wet_g"], R.EIN["lp_misch"], n)
    pk = max(max(abs(x) for x in c) for c in mix)
    vor = vor_in if vor_in else VOR_SPITZE / pk
    st = BA.kette([[x * vor for x in c] for c in mix])
    return key, [R.f32(c) for c in st], pk, vor


def vorbereiten(tmp, tr):
    """Hall der Gegenstimmen von a und b (Zwischenspeicher), danach die vier Stems (herz, synth, gegen-voll fuer den Gewinn, gegen a, gegen b, synth b)."""
    n = n_of(R.LAENGE)
    pk = Path(tmp) / "gegen48.pkl"
    evs = {v: ereignisse_v(v) for v in ("a", "b")}
    if pk.exists():
        hall = pickle.loads(pk.read_bytes())
    else:
        jobs = [("gegen_a", "gegen", evs["a"]["gegen"], n), ("gegen_b", "gegen", evs["b"]["gegen"], n), ("synth_b", "synth", evs["b"]["synth"], n)]
        hall = {}
        with ProcessPoolExecutor(max_workers=3) as ex:
            for key, d, w in ex.map(hall_job, jobs):
                hall[key] = (d, w)
        pk.write_bytes(pickle.dumps(hall))
    return evs, hall


def stems_rechnen(tmp, tr, hall):
    n = n_of(R.LAENGE)
    pf = Path(tmp) / "stems48-roh.pkl"
    if pf.exists():
        return pickle.loads(pf.read_bytes())
    el = tr["el"]
    # Vorverstaerkung der Gegenstimme: eine fuer alle drei Faelle (voll aus r47, a, b), damit jeder Ton gleich laut bleibt
    mix_g = BA.einbetten([list(c) for c in el["gegen"]["dry"]], [list(c) for c in el["gegen"]["wet"]], R.EIN["dry_g"], R.EIN["wet_g"], R.EIN["lp_misch"], n)
    pk_g = max(max(abs(x) for x in c) for c in mix_g)
    vor_g = VOR_SPITZE / pk_g
    del mix_g
    jobs = [("herz", el["herz"]["dry"], el["herz"]["wet"], n, None), ("synth", el["synth"]["dry"], el["synth"]["wet"], n, None),
            ("synth_b", hall["synth_b"][0], hall["synth_b"][1], n, None), ("gegen_voll", el["gegen"]["dry"], el["gegen"]["wet"], n, vor_g),
            ("gegen_a", hall["gegen_a"][0], hall["gegen_a"][1], n, vor_g), ("gegen_b", hall["gegen_b"][0], hall["gegen_b"][1], n, vor_g)]
    res = {}
    with ProcessPoolExecutor(max_workers=6) as ex:
        for key, st, pk, vor in ex.map(stem_job, jobs):
            res[key] = dict(stem=st, pk_roh=pk, vor=vor)
            print("Stem", key, "Spitze roh %.3f, Vorverstaerkung %.3f" % (pk, vor), flush=True)
    pf.write_bytes(pickle.dumps(res))
    return res


def bauen(v, basis, aus, tmp, evs, roh):
    n = n_of(R.LAENGE)
    ev = evs[v]
    ks = ELEMENTE48
    kv = R.kurve(n)
    quelle = {"herz": "herz", "synth": "synth" if v == "a" else "synth_b", "gegen": "gegen_" + v}
    gain, lufs, sk = {}, {}, {}
    gain_voll = None
    for k in ks:
        key = quelle[k]
        st = roh[key]["stem"]
        if k == "gegen":
            if "gegen_voll_g" not in roh:
                sv = roh["gegen_voll"]["stem"]
                roh["gegen_voll_g"] = R.ZIEL_LUFS["gegen"] - BA.stem_lufs_(sv, tmp, "s48-gegenvoll")
            g = roh["gegen_voll_g"]
            r = BA.stem_lufs_(st, tmp, "s48-%s-gegen" % v)
        else:
            r = BA.stem_lufs_(st, tmp, "s48-%s-%s" % (v, k))
            g = R.ZIEL_LUFS[k] - r
        gain[k], lufs[k] = g, r
        print("Stem", k, "roh %.2f LUFS, Gewinn %.2f dB" % (r, g), flush=True)
    duck = R.duck_kurve([(t, kk, g) for t, kk, g in ev["herz"] if kk == "lub"])
    bl = [a * d for a, d in zip(basis[0], duck)]
    br = [a * d for a, d in zip(basis[1], duck)]
    L, R_ = list(bl), list(br)
    for k in ks:
        st = roh[quelle[k]]["stem"]
        g = lin(gain[k])
        xl, xr = [s * g for s in st[0]], [s * g for s in st[1]]
        sk[k] = (xl, xr)
        L = [a + b * c for a, b, c in zip(L, xl, kv)]
        R_ = [a + b * c for a, b, c in zip(R_, xr, kv)]
    pk0 = max(max(abs(x) for x in L), max(abs(x) for x in R_))
    vor = 0.5 / pk0
    (Ln, Rn), i, pk, g = B.normieren([[x * vor for x in L], [x * vor for x in R_]], -23.0, tmp, "kampf48-" + v, spitze_max=-1.0)
    g_ges = g + 20 * math.log10(vor)
    name = Path(aus) / ("kampf-r48-%s.ogg" % v)
    B.ogg_schreiben([Ln, Rn], name, tmp, sha=False)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", R.p_(name), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", R.p_(name.with_suffix(".png"))], check=True)
    bas = R44.stem_lufs([list(bl), list(br)], tmp, "b48-" + v)
    info = dict(variante=v, laenge_s=R.LAENGE, roh_lufs=round(i, 3), spitze_roh_dbfs=round(pk, 2), verstaerkung_db=round(g_ges, 4),
                stem_lufs_ungeregelt={k: round(x, 3) for k, x in lufs.items()}, stem_gewinn_db={k: round(x, 3) for k, x in gain.items()},
                stem_lufs_roh={**{k: round(lufs[k] + gain[k], 3) for k in ks}, "basis": round(bas, 3)},
                stem_lufs_ausgabe={**{k: round(lufs[k] + gain[k] + g_ges, 3) for k in ks}, "basis": round(bas + g_ges, 3)},
                ereignisse={k: len(x) for k, x in ev.items() if k in ks}, kurve_db=R.KURVE_DB, duck_anstieg_s=R.DUCK_ANSTIEG, vorverstaerkung=roh)
    info["vorverstaerkung"] = {k: dict(pk_roh=round(x["pk_roh"], 4), vor=round(x["vor"], 4)) for k, x in roh.items() if isinstance(x, dict)}
    json.dump(info, open(Path(tmp) / ("info48-%s.json" % v), "w"), indent=1)
    json.dump({s: [(round(t, 4), k, round(x, 3)) for t, k, x in ev[s]] for s in ks}, open(Path(tmp) / ("ereignisse48-%s.json" % v), "w"))
    sd = dict(basis_duck=(R.f32(bl), R.f32(br)), duck=R.f32(duck), g_db=g_ges, kurve=R.f32(kv), stems={k: (R.f32(x[0]), R.f32(x[1])) for k, x in sk.items()},
              stueck=(R.f32(Ln), R.f32(Rn)), mix_roh=(R.f32(L), R.f32(R_)))
    Path(tmp, "stems48-%s.pkl" % v).write_bytes(pickle.dumps(sd))
    print(v, json.dumps({k: x for k, x in info.items() if k != "vorverstaerkung"}), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--r47tmp", default=None, help="Ordner mit trocken47.pkl (sonst --tmp)")
    ap.add_argument("--basis", default=str(R.BASIS_PFAD))
    ap.add_argument("--var", default="a,b")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    basis = R44.basis_dekodieren(a.basis)
    assert len(basis[0]) == n_of(R.LAENGE)
    tr = pickle.loads((Path(a.r47tmp or a.tmp) / "trocken47.pkl").read_bytes())
    evs, hall = vorbereiten(a.tmp, tr)
    roh = stems_rechnen(a.tmp, tr, hall)
    for v in a.var.split(","):
        bauen(v, basis, a.aus, a.tmp, evs, roh)
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
