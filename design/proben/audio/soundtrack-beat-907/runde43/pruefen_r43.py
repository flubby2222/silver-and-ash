"""Runde 43: Nachweis fuer boss-r43.ogg (= boss-r42-a, Chor-Riser samt Hallfahne genau 2,0 dB lauter).
Quellen: <tmp>/ref42.pkl (r40-a, aus bauen_r42.referenz), <tmp>/t43/stems42-a.pkl (neu), <tmp>/t42/stems42-a.pkl (Referenz r42-a, mit demselben Codepfad neu gebaut), je info42-a.json (bauen_r43.py).
Pruefungen:
  1 Chor-Stem roh im Fenster 28-32 s: LUFS = -22,90 +- 0,05 (r42: -24,90); Differenz zu r42-a 2,00 +- 0,02 dB
  2 Chor ueber die ganze Laenge: Verhaeltnis neu/r42 je Sample (wo |r42| > 1e-6) ist konstant 10^(2/20); Spanne der Differenz in dB hoechstens 0,01 dB (schliesst die Hallfahne bis 41 s ein);
    Hallfahne 32-41 s einzeln gemessen: RMS-Differenz 2,00 +- 0,02 dB
  3 Alle anderen Stems (Kick, Hi-Hat, Arp, Pumpe) sample-gleich zu r42-a (Abweichung exakt 0)
  4 Alle Pruefungen aus pruefen_r42.py fuer Fassung a (Drop auf Taktgrenze, Pumpe, Chor-Form, Luecke/Kick, Phase 2 gleich r40-a) gegen die neuen Stems; Chor-Pegel-Soll dort -24,9 ist hier durch 1 ersetzt
  5 Gesamt: boss-r43.ogg 68,0 s, -23,0 LUFS (+-0,1), Spitze unter -1 dBFS; Laenge gleich boss-r42-a.ogg; Mischung ohne Chor (Kick+Hi-Hat+Arp+Pumpe+Basis) in beiden Fassungen vor der Normierung gleich
Gegenproben (jede muss anschlagen): Chor-Pegel unveraendert (Stem von r42-a) -> Pruefung 1 und 2; Chor nur Riser +2 dB, Hallfahne unveraendert -> Pruefung 2; Pumpe 0,5 dB lauter -> Pruefung 3.
Aufruf: python pruefen_r43.py <tmp-ordner>
"""
import array
import json
import math
import pickle
import subprocess
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
sys.path.insert(0, str(H))
sys.path.insert(0, str(H.parent / "runde42"))
sys.path.insert(0, str(H.parent / "runde39"))
sys.path.insert(0, str(H.parent / "runde32"))
sys.path.insert(0, str(H.parents[4] / "tools" / "audio"))
import messen_r32 as M  # noqa: E402
from synth import SR, lin, n_of, write_wav  # noqa: E402

tmp = Path(sys.argv[1])
p = lambda x: str(x).replace("\\", "/")
FENSTER = (28.0, 32.0)
ZIEL_NEU, ZIEL_ALT, DELTA = -22.9, -24.9, 2.0


def lade(sub):
    d = tmp / sub
    sd = pickle.loads((d / "stems42-a.pkl").read_bytes())
    sd = {k: (tuple(x) if isinstance(x, (tuple, list)) else x) for k, x in sd.items()}
    return sd, json.load(open(d / "info42-a.json"))


def lufs_fenster(stem, von, bis, name):
    i0, i1 = n_of(von), n_of(bis)
    w = tmp / (name + ".wav")
    write_wav(w, [list(c[i0:i1]) for c in stem])
    i, _pk = M.lufs(p(w))
    w.unlink()
    return i


def rms_db(stem, von, bis):
    i0, i1 = n_of(von), n_of(bis)
    s = sum(sum(x * x for x in c[i0:i1]) for c in stem) / max(1, (i1 - i0) * len(stem))
    return 10.0 * math.log10(max(s, 1e-30))


def maxabs(a, b, von=0.0, bis=68.0):
    i0, i1 = n_of(von), n_of(bis)
    return max(max(abs(x - y) for x, y in zip(ca[i0:i1], cb[i0:i1])) for ca, cb in zip(a, b))


def pr_pegel(neu, alt, tag):
    ln = lufs_fenster(neu["chor"], *FENSTER, "c43n" + tag)
    la = lufs_fenster(alt["chor"], *FENSTER, "c43a" + tag)
    return abs(ln - ZIEL_NEU) <= 0.05 and abs((ln - la) - DELTA) <= 0.02, ln, la


def pr_verhaeltnis(neu, alt):
    """je Sample neu/alt ueber alle Kanaele; Spanne in dB; Hallfahne 32-41 s einzeln"""
    lo, hi = 1e9, -1e9
    for cn, ca in zip(neu["chor"], alt["chor"]):
        for x, y in zip(cn, ca):
            if abs(y) > 1e-4:
                v = 20.0 * math.log10(abs(x / y))
                lo, hi = min(lo, v), max(hi, v)
    fahne = rms_db(neu["chor"], 32.0, 41.0) - rms_db(alt["chor"], 32.0, 41.0)
    riser = rms_db(neu["chor"], 16.0, 32.0) - rms_db(alt["chor"], 16.0, 32.0)
    ok = abs(lo - DELTA) <= 0.01 and abs(hi - DELTA) <= 0.01 and abs(fahne - DELTA) <= 0.02 and abs(riser - DELTA) <= 0.02
    return ok, lo, hi, fahne, riser


def pr_andere(neu, alt):
    d = {k: maxabs(neu[k], alt[k]) for k in ("kick", "hat", "arp", "pumpe", "pumpe_voll")}
    return all(v == 0.0 for v in d.values()), d


def pr_mix_ohne_chor(neu, alt):
    d = maxabs(neu["mix_ohne_chor"], alt["mix_ohne_chor"])
    return d == 0.0, d


def hole_r42_pruefungen(neu):
    """Alle Pruefungen aus pruefen_r42.py fuer Fassung a: Modul wird importiert, Teilfunktionen auf die neuen Stems angewendet."""
    import importlib.util
    src = (H.parent / "runde42" / "pruefen_r42.py").read_text(encoding="utf-8")
    kopf = src.split("def lade(v):")[0]          # Konstanten und Pruefungsfunktionen vor dem Hauptteil
    ns = {"__file__": str(H.parent / "runde42" / "pruefen_r42.py"), "__name__": "r42"}
    sys.argv = [sys.argv[0], str(tmp)]
    exec(compile(kopf, "pruefen_r42_kopf", "exec"), ns)
    return ns


def main():
    neu, info_n = lade("t43")
    alt, info_a = lade("t42")
    ns = hole_r42_pruefungen(neu)
    ref = pickle.loads((tmp / "ref42.pkl").read_bytes())
    ref = {k: tuple(x) for k, x in ref.items()}
    ok_all = True
    print("Info neu: %s" % json.dumps(info_n))
    print("Info r42-a: %s" % json.dumps(info_a))
    r1 = pr_pegel(neu, alt, "")
    print("1 Chor-Pegel roh 28-32 s: %s; neu %.3f LUFS (Soll -22,90 +- 0,05), r42-a %.3f LUFS, Differenz %+.3f dB (Soll +2,00 +- 0,02)" % ("OK" if r1[0] else "FEHLER", r1[1], r1[2], r1[1] - r1[2]))
    r2 = pr_verhaeltnis(neu, alt)
    print("2 Chor ganze Laenge: %s; Verhaeltnis je Sample (|r42| > 1e-4) %.4f bis %.4f dB; Riser 16-32 s RMS %+.3f dB, Hallfahne 32-41 s RMS %+.3f dB" % ("OK" if r2[0] else "FEHLER", r2[1], r2[2], r2[4], r2[3]))
    r3 = pr_andere(neu, alt)
    print("3 Andere Stems gleich r42-a: %s; Abweichung (max |Differenz|) %s" % ("OK" if r3[0] else "FEHLER", {k: "%.1e" % v for k, v in r3[1].items()}))
    r5 = pr_mix_ohne_chor(neu, alt)
    print("3b Mischung ohne Chor (vor Normierung) gleich r42-a: %s; Abweichung %.1e" % ("OK" if r5[0] else "FEHLER", r5[1]))
    # 4 Pruefungen aus r42 fuer Fassung a
    ch, pu, ki, ha = neu["chor"], neu["pumpe"], neu["kick"], neu["hat"]
    a1 = ns["pr_drop"](pu)
    a2 = ns["pr_pumpe"](pu, ref["heavy"])
    a3 = ns["pr_chor"](ch)
    a3ok = a3["stumm"] and a3["mono"] and a3["im_fenster"] and a3["nur_fallend"] and a3["ende_stumm"]
    a5 = ns["pr_luecke"]("a", ki, ha)
    a6 = ns["pr_gleich"](neu, ref)
    print("4.1 Drop auf der Taktgrenze: %s (erstes Pumpe-Sample %.4f s)" % ("OK" if a1[0] else "FEHLER", a1[1]))
    print("4.2 Pumpe: %s (Spitze vor Drop %.1e, 32-36 s %.2f dB, r40-a %.2f dB)" % ("OK" if a2[0] else "FEHLER", a2[1], a2[2], a2[3]))
    print("4.3 Chor-Form: %s (Anstieg %.1f dB, kleinste Aenderung/s %.2f dB, Hoehepunkt %.1f s, nach Drop groesster Anstieg %+.2f dB, ab 41 s Spitze %.1e)" % ("OK" if a3ok else "FEHLER", a3["anstieg"], min(a3["faelle"]), a3["hoch_t"], a3["steigt"], a3["ende"]))
    print("4.5 Luecke/Kick (a): %s" % ("OK" if a5[0] else "FEHLER"))
    print("4.6 Phase 2 gleich r40-a: %s (Kick %.1e, Hi-Hat %.1e, Arp %.1e, Pumpe %.1e)" % ("OK" if a6[0] else "FEHLER", a6[1], a6[2], a6[3], a6[4]))
    ok_all &= r1[0] and r2[0] and r3[0] and r5[0] and a1[0] and a2[0] and a3ok and a5[0] and a6[0]
    # Gegenproben
    print("Gegenproben (jede Pruefung muss anschlagen):")
    g1 = pr_pegel(alt, alt, "g1")
    print("  Chor-Pegel unveraendert (Stem von r42-a als 'neu'): Pruefung 1 -> %s (Differenz %+.3f dB, %.2f LUFS)" % ("schlaegt an" if not g1[0] else "SCHLAEGT NICHT AN", g1[1] - g1[2], g1[1]))
    ok_all &= not g1[0]
    g2 = pr_verhaeltnis(alt, alt)
    print("  Chor-Pegel unveraendert: Pruefung 2 -> %s (Verhaeltnis %.4f bis %.4f dB)" % ("schlaegt an" if not g2[0] else "SCHLAEGT NICHT AN", g2[1], g2[2]))
    ok_all &= not g2[0]
    # nur Riser lauter, Hallfahne unveraendert
    gx = dict(neu)
    nd = n_of(32.0)
    gx["chor"] = tuple(array.array("f", list(cn[:nd]) + list(ca[nd:])) for cn, ca in zip(neu["chor"], alt["chor"]))
    g3 = pr_verhaeltnis(gx, alt)
    print("  Nur Riser +2 dB, Hallfahne unveraendert: Pruefung 2 -> %s (Hallfahne %+.3f dB)" % ("schlaegt an" if not g3[0] else "SCHLAEGT NICHT AN", g3[3]))
    ok_all &= not g3[0]
    gy = dict(neu)
    gy["pumpe"] = tuple(array.array("f", [x * lin(0.5) for x in c]) for c in neu["pumpe"])
    g4 = pr_andere(gy, alt)
    print("  Pumpe 0,5 dB lauter: Pruefung 3 -> %s (Abweichung %.1e)" % ("schlaegt an" if not g4[0] else "SCHLAEGT NICHT AN", g4[1]["pumpe"]))
    ok_all &= not g4[0]
    # Abschnitts-LUFS, Gesamt
    print("Stem-LUFS (nach Normierung auf -23 LUFS) je Abschnitt: 0-16 s | Riser 16-32 s | 32-41 s | 41-64,5 s; Spalte Fenster 28-32 s")
    for tag, sd, g in (("neu", neu, neu["g_db"]), ("r42-a", alt, alt["g_db"])):
        print("  [%s] Verstaerkung der Gesamtnormierung %.3f dB" % (tag, g))
        for nm in ("kick", "hat", "arp", "pumpe", "chor", "gesamt"):
            st = sd[nm]
            if nm != "gesamt":
                st = tuple(array.array("f", [x * lin(g) for x in c_]) for c_ in st)
            z = []
            for a0, a1_ in ((0.0, 16.0), (16.0, 32.0), (32.0, 41.0), (41.0, 64.5), (28.0, 32.0)):
                z.append("%.1f" % lufs_fenster(st, a0, a1_, "x%s%s%d" % (nm, tag[:2], int(a0 * 10))) if rms_db(st, a0, a1_) > -85 else "stumm")
            print("    %-7s %s" % (nm, " | ".join(z)))
    f = H / "boss-r43.ogg"
    f2 = H.parent / "runde42" / "boss-r42-a.ogg"
    i, pk = M.lufs(p(f))
    i2, pk2 = M.lufs(p(f2))
    dur = lambda x: float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(x)], capture_output=True, text=True).stdout)
    d1, d2 = dur(f), dur(f2)
    r_ok = abs(i + 23.0) <= 0.1 and pk < -1.0 and abs(d1 - d2) < 0.01 and abs(d1 - 68.0) < 0.1
    print("5 Datei boss-r43.ogg: %.2f s, %.2f LUFS, Spitze %.2f dBFS; boss-r42-a.ogg: %.2f s, %.2f LUFS, Spitze %.2f dBFS -> %s" % (d1, i, pk, d2, i2, pk2, "OK" if r_ok else "FEHLER"))
    ok_all &= r_ok
    print("GESAMT: %s" % ("alles bestanden" if ok_all else "FEHLER"))
    sys.exit(0 if ok_all else 1)


main()
