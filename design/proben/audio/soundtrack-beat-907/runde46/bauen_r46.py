"""Runde 46 (Issue #907): Kampfstueck fuer normale Kaempfe auf der Basis assets/audio/musik-katakomben.ogg (e-Moll, 60 BPM, 64 s, Klang unveraendert).

Genau ZWEI tragende Elemente (Urteil r45: 'Das Konzept Herzschlag finde ich gut ... Der synth bei B passt ganz gut', aber 'wild eingestreute Samples, nicht an die
Atmosphaere angepasst'):
  herz   Herzschlag-Puls (lub-dub), weich und dumpf, auf der Wurzel des Basis-Akkords. Festes Muster: Paar auf Schlag 1 jedes Taktes (lub 0 s, dub +0,25 s).
  synth  der zerhackte Saegezahn-Akkord aus r45-b (Triolen-Gate), mit Filterfahrt, aber sehr dunkel (Grenzfrequenz 122 bis 281 Hz, so gewaehlt, dass der Schwerpunkt ueber 200 Hz nicht ueber dem der Basis liegt) und eine Oktave tiefer (Basis-Lage).
Verlauf NUR ueber Dichte, Filter und Pegel dieser zwei Elemente (keine neuen Klaenge):
  Takt  1- 4  Einstieg      Herz: ein Paar je Takt (Schlag 1); Synth: nur die vier Hauptschlaege ('9..9..9..9..'), Filter zu
  Takt  5- 8  Aufbau        Herz wie vorher; Synth mit Nachschlaegen ('9.59.59.59.5'), Filter oeffnet leicht
  Takt  9-24  Muster        Herz: zweites Paar auf Schlag 3; Synth: Nachschlagmuster, Filter oeffnet weiter
  Takt 25-29  Gipfel        Herz: vier Paare je Takt (Schlaege 1-4); Synth: dichtes Muster ('9.99.99.99.9'), Filter am weitesten offen
  Takt 30-32  Entspannung   Herz: ein Paar je Takt; Synth: Hauptschlaege, dann nur noch ein Rest, Filter schliesst (schleift in den Einstieg)
EINBETTUNG (Kern der Runde): beide Elemente laufen durch DENSELBEN Raum wie die Basis (tools/audio/musik_klang.REVERB: rt60 2,8 s, Groesse 1,5, Daempfung 2500 Hz, Send 0,5,
Seeds 6/7) und danach durch dieselbe PS1-Kette (ambiente_hp3.ps1_loop). Die zwei Fassungen unterscheiden sich NUR darin:
  a  tief im Raum   trocken 0,55, Hall 1,15, Mischung zusaetzlich bei 1000 Hz tiefpassgefiltert, Elemente 2,5 dB leiser
  b  naeher         trocken 1,00, Hall 0,70 (= Einstellung der Basis), kein Zusatzfilter
Aufruf: python bauen_r46.py --tmp <ordner> --aus <ordner> [--var a,b] [--nur-klaenge]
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
sys.path.insert(0, str(HERE.parent / "runde45"))
sys.path.insert(0, str(HERE))
import bauen_r44 as R44  # noqa: E402  (Geruest: Basis laden, Duck, Normierung; KEINE Klaenge von dort)
import klang_r46 as K  # noqa: E402
import klang_r45 as K45  # noqa: E402
import musik_klang as MK  # noqa: E402
from synth import SR, lin, n_of, reverb, write_wav  # noqa: E402

B = R44.B
BAR = 2.0
BARS = 32
LAENGE = BARS * BAR
LEAD = 1.0
PAD = 6.0
BASIS_PFAD = R44.BASIS_PFAD
STEP_B = BAR / 12.0

SYNTH_Q = 1.4
OKT = -12                                       # Synth-Akkord eine Oktave tiefer als r45 (Basis-Lage E2 B2 E3 G3)
PAD_NOTEN = [[52 + OKT, 59 + OKT, 64 + OKT, 67 + OKT], [52 + OKT, 60 + OKT, 64 + OKT, 67 + OKT], [52 + OKT, 57 + OKT, 60 + OKT, 64 + OKT], [54 + OKT, 59 + OKT, 62 + OKT, 66 + OKT]]
HERZ_MIDI = [40, 40, 40, 42]                    # Ton je 16-s-Block: E2 (Em, C/E, Am/E: E gehoert zu allen drei Akkorden), Fis2 (Hm/F#)
FILTER_PUNKTE = [(0.0, 122.0), (8.0, 122.0), (16.0, 155.0), (32.0, 192.0), (48.0, 237.0), (60.0, 281.0), (64.0, 122.0)]   # gemessen: Schwerpunkt ab 200 Hz knapp unter dem der Basis (278 Hz)

# Ziel-Lautheit der Elemente (LUFS roh, vor der Gesamtnormierung; die Basis mit Duck liegt bei etwa -22,7)
ZIEL_LUFS = {"a": dict(herz=-27.5, synth=-29.0), "b": dict(herz=-25.0, synth=-26.5)}
EINBETTUNG = {"a": dict(dry_g=0.55, wet_g=1.15, lp_misch=1000.0), "b": dict(dry_g=1.0, wet_g=0.70, lp_misch=None)}

GATE = {"ruhig": "9..9..9..9..", "nach": "9.59.59.59.5.", "dicht": "9.99.99.99.9", "rest": "5.....3.....", "halten": "9..9..9..9.."}
GATE_WERT = {"9": 1.0, "5": 0.45, "3": 0.22, ".": 0.0}


def p_(x):
    return str(x).replace("\\", "/")


def f32(c):
    return array.array("f", c)


def abschnitt(k):
    """0 Einstieg (Takt 1-4), 1 Aufbau (5-8), 2 Muster (9-24), 3 Gipfel (25-29), 4 Entspannung (30-32); k = Taktnummer ab 0."""
    return 0 if k < 4 else 1 if k < 8 else 2 if k < 24 else 3 if k < 29 else 4


# --- Ereignisse ---------------------------------------------------------------------------------------------------------------------------------------
def herz_zeiten(k):
    s = abschnitt(k)
    if s in (0, 1, 4):
        return [(0.0, 1.0)]
    if s == 2:
        return [(0.0, 1.0), (1.0, 0.85)]
    return [(0.0, 1.0), (0.5, 0.7), (1.0, 0.85), (1.5, 0.7)]


def gate_muster(k):
    s = abschnitt(k)
    if s == 0:
        return GATE["ruhig"]
    if s in (1, 2):
        return GATE["nach"]
    if s == 3:
        return GATE["dicht"]
    return GATE["rest"] if k == 31 else GATE["ruhig"]


def ereignisse():
    ev = {"herz": [], "synth": []}
    for k in range(BARS):
        for dt, g in herz_zeiten(k):
            ev["herz"].append((k * BAR + dt, "lub", g))
            ev["herz"].append((k * BAR + dt + 0.25, "dub", 0.62 * g))
        for st, c in enumerate(gate_muster(k)[:12]):
            if c != ".":
                ev["synth"].append((k * BAR + st * STEP_B, "gate:" + c, GATE_WERT[c]))
    return ev


def filter_hz(t):
    t = min(max(t, 0.0), 64.0)
    for (t0, f0), (t1, f1) in zip(FILTER_PUNKTE, FILTER_PUNKTE[1:]):
        if t0 <= t <= t1:
            u = (t - t0) / (t1 - t0)
            return f0 * (f1 / f0) ** u if t1 == 64.0 else f0 + (f1 - f0) * u
    return FILTER_PUNKTE[-1][1]


# --- Rendern (trocken, gepolstert) --------------------------------------------------------------------------------------------------------------------
def leer(n):
    return [0.0] * (n_of(LEAD) + n + n_of(PAD))


def legen(dst, src, t, g):
    i0 = int(round((t + LEAD) * SR))
    n = min(len(src), len(dst) - i0)
    for i in range(n):
        dst[i0 + i] += g * src[i]


def falten2(x, n):
    """Gepolstertes Array (LEAD vorne, Rest hinten) auf Schleifenlaenge n falten."""
    ld = n_of(LEAD)
    y = list(x[ld:ld + n])
    for i, v in enumerate(x[ld + n:ld + n + n_of(PAD)]):
        y[i % n] += v
    for j, v in enumerate(x[:ld]):
        y[(n - ld + j) % n] += v
    return y


def herz_trocken(ev, n):
    cache = {}
    h = leer(n)
    for i, (t, art, g) in enumerate(ev):
        blk = min(3, int(t // 16.0))
        key = (art, blk, i % 5)          # fuenf Streuungs-Varianten je Art und Block (Tonhoehe/Pegel leicht verschieden, reihum)
        if key not in cache:
            cache[key] = K.herzschlag(art, HERZ_MIDI[blk], 1000 * blk + 10 * (i % 5) + (1 if art == "dub" else 0))
        legen(h, cache[key], t, g)
    return h, h


def synth_trocken(ev, n, bloecke, filt, gesamt_s):
    """bloecke: Liste (t0, t1, Noten); filt(t) -> Hz. Gibt (L, R) gepolstert zurueck (Gate angewendet)."""
    ch = []
    for versatz in (0.0, 0.5):
        osc = [0.0] * (n_of(LEAD) + n + n_of(PAD))
        for t0, t1, noten in bloecke:
            a0 = n_of(t0 - 0.04) + n_of(LEAD)
            nn = n_of(t1 - t0 + 0.08)
            tmp = K.synth_stimmen(noten, nn, versatz)
            fw = n_of(0.08)
            for i in range(fw):
                w = math.sin(0.5 * math.pi * i / fw) ** 2
                tmp[i] *= w
                tmp[nn - 1 - i] *= w
            for i in range(nn):
                if 0 <= a0 + i < len(osc):
                    osc[a0 + i] += tmp[i]
        fcs = [filt(i * 32 / SR - LEAD) for i in range((len(osc) + 31) // 32)]
        ch.append(K45.svf_blk(osc, fcs, q=SYNTH_Q))
    gate = [0.0] * len(ch[0])
    for t, _k, g in ev:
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
    return [a * b for a, b in zip(ch[0], gate)], [a * b for a, b in zip(ch[1], gate)]


# --- Raum --------------------------------------------------------------------------------------------------------------------------------------------
def hall_pad(dl, dr):
    """Der Hall der Basis (musik_klang.REVERB, Send 0,5, Seeds 6/7) auf dem gepolsterten Trockensignal; Rueckgabe Hall ohne Anteil, gleich lang."""
    rev = dict(MK.REVERB)
    rev.pop("seed")
    out = []
    for d, sd in ((dl, 6), (dr, 7)):
        w = reverb([v * MK.SEND for v in d], tail=0.5, seed=sd, **rev)
        out.append(w[:len(d)])
    return out[0], out[1]


def einbetten(dry, wet, dry_g, wet_g, lp_misch, n):
    """Mischung wie in der Basis (trocken * dry_g + Hall * wet_g), gefaltet auf Schleifenlaenge, optional Tiefpass der Mischung (kreisfoermig ueber 2 Durchlaeufe)."""
    mix = []
    for d, w in zip(dry, wet):
        m = [dry_g * a + wet_g * b for a, b in zip(d, w)]
        m = falten2(m, n)
        if lp_misch:
            m2 = K.lp1(m + m, lp_misch)[n:]
            m = m2
        mix.append(m)
    return mix


def kette(stereo):
    """hp1 20 Hz (kreisfoermig, wie die Basis) und PS1-Kette."""
    out = []
    for c in stereo:
        a = math.exp(-2.0 * math.pi * 20.0 / SR)
        y = []
        px = pyv = 0.0
        for _ in range(2):
            y = []
            for v in c:
                pyv = a * (pyv + v - px)
                px = v
                y.append(pyv)
        out.append(y)
    return K.ps1(out)


def leistung(st):
    return sum(v * v for c in st for v in c) / max(1, len(st[0]))


def stem_lufs_(st, tmp, name):
    g = 0.25
    return R44.stem_lufs([[s * g for s in st[0]], [s * g for s in st[1]]], tmp, name) + 20 * math.log10(1 / g)


# --- Bauen -------------------------------------------------------------------------------------------------------------------------------------------
def trocken_und_hall(tmp):
    """Trockene Elemente und ihr Hall (einmal gerechnet, gilt fuer beide Fassungen: die Fassungen unterscheiden sich nur im Mischen)."""
    pk = Path(tmp) / "trocken46.pkl"
    if pk.exists():
        return pickle.loads(pk.read_bytes())
    n = n_of(LAENGE)
    ev = ereignisse()
    el = {}
    hl = herz_trocken(ev["herz"], n)
    el["herz"] = dict(dry=(f32(hl[0]), f32(hl[1])))
    print("Herz trocken fertig", flush=True)
    bl = [(i * 16.0, (i + 1) * 16.0, PAD_NOTEN[i]) for i in range(4)]
    sy = synth_trocken(ev["synth"], n, bl, filter_hz, LAENGE)
    el["synth"] = dict(dry=(f32(sy[0]), f32(sy[1])))
    print("Synth trocken fertig", flush=True)
    for k in el:
        d = el[k]["dry"]
        w = hall_pad(list(d[0]), list(d[1]))
        el[k]["wet"] = (f32(w[0]), f32(w[1]))
        print("Hall", k, "fertig", flush=True)
    res = dict(ev=ev, el=el)
    pk.write_bytes(pickle.dumps(res))
    return res


def bauen(v, basis, aus, tmp, tr):
    n = n_of(LAENGE)
    ev, el = tr["ev"], tr["el"]
    cfg, ziel = EINBETTUNG[v], ZIEL_LUFS[v]
    stems, roh, gain, anteil, direkt, hallp = {}, {}, {}, {}, {}, {}
    for k in ("herz", "synth"):
        d, w = el[k]["dry"], el[k]["wet"]
        pd = leistung([[cfg["dry_g"] * x for x in c] for c in d])
        pw = leistung([[cfg["wet_g"] * x for x in c] for c in w])
        anteil[k] = pw / (pd + pw)
        mix = einbetten([list(d[0]), list(d[1])], [list(w[0]), list(w[1])], cfg["dry_g"], cfg["wet_g"], cfg["lp_misch"], n)
        st = kette(mix)
        roh[k] = stem_lufs_(st, tmp, "s46-%s-%s" % (v, k))
        gain[k] = ziel[k] - roh[k]
        stems[k] = st
        print(v, k, "eingebettet", flush=True)
    duck = R44.duck_kurve([(t, kk, g) for t, kk, g in ev["herz"] if kk == "lub"])
    bl = [a * d for a, d in zip(basis[0], duck)]
    br = [a * d for a, d in zip(basis[1], duck)]
    L, R = list(bl), list(br)
    sk = {}
    for k, x in stems.items():
        g = lin(gain[k])
        xl, xr = [s * g for s in x[0]], [s * g for s in x[1]]
        sk[k] = (xl, xr)
        L = [a + b for a, b in zip(L, xl)]
        R = [a + b for a, b in zip(R, xr)]
    pk0 = max(max(abs(x) for x in L), max(abs(x) for x in R))
    vor = 0.5 / pk0
    (Ln, Rn), i, pk, g = B.normieren([[x * vor for x in L], [x * vor for x in R]], -23.0, tmp, "kampf46-" + v, spitze_max=-1.0)
    g_ges = g + 20 * math.log10(vor)
    name = Path(aus) / ("kampf-r46-%s.ogg" % v)
    B.ogg_schreiben([Ln, Rn], name, tmp, sha=False)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(name), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p_(name.with_suffix(".png"))], check=True)
    bas = R44.stem_lufs([list(bl), list(br)], tmp, "b46-" + v)
    info = dict(variante=v, laenge_s=LAENGE, roh_lufs=round(i, 3), spitze_roh_dbfs=round(pk, 2), verstaerkung_db=round(g_ges, 4),
                stem_lufs_ungeregelt={k: round(x, 3) for k, x in roh.items()}, stem_gewinn_db={k: round(x, 3) for k, x in gain.items()},
                stem_lufs_roh={**{k: round(ziel[k], 3) for k in stems}, "basis": round(bas, 3)},
                stem_lufs_ausgabe={**{k: round(ziel[k] + g_ges, 3) for k in stems}, "basis": round(bas + g_ges, 3)},
                hall_anteil={k: round(x, 4) for k, x in anteil.items()}, einbettung=cfg,
                ereignisse={k: len(x) for k, x in ev.items()})
    json.dump(info, open(Path(tmp) / ("info46-%s.json" % v), "w"), indent=1)
    json.dump({s: [(round(t, 4), k, round(x, 3)) for t, k, x in ev[s]] for s in ev}, open(Path(tmp) / ("ereignisse46-%s.json" % v), "w"))
    sd = dict(basis_duck=(f32(bl), f32(br)), mix_roh=(f32(L), f32(R)), duck=f32(duck), g_db=g_ges, stems={k: (f32(x[0]), f32(x[1])) for k, x in sk.items()})
    Path(tmp, "stems46-%s.pkl" % v).write_bytes(pickle.dumps(sd))
    print(v, json.dumps(info), flush=True)


# --- Einzelproben (mit Raum, so wie im Stueck: Fassung b) -------------------------------------------------------------------------------------------
def ogg_stereo(st, pfad, tmp):
    pk = max(max(abs(v) for v in c) for c in st) or 1.0
    g = lin(-3.0) / pk
    fo = n_of(0.02)
    st = [[v * g for v in c] for c in st]
    for c in st:
        for j in range(fo):
            w = 0.5 - 0.5 * math.cos(math.pi * j / fo)
            c[len(c) - 1 - j] *= w
            c[j] *= w
    B.ogg_schreiben(st, Path(pfad), tmp, sha=False)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p_(pfad), "-lavfi", "showspectrumpic=s=700x300:legend=0:scale=log", p_(Path(pfad).with_suffix(".png"))], check=True)


def einzel_raum(dl, dr, n_loop, cfg):
    """Gepolstertes Trockensignal (Laenge n_loop + LEAD + PAD) -> Raum -> Schleifenlaenge n_loop -> Kette."""
    wl, wr = hall_pad(dl, dr)
    mix = einbetten([dl, dr], [wl, wr], cfg["dry_g"], cfg["wet_g"], cfg["lp_misch"], n_loop)
    return kette(mix)


def einzelproben(aus, tmp):
    cfg = EINBETTUNG["b"]
    n_loop = n_of(4.0)
    # Herz: zwei Paare je 2 s (Beat 1 und 3 des Stuecks), Raum
    h = [0.0] * (n_of(LEAD) + n_loop + n_of(PAD))
    for i, (t, art, g) in enumerate([(0.0, "lub", 1.0), (0.25, "dub", 0.62), (1.0, "lub", 0.85), (1.25, "dub", 0.53), (2.0, "lub", 1.0), (2.25, "dub", 0.62), (3.0, "lub", 0.85), (3.25, "dub", 0.53)]):
        legen(h, K.herzschlag(art, 40, 7000 + i), t, g)
    ogg_stereo(einzel_raum(h, list(h), n_loop, cfg), Path(aus) / "klang-herzschlag-r46.ogg", tmp)
    # Synth: 4 Takte Em, Filter 122 -> 281 Hz, zwei Takte Nachschlagmuster, zwei Takte dicht
    n_s = n_of(8.0)
    evs = []
    for k, pat in enumerate((GATE["nach"], GATE["nach"], GATE["dicht"], GATE["dicht"])):
        for st, c in enumerate(pat[:12]):
            if c != ".":
                evs.append((k * BAR + st * STEP_B, "gate:" + c, GATE_WERT[c]))
    sl, sr_ = synth_trocken(evs, n_s, [(0.0, 8.0, PAD_NOTEN[0])], lambda t: 122.0 + (281.0 - 122.0) * min(1.0, max(0.0, t) / 8.0), 8.0)
    ogg_stereo(einzel_raum(sl, sr_, n_s, cfg), Path(aus) / "klang-synth-r46.ogg", tmp)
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
    for v in a.var.split(","):
        bauen(v, basis, a.aus, a.tmp, tr)
    einzelproben(a.aus, a.tmp)
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
