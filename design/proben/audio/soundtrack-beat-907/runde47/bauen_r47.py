"""Runde 47 (Issue #907): Kampfstueck auf der Basis assets/audio/musik-katakomben.ogg (e-Moll, 60 BPM, 64 s, Klang unveraendert), Fassung a und b.

Urteil r46: Fassung b, 'zu dumpf', 'zu wenig los', danach 'Knacken und Knistern'. Gemessene Ursache des Knackens (klick_r47.py): der Duck der Basis (2,5 dB bei jedem lub) setzte
als STUFE ein, ohne Anstieg. Jetzt: Anstieg ueber 14 ms (Kosinus), danach derselbe Abfall wie vorher. Gates und Huellkurven der Elemente sind weich (Kosinus-Anstiege / zweifach geglaettet).

Elemente (alle im Raum der Basis, danach dieselbe PS1-Kette; beide Fassungen im Raum 'b naeher' von r46: trocken 1,0, Hall 0,70):
  herz    heller als r46 (Tiefpass 2,2 kHz statt 420 Hz, mehr Obertoene, weicher Klopfer), Muster wie r46 (lub-dub), im Gipfel dichter
  synth   zerhackter Saegezahn-Akkord, Filter 494 bis 1900 Hz (r46: 122 bis 281), Q 2,2: Biss
  gegen   NEU (a und b): Gegenstimme des Synths, feste Figur aus vier Akkordtoenen je Takt auf den Triolen-Stellen 1, 4, 7, 10 (dort pausiert die Hauptstimme)
  puls    NEU (nur b): leiser Sinus-Puls auf den Sechzehntel-Zwischenstellen zwischen den Herzschlaegen; treibt den Herzschlag an
a ist Teilmenge von b: dieselben Ereignisse und DIESELBEN Stems fuer herz, synth und gegen; b hat zusaetzlich den Stem puls.
Verlauf (Takt ab 1): 1-4 Einstieg, 5-8 Aufbau, 9-16 Muster, 17-24 Steigerung, 25-29 Gipfel, 30-32 Entspannung; dazu eine glatte Pegelkurve (0 bis +3 dB) ueber die Elemente.
Aufruf: python bauen_r47.py --tmp <ordner> --aus <ordner> [--var a,b] [--nur-klaenge]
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
sys.path.insert(0, str(HERE.parent / "runde44"))
sys.path.insert(0, str(HERE.parent / "runde45"))
sys.path.insert(0, str(HERE.parent / "runde46"))
sys.path.insert(0, str(HERE))
import bauen_r46 as BA  # noqa: E402  (Geruest: Hall, Einbettung, Kette, Hilfen)
import bauen_r44 as R44  # noqa: E402
import klang_r47 as K  # noqa: E402
import klang_r45 as K45  # noqa: E402
from synth import SR, lin, n_of  # noqa: E402

B = R44.B
BAR = BA.BAR
BARS = BA.BARS
LAENGE = BA.LAENGE
LEAD = BA.LEAD
PAD = BA.PAD
STEP_B = BA.STEP_B
BASIS_PFAD = R44.BASIS_PFAD
PAD_NOTEN = BA.PAD_NOTEN
HERZ_MIDI = BA.HERZ_MIDI
SYNTH_Q = 2.2
BA.SYNTH_Q = SYNTH_Q
DUCK_ANSTIEG = 0.014
FILTER_PUNKTE = [(0.0, 494.0), (8.0, 494.0), (16.0, 722.0), (32.0, 1064.0), (48.0, 1558.0), (60.0, 1900.0), (64.0, 494.0)]
GEGEN_PUNKTE = [(0.0, 650.0), (16.0, 650.0), (32.0, 950.0), (48.0, 1400.0), (60.0, 1400.0), (64.0, 650.0)]
GEGEN_FIGUR = [2, 3, 1, 3]                      # Indizes in den Akkord (E4, G4, B3, G4 im ersten Block), eine Oktave ueber dem Synth
GEGEN_SCHRITTE = [1, 4, 7, 10]                  # Triolen-Stellen, an denen die Hauptstimme Pause hat
GEGEN_LAENGE = 0.34
PULS_OKT = 24
KURVE_DB = [(0.0, 0.0), (14.0, 0.0), (24.0, 1.2), (32.0, 1.6), (44.0, 3.0), (52.0, 3.0), (58.0, 1.0), (64.0, 0.0)]
ZIEL_LUFS = dict(herz=-27.0, synth=-28.5, gegen=-31.5, puls=-35.0)
EIN = dict(dry_g=1.0, wet_g=0.70, lp_misch=None)
GATE = BA.GATE
GATE_WERT = BA.GATE_WERT
ELEMENTE = {"a": ("herz", "synth", "gegen"), "b": ("herz", "synth", "gegen", "puls")}


def p_(x):
    return str(x).replace("\\", "/")


def f32(c):
    return array.array("f", c)


def abschnitt(k):
    """0 Einstieg (Takt 1-4), 1 Aufbau (5-8), 2 Muster (9-16), 3 Steigerung (17-24), 4 Gipfel (25-29), 5 Entspannung (30-32); k ab 0."""
    return 0 if k < 4 else 1 if k < 8 else 2 if k < 16 else 3 if k < 24 else 4 if k < 29 else 5


# --- Ereignisse ---------------------------------------------------------------------------------------------------------------------------------------
def herz_zeiten(k):
    if k < 8 or k >= 29:
        return [(0.0, 1.0)]
    if k < 20:
        return [(0.0, 1.0), (1.0, 0.85)]
    if k < 24:
        return [(0.0, 1.0), (1.0, 0.85), (1.5, 0.7)]
    return [(0.0, 1.0), (0.5, 0.7), (1.0, 0.85), (1.5, 0.7)]


def gate_muster(k):
    s = abschnitt(k)
    if s == 0:
        return GATE["ruhig"]
    if s in (1, 2) or (s == 3 and k < 20):
        return GATE["nach"]
    if s in (3, 4):
        return GATE["dicht"]
    return GATE["rest"] if k == 31 else GATE["ruhig"]


def gegen_schritte(k):
    """Welche der vier Figur-Stellen im Takt gespielt werden (Indizes 0-3)."""
    if k < 12 or k >= 31:
        return []
    if k < 16:
        return [0, 2]
    if k < 29:
        return [0, 1, 2, 3]
    return [0, 2]


def puls_zeiten(k):
    """Zwischenstellen (Sekunden im Takt) und Staerke; nur Fassung b. Takt 5 bis 29 regelmaessig, 30 bis 32 duenner."""
    if k < 4:
        return []
    if k < 8:
        return [(0.375, 0.7), (1.375, 0.7)]
    if k < 24:
        return [(0.375, 0.8), (0.875, 0.6), (1.375, 0.8), (1.875, 0.6)]
    if k < 29:
        return [(0.125, 0.5), (0.375, 0.9), (0.625, 0.5), (0.875, 0.7), (1.125, 0.5), (1.375, 0.9), (1.625, 0.5), (1.875, 0.7)]
    return [(0.375, 0.6), (1.375, 0.6)] if k < 31 else [(0.375, 0.4)]


def ereignisse():
    ev = {"herz": [], "synth": [], "gegen": [], "puls": []}
    for k in range(BARS):
        blk = min(3, k // 8)
        akk = PAD_NOTEN[blk]
        for dt, g in herz_zeiten(k):
            ev["herz"].append((k * BAR + dt, "lub", g))
            ev["herz"].append((k * BAR + dt + 0.25, "dub", 0.62 * g))
        for st, c in enumerate(gate_muster(k)[:12]):
            if c != ".":
                ev["synth"].append((k * BAR + st * STEP_B, "gate:" + c, GATE_WERT[c]))
        for ix in gegen_schritte(k):
            midi = akk[GEGEN_FIGUR[ix]] + 12
            ev["gegen"].append((k * BAR + GEGEN_SCHRITTE[ix] * STEP_B, "note:%d" % midi, (1.0, 0.85, 0.95, 0.8)[ix]))
        for dt, g in puls_zeiten(k):
            ev["puls"].append((k * BAR + dt, "puls:%d" % (HERZ_MIDI[blk] + PULS_OKT), g))
    return ev


def filter_hz(t):
    t = min(max(t, 0.0), 64.0)
    for (t0, f0), (t1, f1) in zip(FILTER_PUNKTE, FILTER_PUNKTE[1:]):
        if t0 <= t <= t1:
            u = (t - t0) / (t1 - t0)
            return f0 * (f1 / f0) ** u if t1 == 64.0 else f0 + (f1 - f0) * u
    return FILTER_PUNKTE[-1][1]


def gegen_hz(t):
    t = min(max(t, 0.0), 64.0)
    for (t0, f0), (t1, f1) in zip(GEGEN_PUNKTE, GEGEN_PUNKTE[1:]):
        if t0 <= t <= t1:
            return f0 + (f1 - f0) * (t - t0) / (t1 - t0)
    return GEGEN_PUNKTE[-1][1]


def kurve_db(t):
    t = t % 64.0
    for (t0, a), (t1, b) in zip(KURVE_DB, KURVE_DB[1:]):
        if t0 <= t <= t1:
            u = 0.5 - 0.5 * math.cos(math.pi * (t - t0) / (t1 - t0))
            return a + (b - a) * u
    return 0.0


def kurve(n):
    """Glatte Pegelkurve (linear) je Sample ueber die Schleifenlaenge; bei 0 s und 64 s gleich (0 dB)."""
    return [lin(kurve_db(i / SR)) for i in range(n)]


# --- Duck mit Anstieg ----------------------------------------------------------------------------------------------------------------------------------
def duck_kurve(ev_lub):
    """Wie R44.duck_kurve (Tiefe B.DUCK_DB, Abfall B.DUCK_TAU, kreisfoermig), aber mit Anstieg (Kosinus, DUCK_ANSTIEG): kein Sprung der Verstaerkung."""
    n = n_of(LAENGE)
    duck = [1.0] * n
    att = max(1, int(DUCK_ANSTIEG * SR))
    for t, _k, g in ev_lub:
        i0 = int(t * SR)
        tief = 1.0 - lin(-B.DUCK_DB * g)
        for j in range(int(1.0 * SR)):
            a = 0.5 - 0.5 * math.cos(math.pi * min(1.0, j / att))
            w = 1.0 - tief * a * math.exp(-(j / SR) / B.DUCK_TAU)
            i = (i0 + j) % n
            if w < duck[i]:
                duck[i] = w
    return duck


# --- Rendern ------------------------------------------------------------------------------------------------------------------------------------------
def herz_trocken(ev, n):
    cache = {}
    h = BA.leer(n)
    for i, (t, art, g) in enumerate(ev):
        blk = min(3, int(t // 16.0))
        key = (art, blk, i % 5)
        if key not in cache:
            cache[key] = K.herzschlag(art, HERZ_MIDI[blk], 1000 * blk + 10 * (i % 5) + (1 if art == "dub" else 0))
        BA.legen(h, cache[key], t, g)
    return h, list(h)


def synth_trocken(ev, n):
    bl = [(i * 16.0, (i + 1) * 16.0, PAD_NOTEN[i]) for i in range(4)]
    return glatt_gate(ev, n, bl)


def glatt_gate(ev, n, bloecke):
    """Wie BA.synth_trocken, aber Gate zweifach geglaettet (stetige Ableitung): zwei hintereinander geschaltete Einpol-Folger je Richtung."""
    ch = []
    for versatz in (0.0, 0.5):
        osc = [0.0] * (n_of(LEAD) + n + n_of(PAD))
        for t0, t1, noten in bloecke:
            a0 = n_of(t0 - 0.04) + n_of(LEAD)
            nn = n_of(t1 - t0 + 0.08)
            tmp = K45.gatepad_roh(noten, nn, versatz)
            fw = n_of(0.08)
            for i in range(fw):
                w = math.sin(0.5 * math.pi * i / fw) ** 2
                tmp[i] *= w
                tmp[nn - 1 - i] *= w
            for i in range(nn):
                if 0 <= a0 + i < len(osc):
                    osc[a0 + i] += tmp[i]
        fcs = [filter_hz(i * 32 / SR - LEAD) for i in range((len(osc) + 31) // 32)]
        ch.append(K45.svf_blk(osc, fcs, q=SYNTH_Q))
    gate = [0.0] * len(ch[0])
    for t, _k, g in ev:
        i0 = int(round((t + LEAD) * SR))
        i1 = min(len(gate), i0 + n_of(STEP_B * 0.96))
        for i in range(i0, i1):
            if g > gate[i]:
                gate[i] = g
    ka, kr_ = 1.0 - math.exp(-1.0 / (SR * 0.004)), 1.0 - math.exp(-1.0 / (SR * 0.030))
    for _ in range(2):
        gs = 0.0
        for i in range(len(gate)):
            tgt = gate[i]
            gs += (ka if tgt > gs else kr_) * (tgt - gs)
            gate[i] = gs
    return [a * b for a, b in zip(ch[0], gate)], [a * b for a, b in zip(ch[1], gate)]


def gegen_trocken(ev, n):
    out = []
    for versatz in (0.0, 0.5):
        x = BA.leer(n)
        for t, art, g in ev:
            midi = int(art.split(":")[1])
            ton = K.gegen_ton(midi, GEGEN_LAENGE, versatz)
            fc = gegen_hz(t)
            ton = K45.svf_blk(ton, [fc] * ((len(ton) + 31) // 32), q=2.0)
            BA.legen(x, ton, t, g)
        out.append(x)
    return out[0], out[1]


def puls_trocken(ev, n):
    x = BA.leer(n)
    cache = {}
    for i, (t, art, g) in enumerate(ev):
        midi = int(art.split(":")[1])
        key = (midi, i % 3)
        if key not in cache:
            cache[key] = K.puls(midi, seed=500 + i % 3)
        BA.legen(x, cache[key], t, g)
    return x, list(x)


def trocken(name, ev, n):
    return {"herz": herz_trocken, "synth": synth_trocken, "gegen": gegen_trocken, "puls": puls_trocken}[name](ev, n)


def _hall1(d, sd):
    import musik_klang as MK
    from synth import reverb
    rev = dict(MK.REVERB)
    rev.pop("seed")
    w = reverb([v * MK.SEND for v in d], tail=0.5, seed=sd, **rev)
    return f32(w[:len(d)])


def job(args):
    """Ein Auftrag: Element rendern (trocken, beide Kanaele) und den Hall beider Kanaele rechnen. Rueckgabe (name, dry, wet)."""
    name, ev, n = args
    dl, dr = trocken(name, ev, n)
    wl, wr = _hall1(dl, 6), _hall1(dr, 7)
    print("Element", name, "fertig", flush=True)
    return name, (f32(dl), f32(dr)), (wl, wr)


def trocken_und_hall(tmp):
    pk = Path(tmp) / "trocken47.pkl"
    if pk.exists():
        return pickle.loads(pk.read_bytes())
    n = n_of(LAENGE)
    ev = ereignisse()
    el = {}
    with ProcessPoolExecutor(max_workers=4) as ex:
        for name, d, w in ex.map(job, [(k, ev[k], n) for k in ("synth", "herz", "gegen", "puls")]):
            el[name] = dict(dry=d, wet=w)
    res = dict(ev=ev, el=el)
    pk.write_bytes(pickle.dumps(res))
    return res


# --- Mischen ---------------------------------------------------------------------------------------------------------------------------------------
def element_stem(el, tmp, name_lufs, n):
    d, w = el["dry"], el["wet"]
    mix = BA.einbetten([list(d[0]), list(d[1])], [list(w[0]), list(w[1])], EIN["dry_g"], EIN["wet_g"], EIN["lp_misch"], n)
    return BA.kette(mix)


def bauen(v, basis, aus, tmp, tr, stems_cache):
    n = n_of(LAENGE)
    ev, el = tr["ev"], tr["el"]
    ks = ELEMENTE[v]
    kv = kurve(n)
    stems, roh, gain, sk = {}, {}, {}, {}
    for k in ks:
        if k not in stems_cache:
            st = element_stem(el[k], tmp, k, n)
            r = BA.stem_lufs_(st, tmp, "s47-%s" % k)
            g = ZIEL_LUFS[k] - r
            stems_cache[k] = (st, r, g)
            print("Stem", k, "roh %.2f LUFS, Gewinn %.2f dB" % (r, g), flush=True)
        st, r, g = stems_cache[k]
        roh[k], gain[k], stems[k] = r, g, st
    duck = duck_kurve([(t, kk, g) for t, kk, g in ev["herz"] if kk == "lub"])
    bl = [a * d for a, d in zip(basis[0], duck)]
    br = [a * d for a, d in zip(basis[1], duck)]
    L, R = list(bl), list(br)
    for k, x in stems.items():
        g = lin(gain[k])
        xl, xr = [s * g for s in x[0]], [s * g for s in x[1]]
        sk[k] = (xl, xr)
        L = [a + b * c for a, b, c in zip(L, xl, kv)]
        R = [a + b * c for a, b, c in zip(R, xr, kv)]
    pk0 = max(max(abs(x) for x in L), max(abs(x) for x in R))
    vor = 0.5 / pk0
    (Ln, Rn), i, pk, g = B.normieren([[x * vor for x in L], [x * vor for x in R]], -23.0, tmp, "kampf47-" + v, spitze_max=-1.0)
    g_ges = g + 20 * math.log10(vor)
    name = Path(aus) / ("kampf-r47-%s.ogg" % v)
    B.ogg_schreiben([Ln, Rn], name, tmp, sha=False)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(name), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p_(name.with_suffix(".png"))], check=True)
    bas = R44.stem_lufs([list(bl), list(br)], tmp, "b47-" + v)
    info = dict(variante=v, laenge_s=LAENGE, roh_lufs=round(i, 3), spitze_roh_dbfs=round(pk, 2), verstaerkung_db=round(g_ges, 4),
                stem_lufs_ungeregelt={k: round(x, 3) for k, x in roh.items()}, stem_gewinn_db={k: round(x, 3) for k, x in gain.items()},
                stem_lufs_roh={**{k: round(ZIEL_LUFS[k], 3) for k in stems}, "basis": round(bas, 3)},
                stem_lufs_ausgabe={**{k: round(ZIEL_LUFS[k] + g_ges, 3) for k in stems}, "basis": round(bas + g_ges, 3)},
                einbettung=EIN, ereignisse={k: len(x) for k, x in ev.items() if k in ks}, kurve_db=KURVE_DB, duck_anstieg_s=DUCK_ANSTIEG)
    json.dump(info, open(Path(tmp) / ("info47-%s.json" % v), "w"), indent=1)
    json.dump({s: [(round(t, 4), k, round(x, 3)) for t, k, x in ev[s]] for s in ks}, open(Path(tmp) / ("ereignisse47-%s.json" % v), "w"))
    sd = dict(basis_duck=(f32(bl), f32(br)), duck=f32(duck), g_db=g_ges, kurve=f32(kv), stems={k: (f32(x[0]), f32(x[1])) for k, x in sk.items()},
              stueck=(f32(Ln), f32(Rn)), mix_roh=(f32(L), f32(R)))
    Path(tmp, "stems47-%s.pkl" % v).write_bytes(pickle.dumps(sd))
    print(v, json.dumps(info), flush=True)


# --- Einzelproben (Fassung 'naeher' mit Raum wie im Stueck) -----------------------------------------------------------------------------------------
def einzelproben(aus, tmp):
    cfg = EIN
    n_loop = n_of(8.0)
    ev = ereignisse()
    # Herz: Takte 13-16 (zwei Paare je Takt), 8 s
    t0 = 12 * BAR
    h = [0.0] * (n_of(LEAD) + n_loop + n_of(PAD))
    for i, (t, art, g) in enumerate(e for e in ev["herz"] if t0 <= e[0] < t0 + 8.0):
        BA.legen(h, K.herzschlag(art, 40, 7000 + i % 5 * 10 + (1 if art == "dub" else 0)), t - t0, g)
    BA.ogg_stereo(BA.einzel_raum(h, list(h), n_loop, cfg), Path(aus) / "klang-herzschlag-r47.ogg", tmp)
    # Synth: vier Takte nach-Muster, zwei dicht, Filter 494 -> 1558
    saved = BA.synth_trocken
    evs = []
    for k, pat in enumerate((GATE["nach"], GATE["nach"], GATE["dicht"], GATE["dicht"])):
        for st, c in enumerate(pat[:12]):
            if c != ".":
                evs.append((k * BAR + st * STEP_B, "gate:" + c, GATE_WERT[c]))
    global filter_hz
    alt = filter_hz
    filter_hz = lambda t: 494.0 + (1558.0 - 494.0) * min(1.0, max(0.0, t) / 8.0)
    try:
        sl, sr_ = glatt_gate(evs, n_loop, [(0.0, 8.0, PAD_NOTEN[0])])
    finally:
        filter_hz = alt
    BA.ogg_stereo(BA.einzel_raum(sl, sr_, n_loop, cfg), Path(aus) / "klang-synth-r47.ogg", tmp)
    # Gegenstimme: vier Takte, zwei Takte mit allen vier Toenen
    eg = []
    for k in range(4):
        for ix in ([0, 2] if k < 2 else [0, 1, 2, 3]):
            eg.append((k * BAR + GEGEN_SCHRITTE[ix] * STEP_B, "note:%d" % (PAD_NOTEN[0][GEGEN_FIGUR[ix]] + 12), (1.0, 0.85, 0.95, 0.8)[ix]))
    gl, gr = gegen_trocken(eg, n_loop)
    BA.ogg_stereo(BA.einzel_raum(gl, gr, n_loop, cfg), Path(aus) / "klang-gegenstimme-r47.ogg", tmp)
    # Puls: vier Takte; zusammen mit einem leisen Herzschlag nur als Taktgeber (ohne ihn waere der Puls ohne Bezug), Herz bei 0,35
    ep = []
    for k in range(4):
        for dt, g in puls_zeiten(10 + (0 if k < 2 else 14)):
            ep.append((k * BAR + dt, "puls:%d" % (HERZ_MIDI[0] + PULS_OKT), g))
    pl, pr_ = puls_trocken(ep, n_loop)
    BA.ogg_stereo(BA.einzel_raum(pl, pr_, n_loop, cfg), Path(aus) / "klang-puls-r47.ogg", tmp)
    print("Einzelproben fertig", flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", default=str(BASIS_PFAD))
    ap.add_argument("--var", default="a,b")
    ap.add_argument("--nur-klaenge", action="store_true")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    Path(a.tmp).mkdir(parents=True, exist_ok=True)
    if a.nur_klaenge:
        einzelproben(a.aus, a.tmp)
        return
    basis = R44.basis_dekodieren(a.basis)
    assert len(basis[0]) == n_of(LAENGE), len(basis[0])
    tr = trocken_und_hall(a.tmp)
    cache = {}
    for v in a.var.split(","):
        bauen(v, basis, a.aus, a.tmp, tr, cache)
    einzelproben(a.aus, a.tmp)
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
