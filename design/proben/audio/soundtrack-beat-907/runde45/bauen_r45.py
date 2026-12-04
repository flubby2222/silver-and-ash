"""Runde 45 (Issue #907): Kampfstueck fuer normale Kaempfe, NEU komponiert, auf der Basis assets/audio/musik-katakomben.ogg (e-Moll, 60 BPM, 64 s, Klang unveraendert).
Gerueest wie Runde 44 (Basis laden, 120 BPM = 32 Takte zu 2,0 s = eine Basis-Schleife, Kick-Duck 2,5 dB, Normierung auf -23,0 LUFS, Schleifenfalte), aber KEIN Klang und
KEIN Muster aus boss-r43 / kampf-r44. Klaenge: klang_r45.py.

  a "Herzjagd" (16er-Raster, 0,125 s): Der Herzschlag der Basis (lub-dub bei 22, 46, 58 s) rennt jetzt mit 120 BPM. Schlagwerk = Herzschlag-Doppelschlag (lub auf 1, dub 0,25 s spaeter,
     ab Takt 9 zweites Paar auf 3), Dampfstoss auf den Zwischenschlaegen, Akkord-Stoesse aus Pulswellen im 3+3+2-Muster (Schritte 0,3,6 | 8,11,14); Oberstimme faellt Quinte-Terz-Wurzel
     und kehrt zurueck. Verlauf: Takt 1-4 nur Herzschlag (Einstieg), 5-8 Dampf, 6-8 erster Stoss, 9-16 Stoesse ab Schritt 3, 17-24 volles Muster, 25-30 Gipfel, 31-32 nur Herzschlag (schleift in den Einstieg).
  b "Sog" (12er-Raster, Triolen, 0,1667 s): Schlagwerk = rueckwaerts anschwellender Sub-Puls (Schlag am Ende des Anschwellens, Schritte 0 | 6 | 9), Holzklick-aehnliche Rauschklicks auf den Triolen,
     tragend ein getorter Saegezahn-Akkord (Dreier-Gate "9.59.59.59.5") mit Filterfahrt von 500 auf 3600 Hz; ab Takt 17 ein Gegenmuster eine Oktave hoeher. Takt 31-32: Gate faellt, Filter schliesst.
Schleife: Stems mit 1 s Vorlauf und 6 s Nachlauf gerendert, Ueberhaenge auf Anfang/Ende gefaltet; Duck der Basis kreisfoermig.
Aufruf: python bauen_r45.py --tmp <ordner> --aus <ordner> [--var a,b] [--nur-klaenge]
Schreibt <aus>/kampf-r45-<v>.ogg (+png), klang-<name>.ogg (+png); im Temp-Ordner stems45-<v>.pkl, info45-<v>.json, ereignisse45-<v>.json.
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
sys.path.insert(0, str(HERE.parent / "runde44"))
sys.path.insert(0, str(HERE))
import bauen_r44 as R44  # noqa: E402  (Geruest: Basis laden, Duck, Normierung; KEINE Klaenge von dort)
import klang_r45 as K  # noqa: E402
from synth import SR, lin, n_of, reverb, write_wav  # noqa: E402

B = R44.B
BAR = 2.0
BARS = 32
LAENGE = BARS * BAR
LEAD = 1.0
PAD = 6.0
BASIS_PFAD = R44.BASIS_PFAD

# Akkordbloecke je 8 Takte (Tonklassen Wurzel, Terz, Quinte) passend zur Basis: Em, C/E, Am/E, Hm/F#
BLK_PCS = [(4, 7, 11), (0, 4, 7), (9, 0, 4), (11, 2, 6)]
# MIDI-Toene des Pads (b): Em, C/E, Am/E, Hm/F#
PAD_NOTEN = [[52, 59, 64, 67], [52, 60, 64, 67], [52, 57, 60, 64], [54, 59, 62, 66]]

# Ziel-Lautheit der Stems (LUFS roh, vor der Gesamtnormierung; die Basis mit Duck liegt bei etwa -23)
ZIEL_LUFS = {"a": dict(herz=-24.2, dampf=-34.0, stoss=-30.5), "b": dict(saug=-24.8, klick=-35.0, pad=-29.5, pad_hoch=-35.5)}
PAN = {"a": dict(herz=0.0, dampf=0.0, stoss=0.0), "b": dict(saug=0.0, klick=0.0, pad=0.0)}

STEP_A = BAR / 16.0
STEP_B = BAR / 12.0


def p_(x):
    return str(x).replace("\\", "/")


def f32(c):
    return array.array("f", c)


def abschnitt(k):
    """0 Einstieg (Takt 1-4), 1 Aufbau (5-8), 2 (9-16), 3 (17-24), 4 Gipfel (25-30), 5 Entspannung (31-32); k = Taktnummer ab 0."""
    return 0 if k < 4 else 1 if k < 8 else 2 if k < 16 else 3 if k < 24 else 4 if k < 30 else 5


# --- Ereignisse a ----------------------------------------------------------------------------------------------------------------------------------
HERZ_A = {  # Schritt (16er) -> (Art, Staerke) je Abschnitt
    0: [(0, "lub", 1.0), (2, "dub", 0.62)],
    1: [(0, "lub", 1.0), (2, "dub", 0.62)],
    2: [(0, "lub", 1.0), (2, "dub", 0.62), (8, "lub", 0.78), (11, "dub", 0.5)],
    3: [(0, "lub", 1.0), (2, "dub", 0.62), (8, "lub", 0.8), (11, "dub", 0.52)],
    4: [(0, "lub", 1.0), (2, "dub", 0.64), (5, "dub", 0.42), (8, "lub", 0.85), (11, "dub", 0.55)],
    5: [(0, "lub", 0.95), (2, "dub", 0.6)],
}
DAMPF_A = {0: [], 1: [(6, 0.55), (14, 0.5)], 2: [(6, 0.6), (14, 0.55)], 3: [(6, 0.65), (10, 0.35), (14, 0.6)], 4: [(2, 0.5), (6, 0.7), (10, 0.5), (14, 0.7)], 5: []}
STOSS_A = {0: [], 1: [], 2: [3, 6, 11, 14], 3: [0, 3, 6, 8, 11, 14], 4: [0, 3, 6, 8, 11, 14], 5: []}
STOSS_G = {0: 1.0, 3: 0.7, 6: 0.85, 8: 0.9, 11: 0.65, 14: 0.8}
TOP_GERADE = [2, 1, 0, 2, 1, 0]      # Oberstimme als Index in (Wurzel, Terz, Quinte): Quinte-Terz-Wurzel
TOP_UNGERADE = [0, 1, 2, 1, 0, 2]    # und zurueck


def ev_a():
    ev = {"herz": [], "dampf": [], "stoss": []}
    for k in range(BARS):
        s = abschnitt(k)
        for st, art, g in HERZ_A[s]:
            ev["herz"].append((k * BAR + st * STEP_A, "herz:" + art, g))
        # Takt 31: nur noch ein Schlag (Entspannung)
        for st, g in DAMPF_A[s]:
            ev["dampf"].append((k * BAR + st * STEP_A, "dampf", g))
        steps = STOSS_A[s]
        if k in (6, 7):
            steps = [6]            # erster Stoss: ein einziger je Takt (Ankuendigung)
        if k == 30:
            steps = [0]
        blk = k // 8
        tops = TOP_GERADE if k % 2 == 0 else TOP_UNGERADE
        for j, st in enumerate(steps):
            top = tops[j % len(tops)]
            g = STOSS_G.get(st, 0.8) * (0.8 if k in (6, 7) else 1.0)
            ev["stoss"].append((k * BAR + st * STEP_A, "stoss:%d:%d" % (blk, top), g))
    return ev


def stoss_noten_von(key):
    _n, blk, top = key.split(":")
    pcs = BLK_PCS[int(blk)]
    return K.stoss_noten(list(pcs), pcs[int(top)])


# --- Ereignisse b ----------------------------------------------------------------------------------------------------------------------------------
SAUG_B = {0: [(0, 1.0)], 1: [(0, 1.0), (6, 0.8)], 2: [(0, 1.0), (6, 0.8), (9, 0.7)], 3: [(0, 1.0), (6, 0.8), (9, 0.7)], 4: [(0, 1.0), (3, 0.6), (6, 0.85), (9, 0.75)], 5: [(0, 0.95)]}
KLICK_B = {0: [], 1: [(5, "tief", 0.5), (8, "hoch", 0.55), (11, "tief", 0.5)], 2: [(2, "hoch", 0.55), (5, "tief", 0.5), (8, "hoch", 0.6), (11, "tief", 0.5)],
           3: [(1, "tief", 0.35), (2, "hoch", 0.55), (4, "tief", 0.35), (5, "tief", 0.5), (7, "tief", 0.35), (8, "hoch", 0.6), (10, "tief", 0.35), (11, "tief", 0.5)],
           4: [(1, "tief", 0.4), (2, "hoch", 0.6), (4, "tief", 0.4), (5, "hoch", 0.55), (7, "tief", 0.4), (8, "hoch", 0.65), (10, "tief", 0.4), (11, "hoch", 0.6)], 5: []}
GATE_B = {  # Muster je Takt (12 Schritte), '9' voll, '5' halb, '3' schwach
    "ruhig": "9..9..9..9..",
    "swing1": "9.59.59.59.5.",
    "swing2": "9.59.59.5.9.",
    "dicht": "9.99.99.99.9",
    "halten": "99999999999.",
    "aus": "5.....3.....",
}
GATE_HOCH = "..9..9..9..9"
GATE_WERT = {"9": 1.0, "5": 0.45, "3": 0.22, ".": 0.0}


def gate_muster(k):
    s = abschnitt(k)
    if s == 0:
        return None
    if s == 1:
        return GATE_B["ruhig"]
    if s == 2 or s == 3:
        return GATE_B["swing1"] if k % 2 == 0 else GATE_B["swing2"]
    if s == 4:
        return GATE_B["dicht"]
    return GATE_B["halten"] if k == 30 else GATE_B["aus"]


def filter_hz(t):
    """Filterfahrt je Zeit: 500 -> 900 (Takt 5-8), -> 1800 (9-16), -> 2800 (17-24), -> 3600 (25-30), danach schliesst es auf 450."""
    pts = [(0.0, 500.0), (8.0, 500.0), (16.0, 900.0), (32.0, 1800.0), (48.0, 2800.0), (60.0, 3600.0), (64.0, 450.0)]
    for (t0, f0), (t1, f1) in zip(pts, pts[1:]):
        if t0 <= t < t1 or t1 == 64.0 and t == 64.0:
            u = (t - t0) / (t1 - t0)
            if t1 == 64.0:
                return f0 * (f1 / f0) ** u
            return f0 + (f1 - f0) * u
    return 450.0


def ev_b():
    ev = {"saug": [], "klick": [], "pad": [], "pad_hoch": []}
    for k in range(BARS):
        s = abschnitt(k)
        steps = SAUG_B[s]
        if k in (2, 3):
            steps = [(0, 1.0), (6, 0.8)]
        if s == 3 and k % 2 == 1:
            steps = steps + [(3, 0.6)]
        if k == 31:
            steps = [(0, 0.9)]
        for st, g in steps:
            ev["saug"].append((k * BAR + st * STEP_B, "saug", g))
        kl = KLICK_B[s]
        if k in (2, 3):
            kl = [(8, "hoch", 0.5)]
        for st, art, g in kl:
            ev["klick"].append((k * BAR + st * STEP_B, "klick:" + art, g))
        m = gate_muster(k)
        if m:
            for st, c in enumerate(m):
                if c != ".":
                    ev["pad"].append((k * BAR + st * STEP_B, "gate:%s" % c, GATE_WERT[c]))
        if s in (3, 4):
            for st, c in enumerate(GATE_HOCH):
                if c != ".":
                    ev["pad_hoch"].append((k * BAR + st * STEP_B, "gate:%s" % c, GATE_WERT[c]))
    return ev


# --- Rendern ----------------------------------------------------------------------------------------------------------------------------------------
def pan_gains(p):
    w = (p + 1.0) * math.pi / 4.0
    return math.cos(w), math.sin(w)


def legen(dst, src, t, g):
    i0 = int(round((t + LEAD) * SR))
    n = min(len(src), len(dst) - i0)
    for i in range(n):
        dst[i0 + i] += g * src[i]


def falten2(x, n):
    """Padded-Array (LEAD vorne, Rest hinten) auf Schleifenlaenge n falten."""
    ld = n_of(LEAD)
    y = list(x[ld:ld + n])
    for i, v in enumerate(x[ld + n:ld + n + n_of(PAD)]):
        y[i] += v
    for j, v in enumerate(x[:ld]):
        y[n - ld + j] += v
    return y


def leer(n):
    return [0.0] * (n_of(LEAD) + n + n_of(PAD))


def stereo_aus(mono_l, mono_r, send_l, send_r, rt, wet_db, damp, seed, n):
    """Trocken (mono_l/mono_r, gepolstert) plus Hall aus den Sends; Rueckgabe gefaltete (L, R) der Schleifenlaenge n."""
    out = []
    for dry, send, sd in ((mono_l, send_l, seed), (mono_r, send_r, seed + 1)):
        if send is not None and wet_db is not None:
            w = reverb(send, rt60=rt, size=1.0, damp_hz=damp, tail=0.5, seed=sd)[:len(dry)]
            g = lin(wet_db)
            y = [a + g * b for a, b in zip(dry, w)]
        else:
            y = dry
        out.append(falten2(y, n))
    return out[0], out[1]


def render_a(ev, n):
    npad = n_of(LEAD) + n + n_of(PAD)
    zeit = {}
    cache = {}

    def klang(key):
        if key not in cache:
            a = key.split(":")
            if a[0] == "herz":
                cache[key] = K.herzschlag(a[1])
            elif a[0] == "dampf":
                cache[key] = K.dampf()
            else:
                cache[key] = K.stoss(stoss_noten_von(key))
        return cache[key]

    st = {}
    # Herzschlag: mittig, trocken
    h = leer(n)
    for t, key, g in ev["herz"]:
        legen(h, klang(key), t, g)
    st["herz"] = (falten2(h, n), falten2(h, n))
    # Dampf: abwechselnd links/rechts, kleiner Hall
    dl, dr = leer(n), leer(n)
    for i, (t, key, g) in enumerate(ev["dampf"]):
        gl, gr = pan_gains(-0.35 if i % 2 == 0 else 0.35)
        legen(dl, klang(key), t, g * gl)
        legen(dr, klang(key), t, g * gr)
    st["dampf"] = stereo_aus(dl, dr, dl, dr, 0.9, -14.0, 4500.0, 61, n)
    # Stoss: Pan wechselt je Ereignis, Hall deutlich
    sl, sr_ = leer(n), leer(n)
    for i, (t, key, g) in enumerate(ev["stoss"]):
        gl, gr = pan_gains((-0.3, 0.0, 0.3, 0.0)[i % 4])
        legen(sl, klang(key), t, g * gl)
        legen(sr_, klang(key), t, g * gr)
    st["stoss"] = stereo_aus(sl, sr_, sl, sr_, 1.5, -8.0, 3500.0, 71, n)
    return st, cache


def render_b(ev, n):
    npad = n_of(LEAD) + n + n_of(PAD)
    cache = {}
    st = {}
    # Saugpuls: Ereigniszeit = Schlag; Klang beginnt VORLAUF_SAUG frueher
    sg = leer(n)
    x = K.saugpuls()
    for t, key, g in ev["saug"]:
        legen(sg, x, t - K.VORLAUF_SAUG, g)
    st["saug"] = (falten2(sg, n), falten2(sg, n))
    # Klicks
    kl, kr = leer(n), leer(n)
    for i, (t, key, g) in enumerate(ev["klick"]):
        art = key.split(":")[1]
        if art not in cache:
            cache[art] = K.klick(art)
        gl, gr = pan_gains((0.45, -0.25)[i % 2] if art == "hoch" else (-0.4, 0.2)[i % 2])
        legen(kl, cache[art], t, g * gl)
        legen(kr, cache[art], t, g * gr)
    st["klick"] = stereo_aus(kl, kr, kl, kr, 0.8, -16.0, 5000.0, 81, n)
    # Pad: pro Block eine Tonsumme (links/rechts mit anderer Phase), Filterfahrt, dann Gate
    for name, off in (("pad", 0), ("pad_hoch", 12)):
        if not ev[name]:
            st[name] = (None, None)
            continue
        ch = []
        for c, versatz in enumerate((0.0, 0.5)):
            osc = leer(n)
            for blk in range(4):
                t0, t1 = blk * 16.0, (blk + 1) * 16.0
                noten = [m + off for m in PAD_NOTEN[blk]]
                a0 = n_of(t0 - 0.04) + n_of(LEAD)
                nn = n_of(t1 - t0 + 0.08)
                tmp = K.gatepad_roh(noten, nn, versatz)
                fw = n_of(0.08)
                for i in range(fw):
                    w = math.sin(0.5 * math.pi * i / fw) ** 2
                    tmp[i] *= w if blk > 0 or True else 1.0
                    tmp[nn - 1 - i] *= w
                for i in range(nn):
                    if 0 <= a0 + i < len(osc):
                        osc[a0 + i] += tmp[i]
            fcs = [K_filter(i * 32 / SR - LEAD) for i in range((len(osc) + 31) // 32)]
            if off:
                fcs = [min(f * 1.5, 5200.0) for f in fcs]
            y = K.svf_blk(osc, fcs, q=1.4)
            ch.append(y)
        # Gate-Kurve: Stufen je Ereignis, Dauer = bis zum naechsten Gate-Schritt bzw. 1 Schritt; weiche Flanken
        gate = [0.0] * len(ch[0])
        for t, key, g in ev[name]:
            i0 = int(round((t + LEAD) * SR))
            i1 = min(len(gate), i0 + n_of(STEP_B * 0.96))
            for i in range(i0, i1):
                if g > gate[i]:
                    gate[i] = g
        gs = 0.0
        ka, kr_ = 1.0 - math.exp(-1.0 / (SR * 0.006)), 1.0 - math.exp(-1.0 / (SR * 0.055))
        for i in range(len(gate)):
            tgt = gate[i]
            gs += (ka if tgt > gs else kr_) * (tgt - gs)
            gate[i] = gs
        l_ = [a * b for a, b in zip(ch[0], gate)]
        r_ = [a * b for a, b in zip(ch[1], gate)]
        st[name] = stereo_aus(l_, r_, l_, r_, 1.6, -9.0, 4000.0, 91 + off, n)
    return st, cache


def K_filter(t):
    return filter_hz(min(max(t, 0.0), 64.0))


def duck_events(v, ev):
    if v == "a":
        return [(t, k, g) for t, k, g in ev["herz"] if k.endswith("lub")]
    return [(t, k, g) for t, k, g in ev["saug"]]


def stem_lufs_(st, tmp, name):
    """Stem-Lautheit; vorher um 12 dB abgesenkt, damit write_wav nichts abschneidet (ungeregelte Stems koennen ueber 1 liegen), danach zurueckgerechnet."""
    g = 0.25
    return R44.stem_lufs([[s * g for s in st[0]], [s * g for s in st[1]]], tmp, name) + 20 * math.log10(1 / g)


def bauen(v, basis, aus, tmp):
    n = n_of(LAENGE)
    ev = ev_a() if v == "a" else ev_b()
    st, cache = (render_a if v == "a" else render_b)(ev, n)
    st = {k: x for k, x in st.items() if x[0] is not None}
    # Stems auf Ziel-Lautheit
    ziel = ZIEL_LUFS[v]
    roh, gain = {}, {}
    for k, x in st.items():
        roh[k] = stem_lufs_(x, tmp, "s45-%s-%s" % (v, k))
        gain[k] = ziel[k] - roh[k]
    duck = R44.duck_kurve(duck_events(v, ev))
    bl = [a * d for a, d in zip(basis[0], duck)]
    br = [a * d for a, d in zip(basis[1], duck)]
    L, R = list(bl), list(br)
    sk = {}
    for k, x in st.items():
        g = lin(gain[k])
        xl = [s * g for s in x[0]]
        xr = [s * g for s in x[1]]
        sk[k] = (xl, xr)
        L = [a + b for a, b in zip(L, xl)]
        R = [a + b for a, b in zip(R, xr)]
    pk0 = max(max(abs(x) for x in L), max(abs(x) for x in R))
    vor = 0.5 / pk0
    (Ln, Rn), i, pk, g = B.normieren([[x * vor for x in L], [x * vor for x in R]], -23.0, tmp, "kampf45-" + v, spitze_max=-1.0)
    g_ges = g + 20 * math.log10(vor)
    name = Path(aus) / ("kampf-r45-%s.ogg" % v)
    B.ogg_schreiben([Ln, Rn], name, tmp, sha=False)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(name), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p_(name.with_suffix(".png"))], check=True)
    bas = R44.stem_lufs([list(bl), list(br)], tmp, "b45-" + v)
    info = dict(variante=v, laenge_s=LAENGE, roh_lufs=round(i, 3), spitze_roh_dbfs=round(pk, 2), verstaerkung_db=round(g_ges, 4),
                stem_lufs_ungeregelt={k: round(x, 3) for k, x in roh.items()}, stem_gewinn_db={k: round(x, 3) for k, x in gain.items()},
                stem_lufs_roh={**{k: round(ziel[k], 3) for k in st}, "basis": round(bas, 3)},
                stem_lufs_ausgabe={**{k: round(ziel[k] + g_ges, 3) for k in st}, "basis": round(bas + g_ges, 3)},
                ereignisse={k: len(x) for k, x in ev.items()})
    json.dump(info, open(Path(tmp) / ("info45-%s.json" % v), "w"), indent=1)
    json.dump({s: [(round(t, 4), k, round(x, 3)) for t, k, x in ev[s]] for s in ev}, open(Path(tmp) / ("ereignisse45-%s.json" % v), "w"))
    sd = dict(basis_duck=(f32(bl), f32(br)), mix_roh=(f32(L), f32(R)), duck=f32(duck), g_db=g_ges, stems={k: (f32(x[0]), f32(x[1])) for k, x in sk.items()})
    Path(tmp, "stems45-%s.pkl" % v).write_bytes(pickle.dumps(sd))
    print(v, json.dumps(info), flush=True)


# --- Einzelproben ---------------------------------------------------------------------------------------------------------------------------------------
def ogg_mono(x, pfad, tmp):
    x = K.spitze_auf(K.fade(list(x), 25.0), lin(-3.0))
    w = Path(tmp) / (Path(pfad).stem + "-einzel.wav")
    write_wav(w, [x])
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(w), "-c:a", "libvorbis", "-q:a", "5", "-map_metadata", "-1", p_(pfad)], check=True)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(pfad), "-lavfi", "showspectrumpic=s=700x300:legend=0:scale=log", p_(Path(pfad).with_suffix(".png"))], check=True)


def einzelproben(aus, tmp):
    def spur(teile, laenge):
        y = [0.0] * n_of(laenge)
        for t, x, g in teile:
            i0 = n_of(t)
            for i in range(min(len(x), len(y) - i0)):
                y[i0 + i] += g * x[i]
        return y
    lub, dub = K.herzschlag("lub"), K.herzschlag("dub")
    ogg_mono(spur([(0.1, lub, 1.0), (0.35, dub, 0.62), (1.1, lub, 1.0), (1.35, dub, 0.62)], 2.0), Path(aus) / "klang-herzschlag.ogg", tmp)
    d = K.dampf()
    ogg_mono(spur([(0.1, d, 1.0), (0.9, d, 0.7)], 1.4), Path(aus) / "klang-dampf.ogg", tmp)
    s1, s2 = K.stoss(K.stoss_noten([4, 7, 11], 7)), K.stoss(K.stoss_noten([4, 7, 11], 11))
    s3, s4 = K.stoss(K.stoss_noten([4, 7, 11], 4)), K.stoss(K.stoss_noten([0, 4, 7], 0))
    ogg_mono(spur([(0.1, s1, 1.0), (0.6, s2, 0.8), (1.1, s3, 0.9), (1.6, s4, 0.8)], 2.6), Path(aus) / "klang-stoss.ogg", tmp)
    sg = K.saugpuls()
    ogg_mono(spur([(0.0, sg, 1.0), (1.0, sg, 0.8)], 2.0), Path(aus) / "klang-saugpuls.ogg", tmp)
    kh, kt = K.klick("hoch"), K.klick("tief")
    ogg_mono(spur([(0.1, kh, 1.0), (0.4, kt, 0.8), (0.7, kh, 1.0), (0.9, kt, 0.8), (1.1, kh, 1.0)], 1.5), Path(aus) / "klang-klick.ogg", tmp)
    # Gate-Pad: 4 s Em, Filter 700 -> 2400 Hz, Muster swing1 / swing2
    n = n_of(4.0)
    osc = K.gatepad_roh([52 + 0, 59, 64, 67], n)
    fcs = [700.0 + 1700.0 * (k * 32 / n) for k in range(n // 32 + 1)]
    y = K.svf_blk(osc, fcs, q=1.4)
    gate = [0.0] * n
    for bar, pat in enumerate((GATE_B["swing1"], GATE_B["swing2"])):
        for stp, c in enumerate(pat):
            if c != ".":
                i0 = n_of(bar * BAR + stp * STEP_B)
                for i in range(i0, min(n, i0 + n_of(STEP_B * 0.96))):
                    gate[i] = max(gate[i], GATE_WERT[c])
    gs = 0.0
    ka, kr_ = 1.0 - math.exp(-1.0 / (SR * 0.006)), 1.0 - math.exp(-1.0 / (SR * 0.055))
    for i in range(n):
        gs += (ka if gate[i] > gs else kr_) * (gate[i] - gs)
        gate[i] = gs
    ogg_mono([a * b for a, b in zip(y, gate)], Path(aus) / "klang-gatepad.ogg", tmp)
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
    einzelproben(a.aus, a.tmp)
    if a.nur_klaenge:
        return
    basis = R44.basis_dekodieren(a.basis)
    assert len(basis[0]) == n_of(LAENGE), len(basis[0])
    for v in a.var.split(","):
        bauen(v, basis, a.aus, a.tmp)
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
