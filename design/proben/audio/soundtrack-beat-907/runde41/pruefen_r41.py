"""Runde 41: Nachweis fuer boss-r41-a / boss-r41-b (Chor). Quelle: stems41-<v>.pkl, info41-<v>.json (bauen_r41.py) und info40-a.json (bauen_r40.py, Vergleich).
Pruefungen je Fassung:
  1 Chor-Stem in den ersten 45 % (bis 30,6 s) stumm (Spitze exakt 0), Einsatzzeit gemessen
  2 Anschwellen monoton: Takt-RMS (2 s) des Chors von 34 bis 52 s faellt nie um mehr als 0,3 dB; im vollen Teil (52 bis 58 s) schwankt er um hoechstens 1 dB
  3 Chor ueber Pumpe im letzten Drittel (45,3 bis 68 s): Stem-LUFS-Differenz zwischen 2 und 4 LU
  4 Gemeinsames Ende: Chor und Pumpe haben dieselbe Ausblendkurve (Pegelabfall (ausgeblendet minus ungeblendet, je 0,5 s von 58 bis 67,5 s) von Chor und Pumpe weicht um hoechstens 1 dB ab; Ende (-40 dB) in derselben halben Sekunde)
  5 Uebrige Stems gegenueber boss-r40-a unveraendert: Stem-LUFS (roh) von Kick, Hi-Hat, Arp, Basis, Pumpe (ungeblendet) gleich auf 0,02 dB, Abstand zum Kick
    nach der Normierung gleich; Pumpe vor 58 s sample-gleich zur ungeblendeten Pumpe
Gegenprobe (jede Pruefung muss bei einem absichtlich verdorbenen Stem anschlagen): Chor ab Beginn, Chor 10 dB leiser, Chor ohne gemeinsames Ausklingen, Chor mit
Pegeleinbruch beim Anschwellen und im vollen Teil, Arp um 3 dB geaendert.
Aufruf: python pruefen_r41.py <tmp-ordner>
"""
import json
import math
import pickle
import subprocess
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
sys.path.insert(0, str(H))
sys.path.insert(0, str(H.parent / "runde32"))
sys.path.insert(0, str(H.parents[4] / "tools" / "audio"))
import klang_r41 as K  # noqa: E402
import messen_r32 as M  # noqa: E402
from synth import SR, n_of, write_wav  # noqa: E402

TOL = 0.02
tmp = Path(sys.argv[1])
p = lambda x: str(x).replace("\\", "/")
DRITTEL = 68.0 * 2.0 / 3.0
NAMEN = ("kick", "hat", "arp", "pumpe", "chor")


def lufs_fenster(stem, von, bis, name):
    i0, i1 = n_of(von), n_of(bis)
    w = tmp / (name + ".wav")
    write_wav(w, [list(c[i0:i1]) for c in stem])
    i, _pk = M.lufs(p(w))
    w.unlink()
    return i


def rms_db(stem, von, bis):
    i0, i1 = n_of(von), n_of(bis)
    s = 0.0
    for c in stem:
        seg = c[i0:i1]
        s += sum(x * x for x in seg)
    s /= max(1, (i1 - i0) * len(stem))
    return 10.0 * math.log10(max(s, 1e-30))


def pruefe_stumm(chor):
    pk = max(max(abs(x) for x in c[:n_of(0.45 * 68.0)]) for c in chor)
    ein = next((i for i in range(0, len(chor[0]), 441) if abs(chor[0][i]) > 1e-5 or abs(chor[1][i]) > 1e-5), None)
    return pk == 0.0, pk, (ein / SR if ein is not None else None)


def pruefe_monoton(chor, tol=0.3, plateau_max=1.0):
    """Anschwellen (Takte 17 bis 25 = 34 bis 52 s): Takt-RMS faellt von Takt zu Takt nie um mehr als tol dB. Danach (Takte 26 bis 28 = 52 bis 58 s) ist der Chor voll;
    dort darf der Takt-RMS um hoechstens plateau_max dB schwanken (Akkordwechsel)."""
    takte = [rms_db(chor, 2.0 * b, 2.0 * b + 2.0) for b in range(17, 29)]       # 34 s bis 58 s
    gefallen = [round(takte[i] - takte[i - 1], 2) for i in range(1, 9)]          # Takt 18..25 gegen Vorgaenger
    spanne = max(takte[9:]) - min(takte[9:])
    schlimmster = min(gefallen)
    ort = 36.0 + 2.0 * gefallen.index(schlimmster)
    return all(d >= -tol for d in gefallen) and spanne <= plateau_max, [round(t, 1) for t in takte], gefallen, spanne, ort


def pruefe_ende(chor, chor_voll, pumpe, pumpe_voll, tol=1.0):
    """Gemeinsame Ausblendkurve: Pegelabfall je halber Sekunde (ausgeblendet minus ungeblendet, 58 bis 67,5 s) ist bei Chor und Pumpe gleich (Abweichung <= tol dB),
    unabhaengig vom Akkord- und Pulspegel; dazu enden beide in derselben halben Sekunde (-40 dB gegen den eigenen Hoechstpegel)."""
    ts = [58.0 + 0.5 * k for k in range(19)]
    kc = [rms_db(chor, t, t + 0.5) - rms_db(chor_voll, t, t + 0.5) for t in ts]
    kp = [rms_db(pumpe, t, t + 0.5) - rms_db(pumpe_voll, t, t + 0.5) for t in ts]
    diff = [c - q for c, q in zip(kc, kp)]
    abw = max(abs(d) for d in diff)

    def ende(stem):
        pegel = [rms_db(stem, t * 0.5, t * 0.5 + 0.5) for t in range(0, 136)]
        top = max(pegel)
        return max(t * 0.5 for t, v in enumerate(pegel) if v > top - 40.0)
    ec, ep = ende(chor), ende(pumpe)
    return abw <= tol and abs(ec - ep) < 0.51, abw, [round(d, 2) for d in diff], ec, ep, [round(x, 1) for x in kc]


def pruefe_ueber(chor, pumpe, name):
    c = lufs_fenster(chor, DRITTEL, 68.0, "c-" + name)
    q = lufs_fenster(pumpe, DRITTEL, 68.0, "p-" + name)
    return 2.0 <= c - q <= 4.0, c, q


def pruefe_uebrige(info, ref, sd):
    d = {k: info["stem_lufs_roh"][k] - ref["stem_lufs_roh"][k] for k in ref["stem_lufs_roh"]}
    ab = lambda i, k: i["stem_lufs_ausgabe"][k] - i["stem_lufs_ausgabe"]["kick"]
    d2 = {k: ab(info, k) - ab(ref, k) for k in ref["stem_lufs_ausgabe"] if k != "kick"}
    i0, i1 = n_of(1.0), n_of(58.0)
    pm = max(abs(a - b) for a, b in zip(sd["pumpe"][0][i0:i1], sd["pumpe_unfaded"][0][i0:i1]))
    ok = all(abs(x) <= TOL for x in d.values()) and all(abs(x) <= TOL for x in d2.values()) and pm < 1e-6
    return ok, {k: round(x, 3) for k, x in d.items()}, {k: round(x, 3) for k, x in d2.items()}, pm


def lade(v):
    sd = pickle.loads((tmp / ("stems41-%s.pkl" % v)).read_bytes())
    for k in ("kick", "hat", "arp", "pumpe", "pumpe_unfaded", "chor", "chor_voll", "gesamt"):
        sd[k] = tuple(list(c) for c in sd[k])
    return sd, json.load(open(tmp / ("info41-%s.json" % v))), json.load(open(tmp / "info40-a.json"))


def alle(v, sd, info, ref, label):
    chor, pumpe = sd["chor"], sd["pumpe"]
    r = {}
    r["stumm"] = pruefe_stumm(chor)
    r["monoton"] = pruefe_monoton(chor)
    r["ueber"] = pruefe_ueber(chor, pumpe, label)
    r["ende"] = pruefe_ende(chor, sd["chor_voll"], pumpe, sd["pumpe_unfaded"])
    r["uebrige"] = pruefe_uebrige(info, ref, sd)
    return r


def alt_ausblenden(st):
    """Ausblendung der Spuren wie in boss-r40-a (Kosinus ab 64,5 s bis 68 s); Kick, Hi-Hat, Arp liegen im Stem-Speicher ohne sie."""
    a0, a1 = n_of(64.5), len(st[0])
    out = []
    for c in st:
        c = list(c)
        for i in range(a0, a1):
            c[i] *= 0.5 + 0.5 * math.cos(math.pi * (i - a0) / (a1 - a0))
        out.append(c)
    return tuple(out)


ok_all = True
for v in ("a", "b"):
    sd, info, ref = lade(v)
    r = alle(v, sd, info, ref, v)
    print("=== boss-r41-%s ===" % v)
    print("1 Chor stumm bis 30,6 s: %s (Spitze %.1e, Einsatz erstes Sample > -100 dBFS bei %s s)" % ("OK" if r["stumm"][0] else "FEHLER", r["stumm"][1], r["stumm"][2]))
    print("2 Anschwellen monoton: %s; Takt-RMS (dB, Takte 17-28 = 34-58 s) %s; Aenderung je Takt (Anschwellen, Takt 18-25) %s; Schwankung im vollen Teil (52-58 s) %.2f dB" % ("OK" if r["monoton"][0] else "FEHLER", r["monoton"][1], r["monoton"][2], r["monoton"][3]))
    print("3 Chor ueber Pumpe im letzten Drittel: %s; Chor %.2f LUFS, Pumpe %.2f LUFS, Differenz %+.2f LU" % ("OK" if r["ueber"][0] else "FEHLER", r["ueber"][1], r["ueber"][2], r["ueber"][1] - r["ueber"][2]))
    print("4 Gemeinsames Ende: %s; Pegelabfall Chor (dB je 0,5 s ab 58 s) %s; Unterschied zur Pumpe hoechstens %.2f dB; Ende (-40 dB) Chor %.1f s, Pumpe %.1f s" % (
        "OK" if r["ende"][0] else "FEHLER", r["ende"][5], r["ende"][1], r["ende"][3], r["ende"][4]))
    print("5 Uebrige Stems gegen boss-r40-a: %s; Differenz roh %s; Abstand zum Kick nach Normierung %s; Pumpe 1-58 s max. Abweichung %.1e" % (
        "OK" if r["uebrige"][0] else "FEHLER", r["uebrige"][1], r["uebrige"][2], r["uebrige"][3]))
    ok_all &= all(r[k][0] for k in r)
    # Gegenproben
    chor, n = sd["chor"], len(sd["chor"][0])
    schieb = n_of(25.0)
    g1 = tuple([a + (c[i + schieb] if i + schieb < n else 0.0) for i, a in enumerate(c)] for c in chor)
    g1 = (g1[0], g1[1])
    g2 = tuple([x * 10 ** (-10.0 / 20) for x in c] for c in chor)
    g3 = sd["chor_voll"]
    dip = lambda t: 1.0 - 0.9 * (0.5 - 0.5 * math.cos(2 * math.pi * (t - 42.0) / 6.0) if 42.0 <= t < 48.0 else 0.0)
    g4 = tuple([x * dip(i / SR) for i, x in enumerate(c)] for c in chor)
    dip2 = lambda t: 1.0 - 0.7 * (0.5 - 0.5 * math.cos(2 * math.pi * (t - 54.0) / 3.0) if 54.0 <= t < 57.0 else 0.0)
    g6 = tuple([x * dip2(i / SR) for i, x in enumerate(c)] for c in chor)
    ref_x = json.loads(json.dumps(ref))
    info_x = json.loads(json.dumps(info))
    info_x["stem_lufs_roh"]["arp"] += 3.0
    g5 = pruefe_uebrige(info_x, ref_x, sd)
    gs = {"Chor ab Beginn (zweite Kopie 25 s fruehr)": ("stumm", pruefe_stumm(g1)),
          "Chor 10 dB leiser (unter Pumpe)": ("ueber", pruefe_ueber(g2, sd["pumpe"], "g2" + v)),
          "Chor ohne gemeinsames Ausklingen": ("ende", pruefe_ende(g3, sd["chor_voll"], sd["pumpe"], sd["pumpe_unfaded"])),
          "Chor mit Pegeleinbruch 42-48 s (nicht monoton)": ("monoton", pruefe_monoton(g4)),
          "Chor mit Pegeleinbruch 54-57 s (voller Teil schwankt)": ("monoton", pruefe_monoton(g6)),
          "Arp um 3 dB geaendert (uebrige Stems)": ("uebrige", g5)}
    print("Gegenprobe %s (jede Pruefung muss anschlagen):" % v)
    for text, (pr, res) in gs.items():
        schlaegt = not res[0]
        extra = {"stumm": lambda: "Spitze %.1e" % res[1], "ueber": lambda: "Differenz %+.2f LU" % (res[1] - res[2]),
                 "ende": lambda: "Abweichung %.2f dB, Ende Chor %.1f s" % (res[1], res[3]),
                 "monoton": lambda: "groesster Abfall %.2f dB im Takt ab %.0f s, Schwankung voll %.2f dB" % (min(res[2]), res[4], res[3]), "uebrige": lambda: "Differenz Arp %.2f dB" % res[1]["arp"]}[pr]()
        print("  %s: Pruefung %s -> %s (%s)" % (text, pr, "schlaegt an" if schlaegt else "SCHLAEGT NICHT AN", extra))
        ok_all &= schlaegt
    # Abschnittswerte und Ende
    print("Stem-LUFS je Abschnitt (nach Normierung auf -23 LUFS; Abschnitt 1: 0-34 s, 2: 34-45,3 s, 3: 45,3-58 s, 4: 58-64,5 s, 5: 64,5-68 s):")
    g = sd["g_db"]
    ab = [(0.0, 34.0), (34.0, DRITTEL), (DRITTEL, 58.0), (58.0, 64.5), (64.5, 68.0)]
    from synth import lin
    for nm in NAMEN + ("gesamt",):
        st = sd[nm]
        if nm in ("kick", "hat", "arp"):
            st = alt_ausblenden(st)
        if nm != "gesamt":
            st = tuple([x * lin(g) for x in c] for c in st)
        zeilen = []
        for j, (a0, a1) in enumerate(ab):
            zeilen.append("%.1f" % lufs_fenster(st, a0, a1, "x%s%d" % (nm, j)) if rms_db(st, a0, a1) > -80 else "stumm")
        print("  %-7s %s" % (nm, " | ".join(zeilen)))
    f = H / ("boss-r41-%s.ogg" % v)
    i, pk = M.lufs(p(f))
    dur = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(f)], capture_output=True, text=True).stdout)
    print("Datei boss-r41-%s.ogg: %.1f s, %.1f LUFS, Spitze %.1f dBFS" % (v, dur, i, pk))
    fk = H / ("klang-chor-%s.ogg" % v)
    i, pk = M.lufs(p(fk))
    dur = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(fk)], capture_output=True, text=True).stdout)
    print("Datei klang-chor-%s.ogg: %.1f s, %.1f LUFS, Spitze %.1f dBFS" % (v, dur, i, pk))
print("GESAMT: %s" % ("alles bestanden" if ok_all else "FEHLER"))
sys.exit(0 if ok_all else 1)
