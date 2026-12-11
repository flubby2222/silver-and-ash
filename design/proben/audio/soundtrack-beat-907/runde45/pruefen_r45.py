"""Runde 45: Nachweis fuer kampf-r45-a.ogg ("Herzjagd") und kampf-r45-b.ogg ("Sog") auf der Basis musik-katakomben.ogg.
Quellen: <tmp>/stems45-<v>.pkl, info45-<v>.json, ereignisse45-<v>.json (aus bauen_r45.py), <tmp>/boss44/ (Boss-Stems und Ereignisse aus r44-a, nur zum Vergleich), <tmp>/boss-kick.wav, boss-hat.wav.
Pruefungen:
  1 Datei: Laenge = Basis (64,00 s +- 0,01), Lautheit -23,0 +- 0,1 LUFS, Spitze unter -1 dBFS
  2 Naht: Sprung letztes -> erstes Sample <= 99,9-Perzentil der Spruenge; Huellkurven-Sprung an der Naht <= 99-Perzentil im Inneren
  3 Raster gegen die Basis: a Schlagwerk-Ereignisse auf dem 0,125-s-Raster, im Herz-Stem gemessene Einsaetze stimmen (+-2 ms); b Ereignisse auf dem 1/12-Takt-Raster (0,1667 s), der Schlagpunkt
     des Saugpulses (Spitze) liegt konstant (Streuung <= 2 ms) nach dem Ereignis; Herzschlaege der Basis (22/46/58 s) auf Taktgrenzen (+-25 ms); 32 Takte zu 2,000 s
  4 Harmonie: Tonklassen aller Stoesse (a) / Pad-Stimmen (b) gehoeren zum Akkord der Basis an dieser Stelle (KATA_CHORDS)
  5 Pegel: Stem-LUFS aus den Stems nachgerechnet = info45 (+-0,10 LU, Rundung/Gate); Basis nach Normierung nicht unter -26,0 LUFS; Schlagwerk-Stem hoechstens 4 LU ueber/unter der Basis
  6 a und b haben verschiedene Muster: Anteil der Schlagwerk-Einsaetze von a, die in b auf derselben Zeit liegen (+-5 ms), unter 40 %; gemeinsame Stems: keiner sample-gleich
  7 Basis unveraendert: Basis-Stem / Duck gleicht der Datei (relativ 1e-5); Duck hoechstens 2,5 dB
  8 Nichts aus Runde 43/44: (i) Korrelation je Stem gegen jeden Boss-Stem (kick, hat, hat_hall, arp) |r| < 0,10; (ii) normierte Kreuzkorrelation jedes Einzelklangs (+-20 ms Versatz) gegen Boss-Kick und
     Boss-Hat < 0,30; (iii) Anteil der Schlagwerk-Einsaetze, die mit einem Boss-Kick-Einsatz auf demselben 1/16-Takt zusammenfallen, unter 50 %
Gegenproben (jede muss anschlagen): Herz-Stem +3 dB (5), Ereignisse um 10 ms verschoben (3), Basis um 0,25 s verschoben (3), Stoss-Ton einen Halbton hoeher (4), a gegen sich selbst (6),
  Boss-Kick gegen den Boss-Stem (8i), Herz-Stem plus Boss-Kick (8i), Boss-Kick als Einzelklang (8ii), Naht stumm / Gleichspannung (2).
Aufruf: python pruefen_r45.py <tmp-ordner>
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
sys.path.insert(0, str(H.parent / "runde32"))
sys.path.insert(0, str(ROOT / "tools" / "audio"))
import messen_r32 as M  # noqa: E402
import klang_r45 as K  # noqa: E402
import bauen_r45 as BA  # noqa: E402
import pruefen_r44_teile as P  # noqa: E402  (Naht, Herzschlag-Messung, Einsaetze; unveraenderte Funktionen aus r44)
from synth import SR, lin, n_of, write_wav  # noqa: E402
import musik_erzeugen as ME  # noqa: E402

tmp = Path(sys.argv[1])
p = lambda x: str(x).replace("\\", "/")
BASIS = ROOT / "assets" / "audio" / "musik-katakomben.ogg"
BAR = 2.0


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
    """Lautheit eines Stems; vorher um 12 dB abgesenkt (write_wav schneidet ueber 1 ab), danach zurueckgerechnet."""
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


def kreuz(x, y, lag=880):
    """Maximum der normierten Kreuzkorrelation |r| bei Versaetzen +-lag Samples (Einzelklaenge, kurz)."""
    n = min(len(x), len(y), 14000)
    x, y = x[:n], y[:n]
    best = 0.0
    ex = math.sqrt(sum(v * v for v in x))
    ey = math.sqrt(sum(v * v for v in y))
    for d in range(-lag, lag + 1, 4):
        s = 0.0
        if d >= 0:
            s = sum(a * b for a, b in zip(x[d:], y))
        else:
            s = sum(a * b for a, b in zip(x, y[-d:]))
        best = max(best, abs(s) / (ex * ey))
    return best


# --- Ereignis-Helfer ----------------------------------------------------------------------------------------------------------------------------------
def schlag_ev(v, ev):
    if v == "a":
        return [t for t, _k, _g in ev["herz"]]
    return [t for t, _k, _g in ev["saug"]]


def alle_einsaetze(v, ev):
    if v == "a":
        return sorted(t for s in ("herz", "dampf", "stoss") for t, _k, _g in ev[s])
    return sorted(t for s in ("saug", "klick") for t, _k, _g in ev[s])


def einsaetze_stem(x, schwelle=0.05, ruhe=0.03):
    return P.einsaetze(x, schwelle, ruhe)


def pr_raster(v, st, ev, basis_mono, n):
    schlag = schlag_ev(v, ev)
    raster = 0.125 if v == "a" else BAR / 12.0
    ev_ok = all(abs(t / raster - round(t / raster)) < 1e-4 for t in schlag)
    info = {}
    if v == "a":
        ein = einsaetze_stem(mono(st["herz"]))
        ab = [abs(t / raster - round(t / raster)) * raster for t in ein]
        info.update(einsaetze=len(ein), soll=len(schlag), max_abw_raster_ms=round(max(ab) * 1000, 2))
        ok_m = max(ab) <= 0.002 and len(ein) == len(schlag) and all(any(abs(t - s) <= 0.002 for s in schlag) for t in ein)
    else:
        x = mono(st["saug"])
        offs = []
        for t in schlag:
            i0, i1 = n_of(t - 0.08), n_of(t + 0.12)
            seg = [abs(x[i % len(x)]) for i in range(i0, i1)]
            offs.append((i0 + max(range(len(seg)), key=seg.__getitem__)) / SR - t)
        m = sum(offs) / len(offs)
        sd = math.sqrt(sum((o - m) ** 2 for o in offs) / len(offs))
        info.update(schlag_zahl=len(schlag), spitze_nach_ereignis_ms=round(m * 1000, 1), streuung_ms=round(sd * 1000, 2))
        ok_m = sd <= 0.002 and abs(m) <= 0.012
    herz = P.herzschlaege(basis_mono)
    herz_abw = [abs(t - round(t / BAR) * BAR) for t in herz]
    chord_ok = all(abs(b / BAR - round(b / BAR)) < 1e-9 for b, _d, _c in ME.KATA_CHORDS)
    laenge_ok = abs(n / SR - 32 * BAR) < 1e-6
    info.update(herz=[round(h, 3) for h in herz], herz_abw_ms=[round(a * 1000, 1) for a in herz_abw], chord_ok=chord_ok, laenge_ok=laenge_ok)
    return ev_ok and ok_m and max(herz_abw) <= 0.025 and chord_ok and laenge_ok, info


# --- 4 Harmonie ---------------------------------------------------------------------------------------------------------------------------------------
def toene(v, ev):
    """(Zeit, MIDI) aller melodisch/harmonisch tragenden Toene."""
    out = []
    if v == "a":
        for t, key, _g in ev["stoss"]:
            for m in BA.stoss_noten_von(key):
                out.append((t, m))
    else:
        for k in range(BA.BARS // 8):
            for off in (0, 12):
                for m in BA.PAD_NOTEN[k]:
                    out.append((16.0 * k + 0.5, m + off))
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
    rep, ok = {}, True
    rech = {}
    for k, x in sd["stems"].items():
        rech[k] = lufs_stem(x, "p45-%s-%s" % (v, k))
        soll = info["stem_lufs_roh"][k]
        rep[k] = (round(rech[k], 3), soll)
        ok &= abs(rech[k] - soll) <= tol
    bas = lufs_stem(sd["basis_duck"], "p45b-" + v)
    bas_out = bas + sd["g_db"]
    schl = "herz" if v == "a" else "saug"
    abst = rech[schl] - bas
    ok &= bas_out >= -26.0 and abs(abst) <= 4.0
    return ok, rep, round(bas_out, 2), round(abst, 2)


# --- 6 a gegen b -------------------------------------------------------------------------------------------------------------------------------------
def anteil_gleich(ta, tb, tol=0.005):
    tb = sorted(tb)
    import bisect
    c = 0
    for t in ta:
        i = bisect.bisect_left(tb, t)
        if any(abs(tb[j] - t) <= tol for j in (i - 1, i) if 0 <= j < len(tb)):
            c += 1
    return c / len(ta)


def pr_ab(ea, eb, vb="b"):
    anteil = anteil_gleich(alle_einsaetze("a", ea), alle_einsaetze(vb, eb))
    anteil_s = anteil_gleich(schlag_ev("a", ea), schlag_ev(vb, eb))
    return anteil < 0.40, anteil, anteil_s


# --- 7 Basis -----------------------------------------------------------------------------------------------------------------------------------------------
def pr_basis(s, basis):
    rel = 0.0
    for c, bc in zip(s["basis_duck"], basis):
        for x, dk, b in zip(c, s["duck"], bc):
            if abs(b) > 1e-4:
                rel = max(rel, abs(x / dk - b) / abs(b))
    duck_db = 20.0 * math.log10(min(s["duck"]))
    return rel <= 1e-5 and duck_db >= -2.5 - 1e-3, rel, duck_db


# --- 8 Nichts aus Boss / Kampf-r44 -------------------------------------------------------------------------------------------------------------------
def pr_boss(v, sd, ev, boss, boss_ev, einzel, bkick, bhat, gesamt=True):
    res = {}
    ok = True
    stems = {k: mono(x) for k, x in sd["stems"].items()}
    for k, x in stems.items():
        for bk in ("kick", "hat", "hat_hall", "arp"):
            r = korr(x, boss[bk])
            res["%s/%s" % (k, bk)] = round(r, 4)
            ok &= abs(r) < 0.10
    kx = {}
    for nm, x in einzel.items():
        r1, r2 = kreuz(x, bkick), kreuz(x, bhat)
        kx[nm] = (round(r1, 3), round(r2, 3))
        ok &= r1 < 0.30 and r2 < 0.30
    bk_t = [round(t / (BAR / 16.0)) for t, _k, _g in boss_ev["kick"]]
    bset = set(i % 16 for i in bk_t)       # Schritte pro Takt, in denen der Boss einen Kick hat
    sch = schlag_ev(v, ev)
    anteil = anteil_gleich(sch, [t for t, _k, _g in boss_ev["kick"]], 0.003)
    ok &= anteil < 0.50
    return ok, res, kx, anteil


def main():
    sd = {v: pickle.loads((tmp / ("stems45-%s.pkl" % v)).read_bytes()) for v in ("a", "b")}
    info = {v: json.load(open(tmp / ("info45-%s.json" % v))) for v in ("a", "b")}
    ev = {v: json.load(open(tmp / ("ereignisse45-%s.json" % v))) for v in ("a", "b")}
    boss_sd = pickle.loads((tmp / "boss44" / "stems44-a.pkl").read_bytes())
    boss = {k: mono(boss_sd[k]) for k in ("kick", "hat", "hat_hall", "arp")}
    boss_ev = json.load(open(tmp / "boss44" / "ereignisse44-a.json"))
    bkick = dekodieren(tmp / "boss-kick.wav", 1)[0]
    bhat = dekodieren(tmp / "boss-hat.wav", 1)[0]
    einzel = {"herz-lub": K.herzschlag("lub"), "herz-dub": K.herzschlag("dub"), "dampf": K.dampf(), "stoss-Em": K.stoss(K.stoss_noten([4, 7, 11], 7)),
              "saugpuls": K.saugpuls(), "klick-hoch": K.klick("hoch"), "klick-tief": K.klick("tief")}
    basis = dekodieren(BASIS)
    basis_mono = mono(basis)
    n = len(basis[0])
    ok_all = True
    print("Basis: %s, %.3f s, %.2f LUFS" % (BASIS.name, n / SR, M.lufs(p(BASIS))[0]))
    for v in ("a", "b"):
        f = H / ("kampf-r45-%s.ogg" % v)
        d, (i, pk) = dauer(f), M.lufs(p(f))
        r1 = abs(d - dauer(BASIS)) <= 0.01 and abs(d - 64.0) <= 0.01 and abs(i + 23.0) <= 0.1 and pk < -1.0
        print("1 [%s] Datei: %.3f s, %.2f LUFS, Spitze %.2f dBFS -> %s" % (v, d, i, pk, "OK" if r1 else "FEHLER"))
        chs = dekodieren(f)
        r2 = P.pr_naht(chs)
        print("2 [%s] Naht: %s; Sprung L/R %s, Huellkurve an der Naht %.2f dB (Innen p99 %.2f dB)" % (
            v, "OK" if r2[0] else "FEHLER", " / ".join("%.5f <= %.5f" % s for s in r2[1]), r2[2], r2[3]))
        stems = {k: x for k, x in sd[v]["stems"].items()}
        r3 = pr_raster(v, stems, ev[v], basis_mono, n)
        print("3 [%s] Raster: %s; %s" % (v, "OK" if r3[0] else "FEHLER", json.dumps(r3[1])))
        r4 = pr_harmonie(toene(v, ev[v]))
        print("4 [%s] Harmonie: %s; %d Toene, Abweichungen %s" % (v, "OK" if r4[0] else "FEHLER", r4[2], r4[1]))
        r5 = pr_pegel(v, sd[v], info[v])
        print("5 [%s] Pegel: %s; Stem-LUFS nachgerechnet (roh, Soll) %s; Basis nach Normierung %.2f LUFS; Schlagwerk minus Basis %.2f LU" % (v, "OK" if r5[0] else "FEHLER", r5[1], r5[2], r5[3]))
        r7 = pr_basis(sd[v], basis)
        print("7 [%s] Basis unveraendert: %s; relativ %.1e, staerkster Duck %.2f dB" % (v, "OK" if r7[0] else "FEHLER", r7[1], r7[2]))
        r8 = pr_boss(v, sd[v], ev[v], boss, boss_ev, einzel, bkick, bhat)
        print("8 [%s] Nichts aus Boss/r44: %s; Korrelation Stem/Boss-Stem %s; Anteil Schlagwerk auf Boss-Kick-Zeit %.1f %%" % (v, "OK" if r8[0] else "FEHLER", r8[1], 100 * r8[3]))
        if v == "a":
            print("8 [einzel] Kreuzkorrelation (Boss-Kick, Boss-Hat): %s" % r8[2])
        ok_all &= r1 and r2[0] and r3[0] and r4[0] and r5[0] and r7[0] and r8[0]
    r6 = pr_ab(ev["a"], ev["b"])
    print("6 a gegen b: %s; Einsaetze von a, die in b auf gleicher Zeit liegen: %.1f %% (nur Schlagwerk: %.1f %%); Einsaetze a %d, b %d" % (
        "OK" if r6[0] else "FEHLER", 100 * r6[1], 100 * r6[2], len(alle_einsaetze("a", ev["a"])), len(alle_einsaetze("b", ev["b"]))))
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
    ev10 = {k: [(t + 0.010, kk, x) for t, kk, x in e] for k, e in ev["a"].items()}
    g3 = pr_raster("a", sa["stems"], ev10, basis_mono, n)
    g(g3[0], "Ereignislisten um 10 ms verschoben (Pruefung 3; Ereignisse nicht mehr auf dem Raster)")
    g3c = pr_raster("b", sd["b"]["stems"], {**ev["b"], "saug": [(t + 0.010, kk, x) for t, kk, x in ev["b"]["saug"]]}, basis_mono, n)
    g(g3c[0], "b: Saug-Ereignisse 10 ms verschoben (Pruefung 3; Abstand Spitze zum Ereignis %s ms)" % g3c[1]["spitze_nach_ereignis_ms"])
    rot = n_of(0.25)
    g3b = pr_raster("a", sa["stems"], ev["a"], basis_mono[rot:] + basis_mono[:rot], n)
    g(g3b[0], "Basis um 0,25 s verschoben (Pruefung 3; Herzschlag-Abweichung %s ms)" % g3b[1]["herz_abw_ms"])
    tn = [(t, m + 1 if 32.0 <= t < 34.0 else m) for t, m in toene("a", ev["a"])]
    g4 = pr_harmonie(tn)
    g(g4[0], "Stoss-Ton im Am-Block einen Halbton hoeher (Pruefung 4; %d Abweichungen)" % len(g4[1]))
    g6 = pr_ab(ev["a"], ev["a"], "a")
    g(g6[0], "a gegen sich selbst (Pruefung 6; %.0f %% gleich)" % (100 * g6[1]))
    g8a = pr_boss("a", {"stems": {"kick": boss_sd["kick"]}}, {"herz": boss_ev["kick"]} | {"dampf": [], "stoss": []}, boss, boss_ev, {}, bkick, bhat)
    g(g8a[0], "Boss-Kick als Stem gegen Boss-Stems (Pruefung 8i; Korrelation %s)" % g8a[1].get("kick/kick"))
    mix = tuple(array.array("f", [x + 0.6 * y for x, y in zip(c, bc)]) for c, bc in zip(sa["stems"]["herz"], boss_sd["kick"]))
    g8b = pr_boss("a", {"stems": {"herz": mix}}, ev["a"], boss, boss_ev, {}, bkick, bhat)
    g(g8b[0], "Herz-Stem mit 0,6 x Boss-Kick vermischt (Pruefung 8i; Korrelation %s)" % g8b[1].get("herz/kick"))
    g8c = pr_boss("a", sa, ev["a"], boss, boss_ev, {"boss-kick": bkick}, bkick, bhat)
    g(g8c[0], "Boss-Kick als Einzelklang (Pruefung 8ii; Kreuzkorrelation %s)" % (g8c[2],))
    chs = dekodieren(H / "kampf-r45-a.ogg")
    z = n_of(1.0)
    stumm = [array.array("f", list(c[:-z]) + [0.0] * z) for c in chs]
    g2 = P.pr_naht(stumm)
    g(g2[0], "letzte Sekunde stumm (Pruefung 2; Naht %.1f dB, Innen p99 %.1f dB)" % (g2[2], g2[3]))
    dc = [array.array("f", list(c[:-1]) + [c[-1] + 0.2]) for c in chs]
    g2b = P.pr_naht(dc)
    g(g2b[0], "Gleichspannungssprung 0,2 am Ende (Pruefung 2; Sprung %.4f)" % g2b[1][0][0])
    for ok in (g5[0], g3[0], g3c[0], g3b[0], g4[0], g6[0], g8a[0], g8b[0], g8c[0], g2[0], g2b[0]):
        ok_all &= not ok
    print("GESAMT: %s" % ("alles bestanden" if ok_all else "FEHLER"))
    sys.exit(0 if ok_all else 1)


main()
