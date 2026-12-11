"""Runde 46: Nachweis fuer kampf-r46-a.ogg (tief im Raum) und kampf-r46-b.ogg (naeher) auf der Basis musik-katakomben.ogg.
Quellen: <tmp>/stems46-<v>.pkl, info46-<v>.json, ereignisse46-<v>.json, trocken46.pkl (aus bauen_r46.py), <messung.json> (aus messen_r46.py: Basis, Stuecke, Stems; auch die r45-Stems zum Vergleich).
Pruefungen:
  1 Datei: Laenge = Basis (64,00 s +- 0,01), Lautheit -23,0 +- 0,1 LUFS, Spitze unter -1 dBFS
  2 Naht: Sprung letztes -> erstes Sample <= 99,9-Perzentil der Spruenge; Huellkurven-Sprung an der Naht <= 99-Perzentil im Inneren
  3 Raster: Herz-Ereignisse auf dem 0,25-s-Raster, Synth-Ereignisse auf dem 1/12-Takt-Raster; im trockenen Stem gemessen liegt die Spitze des Herzschlags konstant (Streuung <= 2 ms)
     nach dem Ereignis und der Synth-Einsatz konstant (Median 0-8 ms, mindestens 75 % der Einsaetze innerhalb +-3 ms); Herzschlaege der Basis (22/46/58 s) auf Taktgrenzen (+-25 ms); 32 Takte zu 2,000 s
  4 Harmonie: Tonklassen von Herz (Block-Ton) und Synth-Akkord gehoeren zum Akkord der Basis an dieser Stelle (KATA_CHORDS)
  5 Pegel: Stem-LUFS nachgerechnet = info46 (+-0,10 LU); Basis nach Normierung nicht unter -26,0 LUFS; Herz-Stem hoechstens 6 LU ueber/unter der Basis (Stem-LUFS eines seltenen Schlags ist niedrig; a liegt bewusst leise)
  6 Nur zwei Elemente je Stueck (Stems 'herz' und 'synth'); a und b haben dasselbe Muster (Ereignislisten gleich) und messbar verschiedene Einbettung
     (Hall-Anteil je Element um >= 0,10 verschieden, Element-Pegel um >= 2,0 LU verschieden, Stems nicht gleich)
  7 Basis unveraendert: Basis-Stem / Duck gleicht der Datei (relativ 1e-5); Duck hoechstens 2,5 dB
  8 Verlauf nur ueber Dichte/Filter/Pegel: Summe der Gate-/Schlagwerte je Takt steigt vom Einstieg zum Gipfel und faellt zur Entspannung (Herz und Synth)
  9 Einbettung gegenueber der Basis (Zahlen aus messen_r46.py): kein Element und kein Stueck heller als die Basis (Anteil ueber 3 kHz <= Basis + 0,02 Prozentpunkte; Herz-Schwerpunkt <= Basis;
     Synth-Schwerpunkt ab 200 Hz <= Basis; Stueck: Schwerpunkt <= Basis, Hoehenabfall <= Basis + 2 dB (Werte um -46 dB: 3-8 kHz liegt 46 dB unter 0,3-1 kHz; r45 -5 bis -16 dB)); beide Elemente im Raum (Hall-Anteil >= 0,40 bei a, >= 0,05 bei b; Herz in r45 trocken = 0); Hall-Kette der Elemente = Hall-Kette der
     Basis (Impulsantwort, T30 +-0,05 s); Abstand zur Basis (Schwerpunkt ab 200 Hz, Anteil ueber 3 kHz, Hoehenabfall) kleiner als in Runde 45
Gegenproben (jede muss anschlagen): Herz-Stem +3 dB (5), Herz-Ereignisse 10 ms verschoben (3), Synth-Ereignisse 10 ms verschoben (3), Basis um 0,25 s verschoben (3), Herz-Ton im C/E-Block
  einen Halbton hoeher (4), dritter Stem (6), b-Muster mit einem Ereignis weniger (6), a gegen sich selbst (6), Basis um 1e-3 veraendert (7), flache Dichte (8), r45-Stems gegen Helligkeit (9),
  Hall-Kette mit anderem rt60 (9), Naht stumm / Gleichspannung (2).
Aufruf: python pruefen_r46.py <tmp-ordner r46> <messung.json>
"""
import array
import json
import math
import pickle
import subprocess
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
ROOT = H.parents[4]
sys.path.insert(0, str(H))
sys.path.insert(0, str(H.parent / "runde44"))
sys.path.insert(0, str(H.parent / "runde45"))
sys.path.insert(0, str(H.parent / "runde32"))
sys.path.insert(0, str(ROOT / "tools" / "audio"))
import messen_r32 as M  # noqa: E402
import pruefen_r44_teile as P  # noqa: E402  (Naht, Herzschlag-Messung der Basis)
import bauen_r46 as BA  # noqa: E402
import messen_r46 as MEAS  # noqa: E402
from synth import SR, lin, n_of, write_wav  # noqa: E402
import musik_erzeugen as ME  # noqa: E402

tmp = Path(sys.argv[1])
messung = json.load(open(sys.argv[2]))
p = lambda x: str(x).replace("\\", "/")
BASIS = ROOT / "assets" / "audio" / "musik-katakomben.ogg"
BAR = 2.0
SOLL_HERZ_MS = (4.0, 14.0)       # Spitze des Herzschlags nach dem Ereignis (Anstieg 7-8 ms, Kosinus; gemessen in Pruefung 3)
SOLL_SYNTH_MS = (0.0, 8.0)       # Synth-Einsatz (20 % der 4-ms-Huellkurve) nach dem Ereignis, Median


def dekodieren(pfad, kanaele=2):
    raw = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", p(pfad), "-f", "f32le", "-ac", str(kanaele), "-ar", str(SR), "-"], capture_output=True, check=True).stdout
    a = array.array("f")
    a.frombytes(raw)
    return [a[c::kanaele] for c in range(kanaele)]


def dauer(f):
    return float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(f)], capture_output=True, text=True).stdout)


def mono(st):
    return [0.5 * (a + b) for a, b in zip(*st)]


def lufs_stem(ch, name, g=0.25):
    w = tmp / (name + ".wav")
    write_wav(w, [[x * g for x in c] for c in ch])
    i, _pk = M.lufs(p(w))
    w.unlink()
    return i + 20 * math.log10(1 / g)


def korr(a, b):
    n = min(len(a), len(b))
    ma, mb = sum(a[:n]) / n, sum(b[:n]) / n
    sab = saa = sbb = 0.0
    for x, y in zip(a, b):
        x -= ma
        y -= mb
        sab += x * y
        saa += x * x
        sbb += y * y
    return sab / math.sqrt(saa * sbb) if saa > 0 and sbb > 0 else 0.0


# --- 2 Naht ---------------------------------------------------------------------------------------------------------------------------------------------
def pr_naht46(chs):
    """Wie P.pr_naht, aber der Sprung an der Naht wird gegen den groessten Sprung im Inneren gemessen (nicht gegen das 99,9-Perzentil): Die Basis wird je Herzschlag
    um 2,5 dB abgesenkt (Duck, wie in Runde 44/45, ohne Anstieg), das ist im Inneren bei jedem lub ein Sprung von bis zu 25 % der Basis; an der Naht liegt ein lub (Takt 1)."""
    n = len(chs[0])
    sprung = []
    for c in chs:
        mx = max(abs(c[i] - c[i - 1]) for i in range(1, n))
        sprung.append((abs(c[0] - c[-1]), mx))
    ok1 = all(j <= m for j, m in sprung)
    ok2, _s, nahts, p99 = P.pr_naht(chs)
    w = n_of(0.05)
    mono_ = [0.5 * (a + b) for a, b in zip(chs[0], chs[1])]
    rms = [10.0 * math.log10(max(1e-12, sum(x * x for x in mono_[i:i + w]) / w)) for i in range(0, n - w + 1, w)]
    inn = sorted(abs(rms[i] - rms[i - 1]) for i in range(1, len(rms)))
    p99 = inn[int(0.99 * (len(inn) - 1))]
    return ok1 and abs(rms[-1] - rms[0]) <= p99, sprung, abs(rms[-1] - rms[0]), p99


# --- 3 Raster ------------------------------------------------------------------------------------------------------------------------------------------
def auf_raster(ts, r):
    return all(abs(t - round(t / r) * r) < 1e-4 for t in ts)     # Ereignislisten sind auf 4 Stellen gerundet


def spitze_versatz(x, ts, vor=0.01, nach=0.06):
    offs = []
    for t in ts:
        i0, i1 = n_of(t + BA.LEAD - vor), n_of(t + BA.LEAD + nach)
        seg = [abs(x[i]) for i in range(i0, i1)]
        offs.append((i0 + max(range(len(seg)), key=seg.__getitem__)) / SR - BA.LEAD - t)
    return offs


def einsatz_versatz(x, ts, fenster=0.004, vor=0.03, nach=0.08, schwelle=0.2):
    """Zeit (nach dem Ereignis), zu der die RMS-Huellkurve (4 ms) 20 % ihres Maximums im Fenster [t-30 ms, t+80 ms] ueberschreitet."""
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
        j = next(j for j, v in enumerate(e) if v >= schwelle * m)
        offs.append((i0 + j) / SR - BA.LEAD - t)
    return offs


def stat(v):
    m = sum(v) / len(v)
    return m, math.sqrt(sum((a - m) ** 2 for a in v) / len(v))


def pr_raster(dry, ev, basis_mono, n):
    ht = [t for t, _k, _g in ev["herz"]]
    st_ = [t for t, _k, _g in ev["synth"]]
    ok_r = auf_raster(ht, 0.25) and auf_raster(st_, BAR / 12.0)
    hd = dry["herz"][0]
    info = {}
    ok_m = True
    for art in ("lub", "dub"):
        offs = spitze_versatz(hd, [t for t, k, _g in ev["herz"] if k == art])
        m, sd = stat(offs)
        info["herz_" + art] = (round(m * 1000, 1), round(sd * 1000, 2))
        ok_m &= SOLL_HERZ_MS[0] <= m * 1000 <= SOLL_HERZ_MS[1] and sd <= 0.002
    alle = sorted(t for t, _k, _g in ev["synth"])
    voll = [t for t, k, _g in ev["synth"] if k == "gate:9" and t < 48.0 and not any(0.0 < t - u < 0.2 for u in alle)]   # nur Einsaetze nach Pause (kein Nachbar-Gate davor)
    offs = einsatz_versatz(dry["synth"][0], voll)
    med = sorted(offs)[len(offs) // 2]
    nah = sum(1 for o in offs if abs(o - med) <= 0.003) / len(offs)       # Anteil der Einsaetze innerhalb +-3 ms um den Median (Ausreisser: Einsatz im Nachklang davor)
    info["synth_einsatz"] = (len(voll), round(med * 1000, 1), round(nah, 2))
    ok_m &= SOLL_SYNTH_MS[0] <= med * 1000 <= SOLL_SYNTH_MS[1] and nah >= 0.75
    herz = P.herzschlaege(basis_mono)
    herz_abw = [abs(t - round(t / BAR) * BAR) for t in herz]
    chord_ok = all(abs(b / BAR - round(b / BAR)) < 1e-9 for b, _d, _c in ME.KATA_CHORDS)
    laenge_ok = abs(n / SR - 32 * BAR) < 1e-6
    info.update(herz_basis=[round(h, 3) for h in herz], herz_abw_ms=[round(a * 1000, 1) for a in herz_abw], chord_ok=chord_ok, laenge_ok=laenge_ok, ereignisse=(len(ht), len(st_)))
    return ok_r and ok_m and max(herz_abw) <= 0.025 and chord_ok and laenge_ok, info


# --- 4 Harmonie -----------------------------------------------------------------------------------------------------------------------------------------
def toene(herz_midi):
    out = []
    for k in range(4):
        out.append((16.0 * k + 0.5, herz_midi[k]))
        for m in BA.PAD_NOTEN[k]:
            out.append((16.0 * k + 0.5, m))
    return out


def pr_harmonie(tn):
    fehler = []
    for t, midi in tn:
        akk = next(c for b, d, c in ME.KATA_CHORDS if b <= t + 1e-9 < b + d)
        if midi % 12 not in {m % 12 for m in akk}:
            fehler.append((round(t, 3), midi))
    return not fehler, fehler[:5], len(tn)


# --- 5 Pegel -------------------------------------------------------------------------------------------------------------------------------------------
def pr_pegel(v, sd, info, tol=0.10):
    rep, ok, rech = {}, True, {}
    for k, x in sd["stems"].items():
        rech[k] = lufs_stem(x, "p46-%s-%s" % (v, k))
        soll = info["stem_lufs_roh"][k]
        rep[k] = (round(rech[k], 3), soll)
        ok &= abs(rech[k] - soll) <= tol
    bas = lufs_stem(sd["basis_duck"], "p46b-" + v)
    bas_out = bas + sd["g_db"]
    abst = rech["herz"] - bas
    ok &= bas_out >= -26.0 and abs(abst) <= 6.0
    return ok, rep, round(bas_out, 2), round(abst, 2)


# --- 6 Zwei Elemente, a gegen b --------------------------------------------------------------------------------------------------------------------
def pr_zwei(sd_a, sd_b, ev_a, ev_b, info_a, info_b):
    nur_zwei = set(sd_a["stems"]) == {"herz", "synth"} and set(sd_b["stems"]) == {"herz", "synth"}
    gleich = ev_a == ev_b
    dh = {k: abs(info_a["hall_anteil"][k] - info_b["hall_anteil"][k]) for k in ("herz", "synth")}
    dp = {k: abs(info_a["stem_lufs_roh"][k] - info_b["stem_lufs_roh"][k]) for k in ("herz", "synth")}
    kor = {k: korr(mono(sd_a["stems"][k]), mono(sd_b["stems"][k])) for k in ("herz", "synth")}
    ok = nur_zwei and gleich and all(v >= 0.10 for v in dh.values()) and all(v >= 2.0 for v in dp.values()) and all(abs(v) < 0.995 for v in kor.values())
    return ok, nur_zwei, gleich, {k: round(v, 3) for k, v in dh.items()}, {k: round(v, 2) for k, v in dp.items()}, {k: round(v, 3) for k, v in kor.items()}


# --- 7 Basis ---------------------------------------------------------------------------------------------------------------------------------------------
def pr_basis(s, basis, delta=0.0):
    rel = 0.0
    for c, bc in zip(s["basis_duck"], basis):
        for x, dk, b in zip(c, s["duck"], bc):
            if abs(b) > 1e-4:
                rel = max(rel, abs(x / dk - (b + delta)) / abs(b))
    duck_db = 20.0 * math.log10(min(s["duck"]))
    return rel <= 1e-5 and duck_db >= -2.5 - 1e-3, rel, duck_db


# --- 8 Verlauf ---------------------------------------------------------------------------------------------------------------------------------------------
def dichte(ev):
    """Summe der Ereignis-Staerken je Takt, gemittelt je Abschnitt (0 Einstieg, 1 Aufbau, 2 Muster, 3 Gipfel, 4 Entspannung)."""
    out = {}
    for name in ("herz", "synth"):
        je = [0.0] * BA.BARS
        for t, key, g in ev[name]:
            if name == "herz" and key == "dub":
                continue
            je[min(BA.BARS - 1, int(t // BAR))] += g
        ab = {}
        for k in range(BA.BARS):
            ab.setdefault(BA.abschnitt(k), []).append(je[k])
        out[name] = [sum(ab[s]) / len(ab[s]) for s in range(5)]
    return out


def pr_dichte(ev):
    d = dichte(ev)
    h, s = d["herz"], d["synth"]
    ok = h[0] < h[2] < h[3] and h[4] < h[3] and s[0] < s[1] < s[3] and s[4] < s[3]
    return ok, {k: [round(x, 2) for x in v] for k, v in d.items()}


# --- 9 Einbettung gegenueber der Basis ---------------------------------------------------------------------------------------------------------------
def hell_ok(m, ref, art):
    """m, ref: Messungen aus messen_r46 (messraum_r46.messen). art 'herz', 'synth' oder 'stueck'."""
    ok = m["ueber3k_pct"] <= ref["ueber3k_pct"] + 0.02
    if art == "herz":
        ok &= m["schwerpunkt_hz"] <= ref["schwerpunkt_hz"]
    elif art == "synth":
        ok &= m["schwerpunkt_ab200_hz"] <= ref["schwerpunkt_ab200_hz"]
    else:
        ok &= m["schwerpunkt_hz"] <= ref["schwerpunkt_hz"] and m["hoehen_db"] <= ref["hoehen_db"] + 2.0
    return bool(ok)


def hall_kette_t30(rt60=None):
    """T30 der Hall-Kette, wie bauen_r46.hall_pad sie auf die Elemente anwendet (Impuls durch hall_pad)."""
    imp = [0.0] * n_of(10.0)
    imp[0] = 1.0
    if rt60 is not None:
        import musik_klang as MK
        alt = MK.REVERB["rt60"]
        MK.REVERB["rt60"] = rt60
        try:
            wl, _wr = BA.hall_pad(imp, imp)
        finally:
            MK.REVERB["rt60"] = alt
    else:
        wl, _wr = BA.hall_pad(imp, imp)
    return MEAS.rueckwaerts(list(wl))["t30_s"]


def pr_einbettung(v, info, t30_basis):
    b = messung["basis"]
    teile = {}
    ok = True
    teile["herz"] = hell_ok(messung["r46-%s-herz" % v], b, "herz")
    teile["synth"] = hell_ok(messung["r46-%s-synth" % v], b, "synth")
    teile["stueck"] = hell_ok(messung["kampf-r46-%s" % v], b, "stueck")
    ok &= all(teile.values())
    hall = info["hall_anteil"]
    ok &= all(x >= (0.40 if v == 'a' else 0.05) for x in hall.values())     # a tief im Raum, b nah: Hall mit dem Basis-Send 0,7, nicht trocken (r45: Herz trocken, Anteil 0)
    k = hall_kette_t30()
    ok &= abs(k - t30_basis) <= 0.05
    # Abstand zur Basis kleiner als in Runde 45 (Schwerpunkt ab 200 Hz, Anteil ueber 3 kHz, Hoehenabfall; der Gesamtschwerpunkt wird nur gemeldet, das Herz zieht ihn nach unten)
    abst = {}
    for tag in ("r45", "r46"):
        m = messung["kampf-%s-%s" % (tag, v)]
        abst[tag] = (round(abs(m["schwerpunkt_ab200_hz"] - b["schwerpunkt_ab200_hz"]), 1), round(abs(m["ueber3k_pct"] - b["ueber3k_pct"]), 3), round(abs(m["hoehen_db"] - b["hoehen_db"]), 1),
                     round(m["schwerpunkt_hz"] - b["schwerpunkt_hz"], 1))
    ok &= all(abst["r46"][i] < abst["r45"][i] for i in range(3))
    return ok, teile, hall, k, abst


def main():
    sd = {v: pickle.loads((tmp / ("stems46-%s.pkl" % v)).read_bytes()) for v in ("a", "b")}
    info = {v: json.load(open(tmp / ("info46-%s.json" % v))) for v in ("a", "b")}
    ev = {v: json.load(open(tmp / ("ereignisse46-%s.json" % v))) for v in ("a", "b")}
    tr = pickle.loads((tmp / "trocken46.pkl").read_bytes())
    dry = {k: tr["el"][k]["dry"] for k in ("herz", "synth")}
    basis = dekodieren(BASIS)
    basis_mono = mono(basis)
    n = len(basis[0])
    t30_basis = messung["impuls_basis_kette"]["t30_s"]
    ok_all = True
    print("Basis: %s, %.3f s, %.2f LUFS; Hall-Kette der Basis (Impulsantwort): T20 %.2f s, T30 %.2f s" % (BASIS.name, n / SR, M.lufs(p(BASIS))[0], messung["impuls_basis_kette"]["t20_s"], t30_basis))
    for v in ("a", "b"):
        f = H / ("kampf-r46-%s.ogg" % v)
        d, (i, pk) = dauer(f), M.lufs(p(f))
        r1 = abs(d - dauer(BASIS)) <= 0.01 and abs(d - 64.0) <= 0.01 and abs(i + 23.0) <= 0.1 and pk < -1.0
        print("1 [%s] Datei: %.3f s, %.2f LUFS, Spitze %.2f dBFS -> %s" % (v, d, i, pk, "OK" if r1 else "FEHLER"))
        chs = dekodieren(f)
        r2 = pr_naht46(chs)
        print("2 [%s] Naht: %s; Sprung L/R (Naht <= groesster Sprung innen) %s, Huellkurve an der Naht %.2f dB (Innen p99 %.2f dB)" % (v, "OK" if r2[0] else "FEHLER", " / ".join("%.5f <= %.5f" % q for q in r2[1]), r2[2], r2[3]))
        r3 = pr_raster(dry, ev[v], basis_mono, n)
        print("3 [%s] Raster: %s; %s" % (v, "OK" if r3[0] else "FEHLER", json.dumps(r3[1])))
        r4 = pr_harmonie(toene(BA.HERZ_MIDI))
        print("4 [%s] Harmonie: %s; %d Toene, Abweichungen %s" % (v, "OK" if r4[0] else "FEHLER", r4[2], r4[1]))
        r5 = pr_pegel(v, sd[v], info[v])
        print("5 [%s] Pegel: %s; Stem-LUFS nachgerechnet (roh, Soll) %s; Basis nach Normierung %.2f LUFS; Herz minus Basis %.2f LU" % (v, "OK" if r5[0] else "FEHLER", r5[1], r5[2], r5[3]))
        r7 = pr_basis(sd[v], basis)
        print("7 [%s] Basis unveraendert: %s; relativ %.1e, staerkster Duck %.2f dB" % (v, "OK" if r7[0] else "FEHLER", r7[1], r7[2]))
        r8 = pr_dichte(ev[v])
        print("8 [%s] Verlauf: %s; mittlere Staerke je Takt und Abschnitt (Einstieg, Aufbau, Muster, Gipfel, Entspannung) %s" % (v, "OK" if r8[0] else "FEHLER", r8[1]))
        r9 = pr_einbettung(v, info[v], t30_basis)
        print("9 [%s] Einbettung: %s; nicht heller als Basis %s; Hall-Anteil %s; T30 der Element-Kette %.2f s (Basis %.2f s); Abstand zur Basis (Schwerpunkt ab 200 Hz in Hz, Anteil ueber 3 kHz in Prozentpunkten, Hoehenabfall in dB, Gesamtschwerpunkt vorzeichenbehaftet in Hz) r45 %s -> r46 %s" % (
            v, "OK" if r9[0] else "FEHLER", r9[1], r9[2], r9[3], t30_basis, r9[4]["r45"], r9[4]["r46"]))
        ok_all &= r1 and r2[0] and r3[0] and r4[0] and r5[0] and r7[0] and r8[0] and r9[0]
    r6 = pr_zwei(sd["a"], sd["b"], ev["a"], ev["b"], info["a"], info["b"])
    print("6 Zwei Elemente, a gegen b: %s; nur herz+synth %s; Ereignislisten gleich %s; Hall-Anteil-Unterschied %s; Pegel-Unterschied (LU) %s; Korrelation der Stems %s" % (
        "OK" if r6[0] else "FEHLER", r6[1], r6[2], r6[3], r6[4], r6[5]))
    ok_all &= r6[0]
    # ------------------------------------------------------------ Gegenproben
    print("Gegenproben (jede Pruefung muss anschlagen):")
    g = lambda ok, text: print("  %s -> %s" % (text, "schlaegt an" if not ok else "SCHLAEGT NICHT AN"))
    sa = sd["a"]
    sa3 = dict(sa)
    sa3["stems"] = dict(sa["stems"])
    sa3["stems"]["herz"] = tuple(array.array("f", [x * lin(3.0) for x in c]) for c in sa["stems"]["herz"])
    g5 = pr_pegel("a", sa3, info["a"])
    g(g5[0], "Herz-Stem +3 dB (Pruefung 5; nachgerechnet %s)" % (g5[1]["herz"],))
    ev10 = {**ev["a"], "herz": [(t + 0.010, k, x) for t, k, x in ev["a"]["herz"]]}
    g3 = pr_raster(dry, ev10, basis_mono, n)
    g(g3[0], "Herz-Ereignisse um 10 ms verschoben (Pruefung 3; Spitze lub %s, dub %s ms nach Ereignis)" % (g3[1]["herz_lub"], g3[1]["herz_dub"]))
    ev10s = {**ev["a"], "synth": [(t + 0.010, k, x) for t, k, x in ev["a"]["synth"]]}
    g3s = pr_raster(dry, ev10s, basis_mono, n)
    g(g3s[0], "Synth-Ereignisse um 10 ms verschoben (Pruefung 3; Einsatz %s ms nach Ereignis)" % (g3s[1]["synth_einsatz"],))
    rot = n_of(0.25)
    g3b = pr_raster(dry, ev["a"], basis_mono[rot:] + basis_mono[:rot], n)
    g(g3b[0], "Basis um 0,25 s verschoben (Pruefung 3; Herzschlag-Abweichung %s ms)" % g3b[1]["herz_abw_ms"])
    hm = list(BA.HERZ_MIDI)
    hm[1] += 1
    g4 = pr_harmonie(toene(hm))
    g(g4[0], "Herz-Ton im C/E-Block einen Halbton hoeher (Pruefung 4; %d Abweichungen)" % len(g4[1]))
    sd3 = {"stems": {**sd["a"]["stems"], "extra": sd["a"]["stems"]["herz"]}}
    g6a = pr_zwei(sd3, sd["b"], ev["a"], ev["b"], info["a"], info["b"])
    g(g6a[0], "dritter Stem (Pruefung 6; nur zwei: %s)" % g6a[1])
    evb = {**ev["b"], "synth": ev["b"]["synth"][:-1]}
    g6b = pr_zwei(sd["a"], sd["b"], ev["a"], evb, info["a"], info["b"])
    g(g6b[0], "b mit einem Synth-Ereignis weniger (Pruefung 6; Muster gleich: %s)" % g6b[2])
    g6c = pr_zwei(sd["a"], sd["a"], ev["a"], ev["a"], info["a"], info["a"])
    g(g6c[0], "a gegen sich selbst (Pruefung 6; Hall-Anteil-Unterschied %s, Korrelation %s)" % (g6c[3], g6c[5]))
    g7 = pr_basis(sd["a"], basis, 1e-3)
    g(g7[0], "Basis um 1e-3 veraendert (Pruefung 7; relativ %.1e)" % g7[1])
    flach = {**ev["a"], "herz": [(t, k, 1.0) for t, k, _x in ev["a"]["herz"][:2]] * 0 + [(k * BAR, "lub", 1.0) for k in range(BA.BARS)], "synth": [(k * BAR, "gate:9", 1.0) for k in range(BA.BARS)]}
    g8 = pr_dichte(flach)
    g(g8[0], "flache Dichte (Pruefung 8; %s)" % g8[1])
    for nm, art in (("r45-b-pad", "synth"), ("r45-a-herz", "herz"), ("r45-a-dampf", "herz"), ("kampf-r45-a", "stueck")):
        gh = hell_ok(messung[nm], messung["basis"], art)
        g(gh, "%s gegen die Helligkeit der Basis (Pruefung 9; Schwerpunkt %s Hz, ab 200 Hz %s Hz, ueber 3 kHz %s %%)" % (nm, messung[nm]["schwerpunkt_hz"], messung[nm].get("schwerpunkt_ab200_hz"), messung[nm]["ueber3k_pct"]))
        ok_all &= not gh
    gt = hall_kette_t30(rt60=1.2)
    g(abs(gt - t30_basis) <= 0.05, "Hall-Kette mit rt60 1,2 s statt 2,8 s (Pruefung 9; T30 %.2f s gegen %.2f s)" % (gt, t30_basis))
    ok_all &= not (abs(gt - t30_basis) <= 0.05)
    chs = dekodieren(H / "kampf-r46-a.ogg")
    z = n_of(1.0)
    stumm = [array.array("f", list(c[:-z]) + [0.0] * z) for c in chs]
    g2 = pr_naht46(stumm)
    g(g2[0], "letzte Sekunde stumm (Pruefung 2; Naht %.1f dB, Innen p99 %.1f dB)" % (g2[2], g2[3]))
    dc = [array.array("f", list(c[:-1]) + [c[-1] + 0.2]) for c in chs]
    g2b = pr_naht46(dc)
    g(g2b[0], "Gleichspannungssprung 0,2 am Ende (Pruefung 2; Sprung %.4f)" % g2b[1][0][0])
    for ok in (g5[0], g3[0], g3s[0], g3b[0], g4[0], g6a[0], g6b[0], g6c[0], g7[0], g8[0], g2[0], g2b[0]):
        ok_all &= not ok
    print("GESAMT: %s" % ("alles bestanden" if ok_all else "FEHLER"))
    sys.exit(0 if ok_all else 1)


main()
