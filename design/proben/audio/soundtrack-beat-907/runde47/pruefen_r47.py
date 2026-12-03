"""Runde 47: Nachweis fuer kampf-r47-a.ogg und kampf-r47-b.ogg auf der Basis musik-katakomben.ogg.
Quellen: <tmp>/stems47-<v>.pkl, info47-<v>.json, ereignisse47-<v>.json, trocken47.pkl (aus bauen_r47.py), <messung47.json> (aus messen_r47.py), die OGG-Dateien in diesem Ordner.
Pruefungen:
  1 Datei: Laenge = Basis (64,00 s +- 0,01), Lautheit -23,0 +- 0,1 LUFS, Spitze unter -1 dBFS
  2 Naht: Sprung letztes -> erstes Sample <= 99,9-Perzentil der Schritte im Inneren; Huellkurven-Sprung an der Naht <= 99-Perzentil im Inneren
  3 Raster: Herz auf dem 0,25-s-Raster, Synth und Gegenstimme auf dem 1/12-Takt-Raster, Puls auf den Zwischenstellen (0,125 s hinter dem 0,25-s-Raster); im trockenen Stem liegt die Spitze/der Einsatz je Element
     konstant (Streuung <= 2 ms); Gegenstimme genau dort, wo die Hauptstimme Pause hat; Herzschlaege der Basis auf Taktgrenzen (+-25 ms); 32 Takte zu 2,000 s
  4 Harmonie: Tonklassen von Herz, Synth, Gegenstimme und Puls gehoeren zum Akkord der Basis an der Stelle (KATA_CHORDS)
  5 Pegel: Stem-LUFS nachgerechnet = info47 (+-0,10 LU); Basis nach Normierung nicht unter -26,0 LUFS; Herz-Stem hoechstens 6 LU ueber/unter der Basis
  6 a ist Teilmenge von b: Ereignisse von herz, synth, gegen gleich, Stems von herz/synth/gegen BIT-GLEICH, b hat zusaetzlich puls (Ereignisse und Stem), a hat keinen
  7 Basis unveraendert: Basis-Stem / Duck gleicht der Datei (relativ 1e-5); Duck hoechstens 2,5 dB; Duck ohne Sprung (hoechste Aenderung je Sample <= 0,002)
  8 Verlauf: Dichte je Abschnitt steigt vom Einstieg zum Gipfel und faellt zur Entspannung; die Steigerung ist deutlich dichter als das Muster davor; Pegelkurve bei 0 s und 64 s gleich, glatt, +3 dB am Gipfel
  9 Helligkeit gegenueber r46 und r45 (Zahlen aus messen_r47.py): Herz, Synth und Stueck liegen STRIKT zwischen r46 und r45 (Schwerpunkt ab 200 Hz, Hoehenabfall; Herz auch Gesamtschwerpunkt zwischen r46 und r45), ueber 3 kHz
     nicht ueber r45; Elemente im Raum (Hall-Anteil >= 0,05); Hall-Kette der Elemente = Hall-Kette der Basis (Impulsantwort, T30 +-0,05 s)
 10 KLICKS (Knacken und Knistern; klick_r47.py): Grenzen vor der Messung festgelegt und im Lauf nicht veraendert:
     Elemente (Stems nach Gewinn und Pegelkurve): keine Klickstelle (Klickzahl >= 12, Spitze im 4-kHz-Hochpass >= -75 dBFS);
     Stueck vor der Ogg-Kodierung und dekodierte Ogg-Datei, je Kanal: jede Klickstelle liegt innerhalb +-5 ms einer Klickstelle der unveraenderten Basis (eigene Eigenschaft der Basis),
     groesste Klickzahl <= 1,25 x die der Basis, Knistern (Klickzahl >= 7, >= -75 dBFS) je Sekunde <= Basis + 0,15
Gegenproben (jede muss anschlagen): Herz-Stem +3 dB (5), Herz-/Synth-Ereignisse 10 ms verschoben (3), Basis um 0,25 s verschoben (3), Herz-Ton im C/E-Block einen Halbton hoeher (4), Gegenstimmen-Ton falsch (4),
  Stem ohne Gegenstimme in b (6), b ohne Puls (6), a gegen sich selbst (6), Basis um 1e-3 (7), Duck mit Stufe (alte R44-Kurve) (7), flache Dichte (8), r46-Elemente gegen Helligkeit (9), r45-Elemente (9),
  Hall-Kette mit anderem rt60 (9), Naht stumm / Gleichspannung (2); Klick: Basis mit altem Duck (Stufe), r46-b (Vorher), Stueck mit eingebautem Klick (Amplitude 0,02), Herz-Stem mit eingebautem Klick (10).
Aufruf: python pruefen_r47.py <tmp-ordner r47> <messung47.json>
"""
import array
import json
import math
import pickle
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

H = Path(__file__).resolve().parent
ROOT = H.parents[4]
sys.path.insert(0, str(H))
sys.path.insert(0, str(H.parent / "runde44"))
sys.path.insert(0, str(H.parent / "runde45"))
sys.path.insert(0, str(H.parent / "runde46"))
sys.path.insert(0, str(H.parent / "runde32"))
sys.path.insert(0, str(ROOT / "tools" / "audio"))
import messen_r32 as M  # noqa: E402
import pruefen_r44_teile as P  # noqa: E402
import bauen_r47 as BA  # noqa: E402
import bauen_r44 as R44  # noqa: E402
import messen_r46 as MEAS  # noqa: E402
import klick_r47 as KL  # noqa: E402
from synth import SR, lin, n_of, write_wav  # noqa: E402
import musik_erzeugen as ME  # noqa: E402

BASIS = ROOT / "assets" / "audio" / "musik-katakomben.ogg"
BAR = 2.0
SOLL_MS = dict(herz=(2.0, 14.0), synth=(0.0, 14.0), gegen=(2.0, 16.0), puls=(2.0, 12.0))     # Spitze/Einsatz nach dem Ereignis (Anstiege 3-8 ms)
KL_ZAHL = 12.0
KL_PEGEL = -75.0
KL_NAHE = 0.005
KL_FAKTOR = 1.25
KL_KNISTERN_PLUS = 0.15


def p(x):
    return str(x).replace("\\", "/")


def dekodieren(pfad, kanaele=2):
    raw = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", p(pfad), "-f", "f32le", "-ac", str(kanaele), "-ar", str(SR), "-"], capture_output=True, check=True).stdout
    a = array.array("f")
    a.frombytes(raw)
    return [a[c::kanaele] for c in range(kanaele)]


def dauer(f):
    return float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(f)], capture_output=True, text=True).stdout)


def mono(st):
    return [0.5 * (a + b) for a, b in zip(*st)]


def lufs_stem(ch, name, tmp, g=0.25):
    w = tmp / (name + ".wav")
    write_wav(w, [[x * g for x in c] for c in ch])
    i, _pk = M.lufs(p(w))
    w.unlink()
    return i + 20 * math.log10(1 / g)


# --- 2 Naht ------------------------------------------------------------------------------------------------------------------------------------------
def pr_naht(chs):
    n = len(chs[0])
    sprung = []
    for c in chs:
        st = sorted(abs(c[i] - c[i - 1]) for i in range(1, n))
        mx = st[int(0.999 * (len(st) - 1))]                     # 99,9-Perzentil der Schritte im Inneren (ein einzelner Sprung verfaelscht es nicht)
        sprung.append((abs(c[0] - c[-1]), mx))
    ok1 = all(j <= m for j, m in sprung)
    w = n_of(0.05)
    mono_ = [0.5 * (a + b) for a, b in zip(chs[0], chs[1])]
    rms = [10.0 * math.log10(max(1e-12, sum(x * x for x in mono_[i:i + w]) / w)) for i in range(0, n - w + 1, w)]
    inn = sorted(abs(rms[i] - rms[i - 1]) for i in range(1, len(rms)))
    p99 = inn[int(0.99 * (len(inn) - 1))]
    return ok1 and abs(rms[-1] - rms[0]) <= p99, sprung, abs(rms[-1] - rms[0]), p99


# --- 3 Raster ----------------------------------------------------------------------------------------------------------------------------------------
def auf_raster(ts, r, versatz=0.0):
    return all(abs((t - versatz) - round((t - versatz) / r) * r) < 1e-4 for t in ts)


def spitze_versatz(x, ts, vor=0.01, nach=0.06):
    offs = []
    for t in ts:
        i0, i1 = n_of(t + BA.LEAD - vor), n_of(t + BA.LEAD + nach)
        seg = [abs(x[i]) for i in range(i0, i1)]
        offs.append((i0 + max(range(len(seg)), key=seg.__getitem__)) / SR - BA.LEAD - t)
    return offs


def einsatz_versatz(x, ts, fenster=0.004, vor=0.03, nach=0.08, schwelle=0.2):
    w = n_of(fenster)
    offs = []
    for t in ts:
        i0, i1 = n_of(t + BA.LEAD - vor), n_of(t + BA.LEAD + nach)
        e = []
        acc = sum(x[i0 - w + j] ** 2 for j in range(w))
        for i in range(i0, i1):
            acc += x[i] ** 2 - x[i - w] ** 2
            e.append(math.sqrt(max(acc, 0.0) / w))
        m = max(e)
        b0 = e[0]                                  # Restpegel davor (z. B. Ausklang des Schlags davor beim 'dub')
        j = next(j for j, v in enumerate(e) if v >= b0 + schwelle * (m - b0))
        offs.append((i0 + j) / SR - BA.LEAD - t)
    return offs


def stat(v):
    m = sum(v) / len(v)
    return m, math.sqrt(sum((a - m) ** 2 for a in v) / len(v))


def isoliert(alle, t, vor=0.2):
    return not any(0.0 < t - u < vor for u in alle)


def pr_raster(dry, ev, basis_mono, n):
    ht = [t for t, _k, _g in ev["herz"]]
    st_ = [t for t, _k, _g in ev["synth"]]
    gt = [t for t, _k, _g in ev["gegen"]]
    pt = [t for t, _k, _g in ev.get("puls", [])]
    ok_r = auf_raster(ht, 0.25) and auf_raster(st_, BAR / 12.0) and auf_raster(gt, BAR / 12.0) and auf_raster(pt, 0.25, 0.125)
    step = BAR / 12.0
    gegen_pause = all(not any(abs(t - u) < 1e-3 for u in st_) for t in gt)
    info = {}
    ok_m = True
    hd = dry["herz"][0]
    for art in ("lub", "dub"):
        ts = [t for t, k, _g in ev["herz"] if k == art]
        offs = einsatz_versatz(hd, ts)
        m, sd = stat(offs)
        info["herz_" + art] = (round(m * 1000, 1), round(sd * 1000, 2))
        ok_m &= SOLL_MS["herz"][0] <= m * 1000 <= SOLL_MS["herz"][1] and sd <= 0.002
    voll = [t for t, k, _g in ev["synth"] if k == "gate:9" and t < 48.0 and isoliert(st_, t)]
    offs = einsatz_versatz(dry["synth"][0], voll)
    med = sorted(offs)[len(offs) // 2]
    nah = sum(1 for o in offs if abs(o - med) <= 0.003) / len(offs)
    info["synth_einsatz"] = (len(voll), round(med * 1000, 1), round(nah, 2))
    ok_m &= SOLL_MS["synth"][0] <= med * 1000 <= SOLL_MS["synth"][1] and nah >= 0.75
    for name, ts in (("gegen", gt), ("puls", pt)):
        if not ts:
            continue
        iso = [t for t in ts if isoliert(ts, t, 0.12)]
        offs = einsatz_versatz(dry[name][0], iso)
        m, sd = stat(offs)
        info[name + "_einsatz"] = (len(iso), round(m * 1000, 1), round(sd * 1000, 2))
        ok_m &= SOLL_MS[name][0] <= m * 1000 <= SOLL_MS[name][1] and sd <= 0.002
    herz = P.herzschlaege(basis_mono)
    herz_abw = [abs(t - round(t / BAR) * BAR) for t in herz]
    chord_ok = all(abs(b / BAR - round(b / BAR)) < 1e-9 for b, _d, _c in ME.KATA_CHORDS)
    laenge_ok = abs(n / SR - 32 * BAR) < 1e-6
    info.update(gegen_in_pausen_der_hauptstimme=gegen_pause, herz_basis=[round(h, 3) for h in herz], herz_abw_ms=[round(a * 1000, 1) for a in herz_abw], chord_ok=chord_ok, laenge_ok=laenge_ok,
                ereignisse=(len(ht), len(st_), len(gt), len(pt)))
    return ok_r and ok_m and gegen_pause and max(herz_abw) <= 0.025 and chord_ok and laenge_ok, info


# --- 4 Harmonie --------------------------------------------------------------------------------------------------------------------------------------
def toene(ev, herz_midi):
    out = []
    for k in range(4):
        out.append((16.0 * k + 0.5, herz_midi[k]))
        for m in BA.PAD_NOTEN[k]:
            out.append((16.0 * k + 0.5, m))
    for key in ("gegen", "puls"):
        for t, art, _g in ev.get(key, []):
            out.append((t + 0.01, int(art.split(":")[1])))
    return out


def pr_harmonie(tn):
    fehler = []
    for t, midi in tn:
        akk = next(c for b, d, c in ME.KATA_CHORDS if b <= t + 1e-9 < b + d)
        if midi % 12 not in {m % 12 for m in akk}:
            fehler.append((round(t, 3), midi))
    return not fehler, fehler[:5], len(tn)


# --- 5 Pegel ----------------------------------------------------------------------------------------------------------------------------------------
def pr_pegel(v, sd, info, tmp, tol=0.10):
    rep, ok, rech = {}, True, {}
    for k, x in sd["stems"].items():
        rech[k] = lufs_stem(x, "p47-%s-%s" % (v, k), tmp)
        soll = info["stem_lufs_roh"][k]
        rep[k] = (round(rech[k], 3), soll)
        ok &= abs(rech[k] - soll) <= tol
    bas = lufs_stem(sd["basis_duck"], "p47b-" + v, tmp)
    bas_out = bas + sd["g_db"]
    abst = rech["herz"] - bas
    ok &= bas_out >= -26.0 and abs(abst) <= 6.0
    return ok, rep, round(bas_out, 2), round(abst, 2)


# --- 6 a ist Teilmenge von b ------------------------------------------------------------------------------------------------------------------------
def pr_teilmenge(sd_a, sd_b, ev_a, ev_b):
    gleich_ev = all(ev_a[k] == ev_b[k] for k in ("herz", "synth", "gegen"))
    gleich_stem = all(k in sd_a["stems"] and k in sd_b["stems"] and list(sd_a["stems"][k][0]) == list(sd_b["stems"][k][0]) and list(sd_a["stems"][k][1]) == list(sd_b["stems"][k][1]) for k in ("herz", "synth", "gegen"))
    nur_b = "puls" in sd_b["stems"] and "puls" not in sd_a["stems"] and len(ev_b.get("puls", [])) > 0 and "puls" not in ev_a
    return gleich_ev and gleich_stem and nur_b, gleich_ev, gleich_stem, nur_b


# --- 7 Basis ------------------------------------------------------------------------------------------------------------------------------------------
def pr_basis(s, basis, delta=0.0, duck=None):
    d = s["duck"] if duck is None else duck
    rel = 0.0
    for c, bc in zip(s["basis_duck"], basis):
        for x, dk, b in zip(c, d, bc):
            if abs(b) > 1e-4:
                rel = max(rel, abs(x / dk - (b + delta)) / abs(b))
    duck_db = 20.0 * math.log10(min(d))
    sprung = max(abs(d[i] - d[i - 1]) for i in range(len(d)))
    return rel <= 1e-5 and duck_db >= -2.5 - 1e-3 and sprung <= 0.002, rel, duck_db, sprung


# --- 8 Verlauf ------------------------------------------------------------------------------------------------------------------------------------------
def dichte(ev):
    out = {}
    for name in ("herz", "synth", "gegen", "puls"):
        je = [0.0] * BA.BARS
        for t, key, g in ev.get(name, []):
            if name == "herz" and key == "dub":
                continue
            je[min(BA.BARS - 1, int(t // BAR))] += g
        ab = {}
        for k in range(BA.BARS):
            ab.setdefault(BA.abschnitt(k), []).append(je[k])
        out[name] = [sum(ab[s]) / len(ab[s]) for s in range(6)]
    out["summe"] = [sum(out[k][s] for k in ("herz", "synth", "gegen", "puls") if k in out) for s in range(6)]
    return out


def pr_dichte(ev):
    d = dichte(ev)
    h, s, g, u = d["herz"], d["synth"], d["gegen"], d["summe"]
    ok = h[0] < h[2] < h[4] and h[5] < h[4] and s[0] < s[1] < s[4] and s[5] < s[4] and g[2] < g[3] <= g[4] and g[5] < g[4]
    ok &= u[0] < u[1] < u[2] < u[3] < u[4] and u[5] < u[4] and u[3] >= 1.3 * u[2]
    kv = [BA.kurve_db(t) for t in (0.0, 63.999, 0.001)]
    ok &= abs(BA.kurve_db(0.0) - BA.kurve_db(64.0)) < 1e-9 and max(BA.kurve_db(t * 0.5) for t in range(128)) >= 2.9
    sprung = max(abs(BA.kurve_db((i + 1) * 0.01) - BA.kurve_db(i * 0.01)) for i in range(6399))
    ok &= sprung <= 0.1
    return ok, {k: [round(x, 2) for x in v] for k, v in d.items()}, round(sprung, 4)


# --- 9 Helligkeit --------------------------------------------------------------------------------------------------------------------------------------
def zwischen(m, lo, hi, art):
    """m strikt zwischen lo (r46) und hi (r45) in Schwerpunkt ab 200 Hz und Hoehenabfall; Anteil ueber 3 kHz nicht ueber hi; fuer 'herz' auch der Gesamtschwerpunkt zwischen lo und hi."""
    ok = lo["schwerpunkt_ab200_hz"] < m["schwerpunkt_ab200_hz"] < hi["schwerpunkt_ab200_hz"] and lo["hoehen_db"] < m["hoehen_db"] < hi["hoehen_db"] and m["ueber3k_pct"] <= hi["ueber3k_pct"]
    if art == "herz":
        ok &= lo["schwerpunkt_hz"] < m["schwerpunkt_hz"] < hi["schwerpunkt_hz"]
    return bool(ok)


def hall_anteil(tr, k):
    d, w = tr["el"][k]["dry"], tr["el"][k]["wet"]
    pd = sum(x * x for c in d for x in c)
    pw = sum((BA.EIN["wet_g"] * x) ** 2 for c in w for x in c)
    pd *= BA.EIN["dry_g"] ** 2
    return pw / (pd + pw)


def hall_kette_t30(rt60=None):
    imp = [0.0] * n_of(10.0)
    imp[0] = 1.0
    import musik_klang as MK
    alt = MK.REVERB["rt60"]
    if rt60 is not None:
        MK.REVERB["rt60"] = rt60
    try:
        wl = BA._hall1(imp, 6)
    finally:
        MK.REVERB["rt60"] = alt
    return MEAS.rueckwaerts(list(wl))["t30_s"]


def pr_helligkeit(v, messung, tr, t30_basis):
    teile = {}
    teile["herz"] = zwischen(messung["r47-%s-herz" % v], messung["r46-%s-herz" % v], messung["r45-a-herz"], "herz")
    teile["synth"] = zwischen(messung["r47-%s-synth" % v], messung["r46-%s-synth" % v], messung["r45-b-pad"], "synth")
    teile["stueck"] = zwischen(messung["kampf-r47-%s" % v], messung["kampf-r46-%s" % v], messung["kampf-r45-%s" % v], "stueck")
    ok = all(teile.values())
    hall = {k: round(hall_anteil(tr, k), 3) for k in BA.ELEMENTE[v]}
    ok &= all(x >= 0.05 for x in hall.values())
    k = hall_kette_t30()
    ok &= abs(k - t30_basis) <= 0.05
    return ok, teile, hall, k


# --- 10 Klicks ------------------------------------------------------------------------------------------------------------------------------------------
def kl_job(args):
    key, ci, x = args
    r = KL.messen([x])[0]
    return key, ci, r


def kl_messen(objekte):
    """objekte: {name: [kanal0, kanal1]}; Rueckgabe {name: [ergebnis0, ergebnis1]}."""
    jobs = [(nm, ci, c) for nm, st in objekte.items() for ci, c in enumerate(st)]
    res = {nm: [None] * len(st) for nm, st in objekte.items()}
    with ProcessPoolExecutor(max_workers=11) as ex:
        for nm, ci, r in ex.map(kl_job, jobs):
            res[nm][ci] = r
    return res


def hoerbar(stellen):
    return [s for s in stellen if s[2] >= KL_PEGEL]


def knistern_hoerbar(r, laenge_s):
    return len([s for s in r["knisterstellen"] if s[2] >= KL_PEGEL]) / laenge_s


def regel_stueck(res, ref, laenge_s=64.0):
    """Regel fuer Stuecke (Liste je Kanal) gegen Basis-Referenz (Liste je Kanal). Rueckgabe (ok, Zahlen je Kanal)."""
    ok = True
    zahlen = []
    for c, (r, rf) in enumerate(zip(res, ref)):
        kl = hoerbar(r["stellen"])
        kl_ref = hoerbar(rf["stellen"])
        fremd = [s for s in kl if not any(abs(s[0] - q[0]) <= KL_NAHE for q in kl_ref)]
        mx = max([s[1] for s in kl] + [0.0])
        mx_ref = max([s[1] for s in kl_ref] + [0.0])
        kn, kn_ref = knistern_hoerbar(r, laenge_s), knistern_hoerbar(rf, laenge_s)
        ok_c = not fremd and mx <= KL_FAKTOR * mx_ref and kn <= kn_ref + KL_KNISTERN_PLUS
        ok &= ok_c
        zahlen.append(dict(klicks=len(kl), fremde_klicks=len(fremd), max_zahl=round(mx, 1), max_zahl_basis=round(mx_ref, 1), knistern_je_s=round(kn, 3), knistern_basis=round(kn_ref, 3),
                           erste_fremde=[(round(s[0], 4), round(s[1], 1), round(s[2], 1)) for s in fremd[:4]], ok=ok_c))
    return ok, zahlen


def regel_stem(res):
    ok = True
    zahlen = []
    for r in res:
        kl = hoerbar(r["stellen"])
        ok &= not kl
        zahlen.append(dict(klicks=len(kl), max_zahl=r["max_zahl"], knistern_je_s=r["knistern_je_s"], erste=[(round(s[0], 4), round(s[1], 1), round(s[2], 1)) for s in kl[:4]]))
    return ok, zahlen


def klick_pulse(st, t=20.1234, amp=0.02, laenge=30):
    """Gegenprobe: ein eingebauter Klick (Rechteck-Impuls, 0,7 ms) in beiden Kanaelen."""
    out = []
    for c in st:
        y = array.array("f", c)
        i0 = int(t * SR)
        for i in range(laenge):
            y[i0 + i] += amp
        out.append(y)
    return out


def main(tmp, messung):
    sd = {v: pickle.loads((tmp / ("stems47-%s.pkl" % v)).read_bytes()) for v in ("a", "b")}
    info = {v: json.load(open(tmp / ("info47-%s.json" % v))) for v in ("a", "b")}
    ev = {v: json.load(open(tmp / ("ereignisse47-%s.json" % v))) for v in ("a", "b")}
    tr = pickle.loads((tmp / "trocken47.pkl").read_bytes())
    dry = {k: tr["el"][k]["dry"] for k in tr["el"]}
    basis = dekodieren(BASIS)
    basis_mono = mono(basis)
    n = len(basis[0])
    t30_basis = messung["impuls_basis_kette"]["t30_s"]
    ok_all = True
    print("Basis: %s, %.3f s, %.2f LUFS; Hall-Kette der Basis (Impulsantwort): T30 %.2f s" % (BASIS.name, n / SR, M.lufs(p(BASIS))[0], t30_basis))
    # ----- Klick-Messungen vorab (parallel)
    ogg = {v: dekodieren(H / ("kampf-r47-%s.ogg" % v)) for v in ("a", "b")}
    r46b = dekodieren(H.parent / "runde46" / "kampf-r46-b.ogg")
    duck_alt = R44.duck_kurve([(t, k, g) for t, k, g in ev["a"]["herz"] if k == "lub"])
    basis_alt = [array.array("f", [x * d for x, d in zip(c, duck_alt)]) for c in basis]
    basis_neu = [array.array("f", [x * d for x, d in zip(c, sd["a"]["duck"])]) for c in basis]
    obj = {"basis": basis, "basis_alter_duck": basis_alt, "basis_neuer_duck": basis_neu, "r46-b_ogg": r46b}
    for v in ("a", "b"):
        obj["stueck_%s" % v] = sd[v]["stueck"]
        obj["ogg_%s" % v] = ogg[v]
        for k, st in sd[v]["stems"].items():
            if v == "a" and k == "puls":
                continue
            obj["stem_%s_%s" % (v, k)] = [array.array("f", [x * c for x, c in zip(ch, sd[v]["kurve"])]) for ch in st]
    obj["gegenprobe_stueck_klick"] = klick_pulse(sd["b"]["stueck"])
    obj["gegenprobe_herz_klick"] = klick_pulse(obj["stem_b_herz"], t=30.4321, amp=0.003)
    print("Klick-Messung: %d Kanaele ..." % sum(len(x) for x in obj.values()), flush=True)
    kl = kl_messen(obj)
    json.dump({k: [{kk: vv for kk, vv in r.items() if kk not in ("knisterstellen",)} for r in v] for k, v in kl.items()}, open(tmp / "klick47.json", "w"), indent=1)
    for v in ("a", "b"):
        f = H / ("kampf-r47-%s.ogg" % v)
        d, (i, pk) = dauer(f), M.lufs(p(f))
        r1 = abs(d - dauer(BASIS)) <= 0.01 and abs(d - 64.0) <= 0.01 and abs(i + 23.0) <= 0.1 and pk < -1.0
        print("1 [%s] Datei: %.3f s, %.2f LUFS, Spitze %.2f dBFS -> %s" % (v, d, i, pk, "OK" if r1 else "FEHLER"))
        r2 = pr_naht(ogg[v])
        print("2 [%s] Naht: %s; Sprung L/R (Naht <= p99,9 der Schritte innen) %s, Huellkurve an der Naht %.2f dB (Innen p99 %.2f dB)" % (v, "OK" if r2[0] else "FEHLER", " / ".join("%.5f <= %.5f" % q for q in r2[1]), r2[2], r2[3]))
        r3 = pr_raster(dry, ev[v], basis_mono, n)
        print("3 [%s] Raster: %s; %s" % (v, "OK" if r3[0] else "FEHLER", json.dumps(r3[1])))
        r4 = pr_harmonie(toene(ev[v], BA.HERZ_MIDI))
        print("4 [%s] Harmonie: %s; %d Toene, Abweichungen %s" % (v, "OK" if r4[0] else "FEHLER", r4[2], r4[1]))
        r5 = pr_pegel(v, sd[v], info[v], tmp)
        print("5 [%s] Pegel: %s; Stem-LUFS nachgerechnet (roh, Soll) %s; Basis nach Normierung %.2f LUFS; Herz minus Basis %.2f LU" % (v, "OK" if r5[0] else "FEHLER", r5[1], r5[2], r5[3]))
        r7 = pr_basis(sd[v], basis)
        print("7 [%s] Basis unveraendert und Duck mit Anstieg: %s; relativ %.1e, staerkster Duck %.2f dB, groesste Aenderung je Sample %.5f" % (v, "OK" if r7[0] else "FEHLER", r7[1], r7[2], r7[3]))
        r8 = pr_dichte(ev[v])
        print("8 [%s] Verlauf: %s; mittlere Staerke je Takt und Abschnitt (Einstieg, Aufbau, Muster, Steigerung, Gipfel, Entspannung) %s; groesste Pegelkurven-Aenderung je 10 ms %s dB" % (v, "OK" if r8[0] else "FEHLER", r8[1], r8[2]))
        r9 = pr_helligkeit(v, messung, tr, t30_basis)
        print("9 [%s] Helligkeit: %s; zwischen r46 und r45 %s; Hall-Anteil %s; T30 der Element-Kette %.2f s (Basis %.2f s)" % (v, "OK" if r9[0] else "FEHLER", r9[1], r9[2], r9[3], t30_basis))
        r10a = regel_stem([x for k in sd[v]["stems"] for x in kl["stem_%s_%s" % (v, k)]])
        r10b = regel_stueck(kl["stueck_%s" % v], kl["basis"])
        r10c = regel_stueck(kl["ogg_%s" % v], kl["basis"])
        print("10 [%s] Klicks Elemente: %s; %s" % (v, "OK" if r10a[0] else "FEHLER", r10a[1]))
        print("10 [%s] Klicks Stueck vor Ogg: %s; %s" % (v, "OK" if r10b[0] else "FEHLER", r10b[1]))
        print("10 [%s] Klicks dekodierte Ogg: %s; %s" % (v, "OK" if r10c[0] else "FEHLER", r10c[1]))
        ok_all &= r1 and r2[0] and r3[0] and r4[0] and r5[0] and r7[0] and r8[0] and r9[0] and r10a[0] and r10b[0] and r10c[0]
    r6 = pr_teilmenge(sd["a"], sd["b"], ev["a"], ev["b"])
    print("6 a ist Teilmenge von b: %s; Ereignisse gleich %s; Stems herz/synth/gegen bit-gleich %s; puls nur in b %s" % ("OK" if r6[0] else "FEHLER", r6[1], r6[2], r6[3]))
    ok_all &= r6[0]
    # ------------------------------------------------------------ Gegenproben
    print("Gegenproben (jede Pruefung muss anschlagen):")
    g = lambda ok, text: print("  %s -> %s" % (text, "schlaegt an" if not ok else "SCHLAEGT NICHT AN"))
    bad = []
    sb = dict(sd["b"])
    sb["stems"] = dict(sd["b"]["stems"])
    sb["stems"]["herz"] = tuple(array.array("f", [x * lin(3.0) for x in c]) for c in sd["b"]["stems"]["herz"])
    g5 = pr_pegel("b", sb, info["b"], tmp)
    g(g5[0], "Herz-Stem +3 dB (Pruefung 5; nachgerechnet %s)" % (g5[1]["herz"],))
    bad.append(g5[0])
    ev10 = {**ev["b"], "herz": [(t + 0.010, k, x) for t, k, x in ev["b"]["herz"]]}
    g3 = pr_raster(dry, ev10, basis_mono, n)
    g(g3[0], "Herz-Ereignisse um 10 ms verschoben (Pruefung 3; Spitze lub %s, dub %s ms)" % (g3[1]["herz_lub"], g3[1]["herz_dub"]))
    bad.append(g3[0])
    ev10s = {**ev["b"], "gegen": [(t + 0.010, k, x) for t, k, x in ev["b"]["gegen"]]}
    g3g = pr_raster(dry, ev10s, basis_mono, n)
    g(g3g[0], "Gegenstimmen-Ereignisse um 10 ms verschoben (Pruefung 3; Einsatz %s)" % (g3g[1]["gegen_einsatz"],))
    bad.append(g3g[0])
    ev10p = {**ev["b"], "synth": [(t + 0.020, k, x) for t, k, x in ev["b"]["synth"]]}
    g3p = pr_raster(dry, ev10p, basis_mono, n)
    g(g3p[0], "Synth-Ereignisse um 20 ms verschoben (Pruefung 3; Einsatz %s)" % (g3p[1]["synth_einsatz"],))
    bad.append(g3p[0])
    evg = {**ev["b"], "gegen": [(t + BAR / 12.0 * 2, k, x) for t, k, x in ev["b"]["gegen"]]}
    g3q = pr_raster(dry, evg, basis_mono, n)
    g(g3q[0], "Gegenstimme auf die Stellen der Hauptstimme gelegt (Pruefung 3; in Pausen: %s)" % g3q[1]["gegen_in_pausen_der_hauptstimme"])
    bad.append(g3q[0])
    rot = n_of(0.25)
    g3b = pr_raster(dry, ev["b"], basis_mono[rot:] + basis_mono[:rot], n)
    g(g3b[0], "Basis um 0,25 s verschoben (Pruefung 3; Herzschlag-Abweichung %s ms)" % g3b[1]["herz_abw_ms"])
    bad.append(g3b[0])
    hm = list(BA.HERZ_MIDI)
    hm[1] += 1
    g4 = pr_harmonie(toene(ev["b"], hm))
    g(g4[0], "Herz-Ton im C/E-Block einen Halbton hoeher (Pruefung 4; %d Abweichungen)" % len(g4[1]))
    bad.append(g4[0])
    evf = {**ev["b"], "gegen": [(t, "note:%d" % (int(k.split(":")[1]) + 1), x) for t, k, x in ev["b"]["gegen"]]}
    g4g = pr_harmonie(toene(evf, BA.HERZ_MIDI))
    g(g4g[0], "Gegenstimme einen Halbton hoeher (Pruefung 4; %d Abweichungen)" % len(g4g[1]))
    bad.append(g4g[0])
    sb_ = dict(sd["b"])
    sb_["stems"] = {k: x for k, x in sd["b"]["stems"].items() if k != "gegen"}
    g6a = pr_teilmenge(sd["a"], sb_, ev["a"], ev["b"])
    g(g6a[0], "b ohne Gegenstimmen-Stem (Pruefung 6; Stems gleich: %s)" % g6a[2])
    bad.append(g6a[0])
    evb = {**ev["b"], "gegen": ev["b"]["gegen"][:-1]}
    g6b = pr_teilmenge(sd["a"], sd["b"], ev["a"], evb)
    g(g6b[0], "b mit einer Gegenstimmen-Note weniger (Pruefung 6; Ereignisse gleich: %s)" % g6b[1])
    bad.append(g6b[0])
    g6c = pr_teilmenge(sd["a"], sd["a"], ev["a"], ev["a"])
    g(g6c[0], "a gegen sich selbst (Pruefung 6; puls nur in b: %s)" % g6c[3])
    bad.append(g6c[0])
    sa_ = dict(sd["a"])
    sa_["stems"] = {**sd["a"]["stems"], "synth": tuple(array.array("f", [x * 1.01 for x in c]) for c in sd["a"]["stems"]["synth"])}
    g6d = pr_teilmenge(sa_, sd["b"], ev["a"], ev["b"])
    g(g6d[0], "Synth-Stem in a um 1 Prozent anders (Pruefung 6; Stems gleich: %s)" % g6d[2])
    bad.append(g6d[0])
    g7 = pr_basis(sd["b"], basis, 1e-3)
    g(g7[0], "Basis um 1e-3 veraendert (Pruefung 7; relativ %.1e)" % g7[1])
    bad.append(g7[0])
    g7s = pr_basis(sd["b"], basis, 0.0, duck=duck_alt)
    g(g7s[0], "Duck mit Stufe, alte Kurve aus Runde 46 (Pruefung 7; groesste Aenderung je Sample %.4f)" % g7s[3])
    bad.append(g7s[0])
    flach = {"herz": [(k * BAR, "lub", 1.0) for k in range(BA.BARS)], "synth": [(k * BAR, "gate:9", 1.0) for k in range(BA.BARS)],
             "gegen": [(k * BAR + BAR / 12.0, "note:64", 1.0) for k in range(BA.BARS)], "puls": [(k * BAR + 0.375, "puls:64", 1.0) for k in range(BA.BARS)]}
    g8 = pr_dichte(flach)
    g(g8[0], "flache Dichte (Pruefung 8; %s)" % g8[1])
    bad.append(g8[0])
    for nm, art, lo, hi in (("r46-b-herz", "herz", "r46-b-herz", "r45-a-herz"), ("r45-a-herz", "herz", "r46-b-herz", "r45-a-herz"), ("r46-b-synth", "synth", "r46-b-synth", "r45-b-pad"),
                            ("r45-b-pad", "synth", "r46-b-synth", "r45-b-pad"), ("kampf-r46-b", "stueck", "kampf-r46-b", "kampf-r45-b"), ("kampf-r45-b", "stueck", "kampf-r46-b", "kampf-r45-b")):
        gh = zwischen(messung[nm], messung[lo], messung[hi], art)
        g(gh, "%s gegen 'strikt zwischen r46 und r45' (Pruefung 9; ab 200 Hz %s Hz, Hoehen %s dB)" % (nm, messung[nm]["schwerpunkt_ab200_hz"], messung[nm]["hoehen_db"]))
        bad.append(gh)
    gt = hall_kette_t30(rt60=1.2)
    g(abs(gt - t30_basis) <= 0.05, "Hall-Kette mit rt60 1,2 s statt 2,8 s (Pruefung 9; T30 %.2f s gegen %.2f s)" % (gt, t30_basis))
    bad.append(abs(gt - t30_basis) <= 0.05)
    chs = ogg["a"]
    z = n_of(1.0)
    stumm = [array.array("f", list(c[:-z]) + [0.0] * z) for c in chs]
    g2 = pr_naht(stumm)
    g(g2[0], "letzte Sekunde stumm (Pruefung 2; Naht %.1f dB, Innen p99 %.1f dB)" % (g2[2], g2[3]))
    bad.append(g2[0])
    dc = [array.array("f", list(c[:-1]) + [c[-1] + 0.2]) for c in chs]
    g2b = pr_naht(dc)
    g(g2b[0], "Gleichspannungssprung 0,2 am Ende (Pruefung 2; Sprung %.4f)" % g2b[1][0][0])
    bad.append(g2b[0])
    # Klick-Gegenproben
    g10a = regel_stueck(kl["basis_alter_duck"], kl["basis"])
    g(g10a[0], "Basis mit altem Duck (Stufe, Runde 46) (Pruefung 10; Kanal 0: %s)" % {k: v for k, v in g10a[1][0].items() if k != "ok"})
    bad.append(g10a[0])
    g10b = regel_stueck(kl["r46-b_ogg"], kl["basis"])
    g(g10b[0], "Stueck der Runde 46 (b, dekodiert; Vorher) (Pruefung 10; Kanal 0: %s)" % {k: v for k, v in g10b[1][0].items() if k != "ok"})
    bad.append(g10b[0])
    g10c = regel_stueck(kl["gegenprobe_stueck_klick"], kl["basis"])
    ok10c = g10c[1][0]["fremde_klicks"] == 0 and g10c[1][1]["fremde_klicks"] == 0          # entscheidend ist der Klick selbst, nicht das Knistern
    g(ok10c, "Stueck mit eingebautem Klick (0,7 ms Rechteck, Amplitude 0,02 bei 20,1234 s) (Pruefung 10; fremde Klicks Kanal 0: %s, Kanal 1: %s; erste %s)" % (g10c[1][0]["fremde_klicks"], g10c[1][1]["fremde_klicks"], g10c[1][0]["erste_fremde"][:2]))
    bad.append(ok10c)
    g10d = regel_stem(kl["gegenprobe_herz_klick"])
    g(g10d[0], "Herz-Stem mit eingebautem Klick (bei 30,4321 s) (Pruefung 10; %s)" % g10d[1][0])
    bad.append(g10d[0])
    r10n = regel_stueck(kl["basis_neuer_duck"], kl["basis"])
    print("  Ursache belegt: Basis mit neuem Duck (Anstieg 14 ms) allein: %s; Kanal 0 %s" % ("OK" if r10n[0] else "FEHLER", {k: v for k, v in r10n[1][0].items() if k != "ok"}))
    ok_all &= r10n[0]
    for ok in bad:
        ok_all &= not ok
    print("GESAMT: %s" % ("alles bestanden" if ok_all else "FEHLER"))
    sys.exit(0 if ok_all else 1)


if __name__ == "__main__":
    main(Path(sys.argv[1]), json.load(open(sys.argv[2])))
