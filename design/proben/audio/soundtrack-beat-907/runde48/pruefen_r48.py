"""Runde 48: Nachweis fuer kampf-r48-a.ogg und kampf-r48-b.ogg auf der Basis musik-katakomben.ogg. Setzt auf pruefen_r47.py auf (gleiche Pruefungen 1-5, 7-10, gleiche Grenzen, NICHT gelockert).
Quellen: <tmp>/stems48-<v>.pkl, info48-<v>.json, ereignisse48-<v>.json, gegen48.pkl, trocken47.pkl, <messung48.json> (messen_r48.py), die OGG-Dateien in diesem Ordner.
Neu gegenueber r47:
  6' Dichte-Vergleich: Summe der mittleren Staerke je Takt (Dichte, wie Runde 47) r46-b <= r48-a, r48-b <= r47-a, in Steigerung und Gipfel strikt dazwischen; b im Gipfel-Anlauf (Takt 21-24) nicht dichter als a
  11 Kette ohne Begrenzen: Spitze am Eingang der PS1-Kette (roh mal Vorverstaerkung) <= 0,5 fuer jeden Stem (Ursache des Knisterns in r47: Spitze 1,5 wurde begrenzt)
Klickregeln (10) unveraendert: Stems keine Klickstelle; Stueck vor Ogg und dekodierte Ogg je Kanal: keine fremde Klickstelle, groesste Klickzahl <= 1,25 x Basis, Knistern je s <= Basis + 0,15.
Gegenproben (jede muss anschlagen): Herz +3 dB (5), Herz 10 ms verschoben (3), Gegenstimme auf Stellen der Hauptstimme (3), Basis 0,25 s verschoben (3), Herz-Halbton (4), Gegenstimme falsch (4), Basis 1e-3 (7),
  Duck mit Stufe (7), flache Dichte (8), r46-Elemente gegen Helligkeit (9), Hall-Kette mit anderem rt60 (9), Naht stumm / Gleichspannung (2), Basis mit altem Duck, r46-b, r47-a (Vorher: Knistern ueber Grenze), Stueck mit Klick,
  Herz-Stem mit Klick (10), r47-Synth ohne Vorverstaerkung (11), a ohne Dichteunterschied zu r47 (6').
Aufruf: python pruefen_r48.py <tmp-ordner r48> <messung48.json>
"""
import array
import json
import pickle
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
sys.path.insert(0, str(H.parent / "runde47"))
sys.path.insert(0, str(H.parent / "runde46"))
sys.path.insert(0, str(H.parent / "runde45"))
sys.path.insert(0, str(H.parent / "runde44"))
sys.path.insert(0, str(H.parent))
import pruefen_r47 as Q  # noqa: E402
import bauen_r47 as R  # noqa: E402
import bauen_r46 as B46  # noqa: E402
import bauen_r48 as B48  # noqa: E402
from synth import SR, lin, n_of  # noqa: E402

BA, M, KL, BAR = Q.BA, Q.M, Q.KL, Q.BAR


def abschnitt_summe(ev):
    d = Q.dichte(ev)
    return d["summe"], d


def pr_dichte_vergleich(ev46, ev47, ev_a, ev_b):
    s46, _ = abschnitt_summe(ev46)
    s47, _ = abschnitt_summe(ev47)
    sa, da = abschnitt_summe(ev_a)
    sb, db = abschnitt_summe(ev_b)
    ok = all(s46[i] <= sa[i] <= s47[i] + 1e-9 and s46[i] <= sb[i] <= s47[i] + 1e-9 for i in range(6))
    ok &= all(s46[i] < sa[i] < s47[i] for i in (3, 4)) and all(s46[i] < sb[i] < s47[i] for i in (3, 4))
    ok &= sb[3] <= sa[3] + 1e-9 and max(sb) <= max(sa) + 1e-9
    r = lambda v: [round(x, 2) for x in v]
    return ok, dict(r46_b=r(s46), r47_a=r(s47), r48_a=r(sa), r48_b=r(sb)), dict(a=da, b=db)


def pr_kette(info):
    vv = info["vorverstaerkung"]
    eing = {k: round(x["pk_roh"] * x["vor"], 4) for k, x in vv.items()}
    return all(x <= 0.5 + 1e-6 for x in eing.values()), eing


def hall_anteil_d(d, w):
    pd = sum(x * x for c in d for x in c) * BA.EIN["dry_g"] ** 2
    pw = sum((BA.EIN["wet_g"] * x) ** 2 for c in w for x in c)
    return pw / (pd + pw)


def main(tmp, messung):
    sd = {v: pickle.loads((tmp / ("stems48-%s.pkl" % v)).read_bytes()) for v in ("a", "b")}
    info = {v: json.load(open(tmp / ("info48-%s.json" % v))) for v in ("a", "b")}
    ev = {v: json.load(open(tmp / ("ereignisse48-%s.json" % v))) for v in ("a", "b")}
    tr = pickle.loads((tmp / "trocken47.pkl").read_bytes())
    hall = pickle.loads((tmp / "gegen48.pkl").read_bytes())
    dry = {v: {"herz": tr["el"]["herz"]["dry"], "synth": tr["el"]["synth"]["dry"] if v == "a" else hall["synth_b"][0], "gegen": hall["gegen_" + v][0]} for v in ("a", "b")}
    wet = {v: {"herz": tr["el"]["herz"]["wet"], "synth": tr["el"]["synth"]["wet"] if v == "a" else hall["synth_b"][1], "gegen": hall["gegen_" + v][1]} for v in ("a", "b")}
    basis = Q.dekodieren(Q.BASIS)
    basis_mono = Q.mono(basis)
    n = len(basis[0])
    t30_basis = messung["impuls_basis_kette"]["t30_s"]
    ok_all = True
    print("Basis: %s, %.3f s, %.2f LUFS; Hall-Kette der Basis (Impulsantwort): T30 %.2f s" % (Q.BASIS.name, n / SR, M.lufs(Q.p(Q.BASIS))[0], t30_basis))
    ogg = {v: Q.dekodieren(H / ("kampf-r48-%s.ogg" % v)) for v in ("a", "b")}
    r46b = Q.dekodieren(H.parent / "runde46" / "kampf-r46-b.ogg")
    r47a = Q.dekodieren(H.parent / "runde47" / "kampf-r47-a.ogg")
    duck_alt = Q.R44.duck_kurve([(t, k, g) for t, k, g in ev["a"]["herz"] if k == "lub"])
    basis_alt = [array.array("f", [x * d for x, d in zip(c, duck_alt)]) for c in basis]
    obj = {"basis": basis, "basis_alter_duck": basis_alt, "r46-b_ogg": r46b, "r47-a_ogg": r47a}
    for v in ("a", "b"):
        obj["stueck_%s" % v] = sd[v]["stueck"]
        obj["ogg_%s" % v] = ogg[v]
        for k, st in sd[v]["stems"].items():
            obj["stem_%s_%s" % (v, k)] = [array.array("f", [x * c for x, c in zip(ch, sd[v]["kurve"])]) for ch in st]
    obj["gegenprobe_stueck_klick"] = Q.klick_pulse(sd["b"]["stueck"])
    obj["gegenprobe_herz_klick"] = Q.klick_pulse(obj["stem_b_herz"], t=30.4321, amp=0.003)
    print("Klick-Messung: %d Kanaele ..." % sum(len(x) for x in obj.values()), flush=True)
    kl = Q.kl_messen(obj)
    json.dump({k: [{kk: vv for kk, vv in r.items() if kk not in ("knisterstellen",)} for r in v] for k, v in kl.items()}, open(tmp / "klick48.json", "w"), indent=1)
    for v in ("a", "b"):
        f = H / ("kampf-r48-%s.ogg" % v)
        d, (i, pk) = Q.dauer(f), M.lufs(Q.p(f))
        r1 = abs(d - Q.dauer(Q.BASIS)) <= 0.01 and abs(d - 64.0) <= 0.01 and abs(i + 23.0) <= 0.1 and pk < -1.0
        print("1 [%s] Datei: %.3f s, %.2f LUFS, Spitze %.2f dBFS -> %s" % (v, d, i, pk, "OK" if r1 else "FEHLER"))
        r2 = Q.pr_naht(ogg[v])
        print("2 [%s] Naht: %s; Sprung L/R %s, Huellkurve %.2f dB (Innen p99 %.2f dB)" % (v, "OK" if r2[0] else "FEHLER", " / ".join("%.5f <= %.5f" % q for q in r2[1]), r2[2], r2[3]))
        r3 = Q.pr_raster(dry[v], ev[v], basis_mono, n)
        print("3 [%s] Raster: %s; %s" % (v, "OK" if r3[0] else "FEHLER", json.dumps(r3[1])))
        r4 = Q.pr_harmonie(Q.toene(ev[v], BA.HERZ_MIDI))
        print("4 [%s] Harmonie: %s; %d Toene, Abweichungen %s" % (v, "OK" if r4[0] else "FEHLER", r4[2], r4[1]))
        r5 = Q.pr_pegel(v, sd[v], info[v], tmp)
        print("5 [%s] Pegel: %s; Stem-LUFS nachgerechnet (roh, Soll) %s; Basis nach Normierung %.2f LUFS; Herz minus Basis %.2f LU" % (v, "OK" if r5[0] else "FEHLER", r5[1], r5[2], r5[3]))
        r7 = Q.pr_basis(sd[v], basis)
        print("7 [%s] Basis unveraendert, Duck mit Anstieg: %s; relativ %.1e, staerkster Duck %.2f dB, groesste Aenderung je Sample %.5f" % (v, "OK" if r7[0] else "FEHLER", r7[1], r7[2], r7[3]))
        r8 = Q.pr_dichte(ev[v])
        print("8 [%s] Verlauf: %s; Staerke je Takt und Abschnitt %s; Pegelkurve %s dB je 10 ms" % (v, "OK" if r8[0] else "FEHLER", r8[1], r8[2]))
        m = messung
        teile = dict(herz=Q.zwischen(m["r48-%s-herz" % v], m["r46-%s-herz" % v], m["r45-a-herz"], "herz"), synth=Q.zwischen(m["r48-%s-synth" % v], m["r46-%s-synth" % v], m["r45-b-pad"], "synth"),
                     stueck=Q.zwischen(m["kampf-r48-%s" % v], m["kampf-r46-b"], m["kampf-r45-b"], "stueck"))
        hall_a = {k: round(hall_anteil_d(dry[v][k], wet[v][k]), 3) for k in ("herz", "synth", "gegen")}
        t30 = Q.hall_kette_t30()
        r9 = all(teile.values()) and all(x >= 0.05 for x in hall_a.values()) and abs(t30 - t30_basis) <= 0.05
        print("9 [%s] Helligkeit: %s; zwischen r46 und r45 %s; Hall-Anteil %s; T30 Element-Kette %.2f s (Basis %.2f s)" % (v, "OK" if r9 else "FEHLER", teile, hall_a, t30, t30_basis))
        r10a = Q.regel_stem([x for k in sd[v]["stems"] for x in kl["stem_%s_%s" % (v, k)]])
        r10b = Q.regel_stueck(kl["stueck_%s" % v], kl["basis"])
        r10c = Q.regel_stueck(kl["ogg_%s" % v], kl["basis"])
        print("10 [%s] Klicks Elemente: %s; %s" % (v, "OK" if r10a[0] else "FEHLER", r10a[1]))
        print("10 [%s] Klicks Stueck vor Ogg: %s; %s" % (v, "OK" if r10b[0] else "FEHLER", r10b[1]))
        print("10 [%s] Klicks dekodierte Ogg: %s; %s" % (v, "OK" if r10c[0] else "FEHLER", r10c[1]))
        r11 = pr_kette(info[v])
        print("11 [%s] Kette ohne Begrenzen (Spitze am Eingang je Stem <= 0,5): %s; %s" % (v, "OK" if r11[0] else "FEHLER", r11[1]))
        ok_all &= bool(r1 and r2[0] and r3[0] and r4[0] and r5[0] and r7[0] and r8[0] and r9 and r10a[0] and r10b[0] and r10c[0] and r11[0])
    ev46 = B46.ereignisse()
    ev47 = {k: x for k, x in R.ereignisse().items() if k != "puls"}
    evs = {v: {k: [tuple(e) for e in x] for k, x in ev[v].items()} for v in ("a", "b")}
    r6 = pr_dichte_vergleich(ev46, ev47, evs["a"], evs["b"])
    print("6' Dichte (Summe der mittleren Staerke je Takt, Abschnitte Einstieg/Aufbau/Muster/Steigerung/Gipfel/Entspannung): %s; %s" % ("OK" if r6[0] else "FEHLER", json.dumps(r6[1])))
    print("   je Element a: %s" % json.dumps({k: [round(x, 2) for x in v] for k, v in r6[2]["a"].items()}))
    print("   je Element b: %s" % json.dumps({k: [round(x, 2) for x in v] for k, v in r6[2]["b"].items()}))
    ok_all &= r6[0]
    print("Gegenproben (jede Pruefung muss anschlagen):")
    g = lambda ok, text: print("  %s -> %s" % (text, "schlaegt an" if not ok else "SCHLAEGT NICHT AN"))
    bad = []
    sb = dict(sd["b"])
    sb["stems"] = dict(sd["b"]["stems"])
    sb["stems"]["herz"] = tuple(array.array("f", [x * lin(3.0) for x in c]) for c in sd["b"]["stems"]["herz"])
    g5 = Q.pr_pegel("b", sb, info["b"], tmp)
    g(g5[0], "Herz-Stem +3 dB (5; nachgerechnet %s)" % (g5[1]["herz"],))
    bad.append(g5[0])
    ev10 = {**ev["b"], "herz": [(t + 0.010, k, x) for t, k, x in ev["b"]["herz"]]}
    g3 = Q.pr_raster(dry["b"], ev10, basis_mono, n)
    g(g3[0], "Herz-Ereignisse um 10 ms verschoben (3; Spitze lub %s, dub %s ms)" % (g3[1]["herz_lub"], g3[1]["herz_dub"]))
    bad.append(g3[0])
    evg = {**ev["b"], "gegen": [(t + BAR / 12.0 * 2, k, x) for t, k, x in ev["b"]["gegen"]]}
    g3q = Q.pr_raster(dry["b"], evg, basis_mono, n)
    g(g3q[0], "Gegenstimme auf die Stellen der Hauptstimme gelegt (3; in Pausen: %s)" % g3q[1]["gegen_in_pausen_der_hauptstimme"])
    bad.append(g3q[0])
    rot = n_of(0.25)
    g3b = Q.pr_raster(dry["b"], ev["b"], basis_mono[rot:] + basis_mono[:rot], n)
    g(g3b[0], "Basis um 0,25 s verschoben (3; Abweichung %s ms)" % g3b[1]["herz_abw_ms"])
    bad.append(g3b[0])
    hm = list(BA.HERZ_MIDI)
    hm[1] += 1
    g4 = Q.pr_harmonie(Q.toene(ev["b"], hm))
    g(g4[0], "Herz-Ton im C/E-Block einen Halbton hoeher (4; %d Abweichungen)" % len(g4[1]))
    bad.append(g4[0])
    evf = {**ev["b"], "gegen": [(t, "note:%d" % (int(k.split(":")[1]) + 1), x) for t, k, x in ev["b"]["gegen"]]}
    g4g = Q.pr_harmonie(Q.toene(evf, BA.HERZ_MIDI))
    g(g4g[0], "Gegenstimme einen Halbton hoeher (4; %d Abweichungen)" % len(g4g[1]))
    bad.append(g4g[0])
    g7 = Q.pr_basis(sd["b"], basis, 1e-3)
    g(g7[0], "Basis um 1e-3 veraendert (7; relativ %.1e)" % g7[1])
    bad.append(g7[0])
    g7s = Q.pr_basis(sd["b"], basis, 0.0, duck=duck_alt)
    g(g7s[0], "Duck mit Stufe (alte Kurve aus Runde 46) (7; groesste Aenderung je Sample %.4f)" % g7s[3])
    bad.append(g7s[0])
    flach = {"herz": [(k * BAR, "lub", 1.0) for k in range(BA.BARS)], "synth": [(k * BAR, "gate:9", 1.0) for k in range(BA.BARS)], "gegen": [(k * BAR + BAR / 12.0, "note:64", 1.0) for k in range(BA.BARS)]}
    g8 = Q.pr_dichte(flach)
    g(g8[0], "flache Dichte (8; %s)" % g8[1])
    bad.append(g8[0])
    g6 = pr_dichte_vergleich(ev46, ev47, ev47, evs["b"])
    g(g6[0], "a gleich r47-a (6'; Steigerung %s, Gipfel %s)" % (g6[1]["r48_a"][3], g6[1]["r48_a"][4]))
    bad.append(g6[0])
    for nm, art, lo, hi in (("r46-b-herz", "herz", "r46-b-herz", "r45-a-herz"), ("r45-a-herz", "herz", "r46-b-herz", "r45-a-herz"), ("r46-b-synth", "synth", "r46-b-synth", "r45-b-pad"), ("r45-b-pad", "synth", "r46-b-synth", "r45-b-pad")):
        gh = Q.zwischen(messung[nm], messung[lo], messung[hi], art)
        g(gh, "%s gegen 'strikt zwischen r46 und r45' (9)" % nm)
        bad.append(gh)
    gt = Q.hall_kette_t30(rt60=1.2)
    g(abs(gt - t30_basis) <= 0.05, "Hall-Kette mit rt60 1,2 s statt 2,8 s (9; T30 %.2f s gegen %.2f s)" % (gt, t30_basis))
    bad.append(abs(gt - t30_basis) <= 0.05)
    z = n_of(1.0)
    stumm = [array.array("f", list(c[:-z]) + [0.0] * z) for c in ogg["a"]]
    g2 = Q.pr_naht(stumm)
    g(g2[0], "letzte Sekunde stumm (2; Naht %.1f dB, Innen p99 %.1f dB)" % (g2[2], g2[3]))
    bad.append(g2[0])
    dc = [array.array("f", list(c[:-1]) + [c[-1] + 0.2]) for c in ogg["a"]]
    g2b = Q.pr_naht(dc)
    g(g2b[0], "Gleichspannungssprung 0,2 am Ende (2; Sprung %.4f)" % g2b[1][0][0])
    bad.append(g2b[0])
    g10a = Q.regel_stueck(kl["basis_alter_duck"], kl["basis"])
    g(g10a[0], "Basis mit altem Duck (Stufe) (10; Kanal 0: %s)" % {k: v for k, v in g10a[1][0].items() if k != "ok"})
    bad.append(g10a[0])
    g10b = Q.regel_stueck(kl["r46-b_ogg"], kl["basis"])
    g(g10b[0], "Stueck der Runde 46 (b, dekodiert) (10; Kanal 0: %s)" % {k: v for k, v in g10b[1][0].items() if k != "ok"})
    bad.append(g10b[0])
    g10e = Q.regel_stueck(kl["r47-a_ogg"], kl["basis"])
    g(g10e[0], "VORHER: Stueck der Runde 47 (a, dekodiert) (10; Kanal 0: %s; Kanal 1: %s)" % ({k: v for k, v in g10e[1][0].items() if k not in ("ok", "erste_fremde")}, {k: v for k, v in g10e[1][1].items() if k not in ("ok", "erste_fremde")}))
    bad.append(g10e[0])
    g10c = Q.regel_stueck(kl["gegenprobe_stueck_klick"], kl["basis"])
    ok10c = g10c[1][0]["fremde_klicks"] == 0 and g10c[1][1]["fremde_klicks"] == 0
    g(ok10c, "Stueck mit eingebautem Klick (0,7 ms, Amplitude 0,02 bei 20,1234 s) (10; fremde Klicks %s / %s)" % (g10c[1][0]["fremde_klicks"], g10c[1][1]["fremde_klicks"]))
    bad.append(ok10c)
    g10d = Q.regel_stem(kl["gegenprobe_herz_klick"])
    g(g10d[0], "Herz-Stem mit eingebautem Klick (10; %s)" % g10d[1][0])
    bad.append(g10d[0])
    alt = json.loads(json.dumps(info["a"]))
    alt["vorverstaerkung"]["synth"] = dict(pk_roh=1.5368, vor=1.0)
    g11 = pr_kette(alt)
    g(g11[0], "r47-Synth ohne Vorverstaerkung (Spitze roh 1,54 am Eingang der Kette) (11; %s)" % g11[1])
    bad.append(g11[0])
    for ok in bad:
        ok_all &= not ok
    print("GESAMT: %s" % ("alles bestanden" if ok_all else "FEHLER"))
    sys.exit(0 if ok_all else 1)


if __name__ == "__main__":
    main(Path(sys.argv[1]), json.load(open(sys.argv[2])))
