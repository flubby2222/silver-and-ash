"""Durchstich-Pruefung fuer den beweglichen Mantel (Issue #1074).

Aufruf:
  blender --background --python tools/models/mantel_pruefen.py -- <hunter.glb>
      [--szenarien ruhe,wind_vorn,...] [--ohne-grenzen] [--param omega1=9,zeta=0.45] [--json ausgabe.json]

Rechnet jedes Szenario (siehe mantel_lib.szenario) Tick fuer Tick und prueft in JEDEM Tick den verformten Mantel
(Dreieck gegen Dreieck, Blenders BVH-Baum) gegen die echten Beinteile (Hose und Stiefel je Seite, im Gang gedreht),
Koerper/Guertel/Scheide und den linken Arm. Ergebnis je Szenario:
  DURCHSTICH <szenario> ticks=.. mit_durchstich=.. paare_max=.. paare_summe=.. je_gruppe={..} versatz_max=..
  ERGEBNIS frei|durchdringt
--ohne-grenzen schaltet Kapseln, Mindestabstaende und Winkelgrenzen ab (Gegenprobe: das Skript muss Durchstiche finden).
Beendet sich mit Code 1, wenn ein Szenario durchdringt (ohne --ohne-grenzen)."""
import argparse
import json
import os
import sys
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np
import mantel_lib as ml

ap = argparse.ArgumentParser()
ap.add_argument("glb")
ap.add_argument("--szenarien", default="ruhe,wind_vorn,wind_hinten,wind_links,wind_rechts,boeig,lauf,drehung")
ap.add_argument("--ohne-grenzen", action="store_true")
ap.add_argument("--param", default="")
ap.add_argument("--json", default="")
ap.add_argument("--symmetrie", default="rechts", choices=("alt", "rechts", "links"), help="Mantelhaelfte als Vorbild fuer die andere (alt = Modell unveraendert)")
ap.add_argument("--ohne-durchdringungs-check", action="store_true", help="NUR fuer Gegenproben: den harten Check auslassen; im Bericht nennen")
ap.add_argument("--check-bilder", default="", help="Ordner fuer die Trefferbilder des harten Checks")
ap.add_argument("--check-jeden", type=int, default=1, help="harter Check nur jedes n-te Bild (Standard: jedes)")
ap.add_argument("--nur-form", action="store_true", help="nur die Ausgangsform des Modells (Ruhelage, ohne Simulation) gegen Beine und Stiefel pruefen")
ap.add_argument("--nur-symmetrie", action="store_true", help="nur die Symmetrie in Ruhe messen und gegen die Grenzen pruefen")
ap.add_argument("--grenze-bahn-cm", type=float, default=1.0)
ap.add_argument("--grenze-bahn-grad", type=float, default=2.0)
ap.add_argument("--grenze-ecke-cm", type=float, default=1.5)
ap.add_argument("--grenze-spiegel-mm", type=float, default=0.01, help="Spiegelbild-Pruefung der Modellhaelften (Issue #1134): groesste Abweichung einer Ecke")
ap.add_argument("--cache", default="", help="Ordner fuer die gerechneten Mantelfolgen (gemeinsam mit mantel_film.py)")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
param = ml.param_lesen(a.param)

if (a.nur_form or a.nur_symmetrie) and a.symmetrie != "alt":
    # Diese Pruefungen gelten der geschriebenen Datei, nie dem intern erzeugten Spiegelbild (Reviewer-Befund PR #1366).
    print("HINWEIS: --nur-form/--nur-symmetrie pruefen die Datei unveraendert; --symmetrie %s wird ignoriert (alt)." % a.symmetrie)
    a.symmetrie = "alt"
fig = ml.Figur(os.path.abspath(a.glb), a.symmetrie)
rig, ausn = ml.rig_bauen(fig, param)
if a.nur_form:
    form_rot = ml.form_pruefen(fig, "form_" + a.symmetrie, a.check_bilder)
    naehte_auf = ml.naehte_zu(fig)
    sys.exit(1 if (form_rot or naehte_auf) else 0)
if a.nur_symmetrie:
    res = ml.simuliere(rig, ml.szenario("ruhe"), grenzen=True)
    folge = ml.folge_cache(fig, rig, res, ausn, a.cache, ml.cache_name("ruhe", param, False, a.symmetrie))
    g = ml.symmetrie_ruhe(rig, fig.mantel_v)
    s = ml.symmetrie_ruhe(rig, folge[-1])
    print("SYMMETRIE (%s) Modell in Ruhelage  bahn_cm=%s bahn_grad=%s ecke_mittel_cm=%s ecke_max_cm=%s" % (a.symmetrie, g["bahn_cm"], g["bahn_grad"], g["ecke_mittel_cm"], g["ecke_max_cm"]))
    print("SYMMETRIE (%s) nach der Ruhe-Simulation  ecke_mittel_cm=%s ecke_max_cm=%s" % (a.symmetrie, s["ecke_mittel_cm"], s["ecke_max_cm"]))
    ok = g["bahn_cm"] <= a.grenze_bahn_cm and g["bahn_grad"] <= a.grenze_bahn_grad and s["ecke_max_cm"] <= a.grenze_ecke_cm
    print("GRENZEN bahn<=%.1fcm bahn<=%.1fgrad ecke<=%.1fcm" % (a.grenze_bahn_cm, a.grenze_bahn_grad, a.grenze_ecke_cm))
    print("ERGEBNIS", "symmetrisch" if ok else "asymmetrisch")
    sp = ml.spiegel_abweichung(fig)
    sf = ml.spiegel_folge(fig, folge)
    gut = sp["ecken_gleich"] and sp["max_mm"] <= a.grenze_spiegel_mm
    print("SPIEGEL (%s) Modell Ecke fuer Ecke  max_mm=%s mittel_mm=%s gleiche_eckenzahl=%s  Grenze %.3f mm" % (a.symmetrie, sp["max_mm"], sp["mittel_mm"], sp["ecken_gleich"], a.grenze_spiegel_mm))
    print("SPIEGEL (%s) Ruhe-Simulation (Kennzahl, kein Grenzwert)  mittel_mm=%s p95_mm=%s max_mm=%s" % (a.symmetrie, sf["mittel_mm"], sf["p95_mm"], sf["max_mm"]))
    print("ERGEBNIS_SPIEGEL", "spiegelgleich" if gut else "NICHT_SPIEGELGLEICH")
    sys.exit(0 if gut else 1)
alle = {}
print('RUHE-DREIECKE DES MODELLS (nicht gezaehlt)', {g: len(s) for g, s in ausn.items()})
fail = False
for name in a.szenarien.split(","):
    t0 = time.time()
    res = ml.simuliere(rig, ml.szenario(name), grenzen=not a.ohne_grenzen)
    folge = ml.folge_cache(fig, rig, res, ausn, a.cache, ml.cache_name(name, param, a.ohne_grenzen, a.symmetrie))
    summe, gmax, kranke = {}, 0, 0
    vers = 0.0
    for i in range(res["n"]):
        V = folge[i]
        d = ml.durchstiche(fig, V, res, i, ausn)
        s = sum(d.values())
        for g, c in d.items():
            summe[g] = summe.get(g, 0) + c
        gmax = max(gmax, s)
        kranke += 1 if s else 0
        vers = max(vers, float(np.abs(V - fig.mantel_v).max()))
    ges = sum(summe.values())
    alle[name] = dict(ticks=res["n"], mit_durchstich=kranke, paare_max=gmax, paare_summe=ges, je_gruppe=summe, versatz_max=round(vers, 3))
    print("DURCHSTICH %s ticks=%d mit_durchstich=%d paare_max=%d paare_summe=%d je_gruppe=%s versatz_max=%.3f (%.1fs)" % (
        name, res["n"], kranke, gmax, ges, summe, vers, time.time() - t0))
    print("ERGEBNIS", "frei" if ges == 0 else "durchdringt")
    fail |= ges > 0
    if a.ohne_durchdringungs_check:
        print("DURCHDRINGUNG UEBERSPRUNGEN (--ohne-durchdringungs-check)")
    else:
        fail |= ml.durchdringung_pruefen(fig, res, folge, name, a.check_bilder, jeden=a.check_jeden)
if a.json:
    json.dump(dict(ohne_grenzen=a.ohne_grenzen, szenarien=alle), open(a.json, "w", encoding="utf-8"), indent=1)
sys.exit(1 if fail and not a.ohne_grenzen else 0)
