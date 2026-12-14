"""Mantel im Wind des Funkenflugs (Issue #937, Runde 9s): rechnet den flexiblen Mantelsaum (tools/models/mantel_lib.py) als nahtlose
Schleife in dem Wind, den die Teilchen von tools/steam/funkenflug.py zeigen, und prueft die Bewegung mit dem harten Check.

Aufruf:
  blender --background --python tools/steam/mantel_wind.py -- <hunter.glb> <ausgabeordner>
      [--dauer 12] [--takt 4] [--staerke 2.4] [--reihe 1.0,1.0,...] [--symmetrie alt]
      [--boe-schwankung 0.8] [--boe-hz 0.25] [--boe-seed 5] [--boe-form 1.6]
      [--kamera-az 0.15] [--jaeger-yaw -5] [--spiegeln 1] [--cache ordner] [--check-bilder ordner] [--fps 30]
      [--wind-art boegen --boegen 5 --bogen-dauer 1.4,4.6 --bogen-hoehe 0.35,1.7 ... --gier-grad 15 --nick-grad 5]   (alle Schalter von
       windkurve.PARAMETER, dieselben wie in funkenflug.py)
      [--flatter-a 0] [--flatter-hz 2.2,4.2] [--flatter-n 3] [--flatter-saum 1.5] [--flatter-boe 1.0] [--flatter-welle 0.2]
      [--flatter-senkrecht 0.4] [--flatter-seed 3]   (Runde 9t: schnelles Flattern am Saum, mantel_lib.flatter_beschleunigung)

Windrichtung: Die Teilchen fliegen im Bild nach links, also in der Welt der Key-Art-Szene (key-art-9/szene.py) entlang -rechts der
Kamera; --kamera-az ist der Blickwinkel der Kamera (Grad, wie cam_az). Diese Richtung wird in den Koerperrahmen des Modells
umgerechnet: Die Szene dreht die Netze um 180 Grad um z, haengt sie an eine Gruppe mit Drehung -jaeger_yaw und (bei --spiegeln 1)
Spiegelung x -> -x; dann Blender (x, y, z) -> Spiel (x, z, -y). Statt dessen kann --nach x,y,z die Richtung direkt in Spielachsen
geben. Staerke in m/s (mantel_lib.wind_zeit); --reihe: Zeitreihe von Faktoren ueber die Dauer (z. B. Boeen aus dem Funkenflug), ohne
--reihe gilt die eingebaute leichte Schwankung mit Grundperiode --takt.
--boe-*: boeiger Wind aus tools/steam/windkurve.py (dieselben Werte bekommt funkenflug.py, damit Funken und Mantel zusammen
schwanken); --boe-schwankung > 0 erzeugt daraus die Reihe (20 Werte je Sekunde), --reihe hat Vorrang.

Ausgabe in <ausgabeordner>:
  mantel_<name>.npy    Mantelecken je Bild (Bilder, Ecken coat_l + coat_r, 3) in Spielachsen, --fps Bilder je Sekunde (jeder zweite Tick)
  mantel_ruhe.npy      Ruhelage des Modells in derselben Eckenfolge (Bezug fuer das Rendern)
  bewegung_<name>.npz  alle bewegten Teile je Tick (fuer durchdringung_check.py allein)
  mantel_wind.json     Wind, Schleifenfehler, Auslenkung und das Ergebnis des harten Checks
Der Check laeuft immer (kein Schalter zum Auslassen). Bei ROT werden die Daten trotzdem geschrieben, damit man die Treffer ansehen
kann; mantel_wind.json traegt dann "durchdringung": "ROT" und der Aufruf endet mit Code 1.
"""
import argparse
import json
import math
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HIER, "..", "models"))
import mantel_lib as ml  # noqa: E402
sys.path.insert(0, HIER)
import windkurve  # noqa: E402


def wind_im_koerper(kamera_az, jaeger_yaw, spiegeln, gier=0.0, nick=0.0):
    """Bildrichtung 'links' der Key-Art-Kamera als Richtung (3,) in Spielachsen des Modells (Laenge 1). gier (Grad, > 0) dreht sie
    waagerecht auf die Kamera zu, nick (Grad, > 0) nach oben (Runde 9t, Richtungsschwankung aus windkurve.richtung)."""
    az = math.radians(kamera_az)
    links = np.array([-math.cos(az), math.sin(az), 0.0])        # -rechts der Kamera (rechts = (cos az, -sin az, 0))
    zur_kamera = np.array([-math.sin(az), -math.cos(az), 0.0])  # Kamera blickt nach (sin az, cos az, 0)
    g, n_ = math.radians(gier), math.radians(nick)
    w = math.cos(n_) * (math.cos(g) * links + math.sin(g) * zur_kamera) + math.sin(n_) * np.array([0.0, 0.0, 1.0])
    g = math.radians(jaeger_yaw)                                # Gruppe dreht um -yaw: zurueck um +yaw
    w = np.array([w[0] * math.cos(g) - w[1] * math.sin(g), w[0] * math.sin(g) + w[1] * math.cos(g), w[2]])
    if spiegeln:
        w[0] = -w[0]
    w = np.array([-w[0], -w[1], w[2]])                          # rot_z(180) zurueck
    return np.array([w[0], w[2], -w[1]])                        # Blender -> Spiel


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("aus")
    ap.add_argument("--name", default="funkenwind")
    ap.add_argument("--dauer", type=float, default=12.0)
    ap.add_argument("--takt", type=float, default=4.0)
    ap.add_argument("--staerke", type=float, default=2.4)
    ap.add_argument("--reihe", default="")
    ap.add_argument("--nach", default="")
    ap.add_argument("--kamera-az", type=float, default=0.15)
    ap.add_argument("--jaeger-yaw", type=float, default=-5.0)
    ap.add_argument("--spiegeln", type=int, default=1)
    ap.add_argument("--symmetrie", default="alt", choices=("alt", "rechts", "links"))
    ap.add_argument("--param", default="")
    ap.add_argument("--cache", default="")
    ap.add_argument("--check-bilder", default="")
    ap.add_argument("--fps", type=int, default=30)
    windkurve.argparse_schalter(ap)
    ap.add_argument("--flatter-a", type=float, default=0.0)
    ap.add_argument("--flatter-hz", default="2.2,4.2")
    ap.add_argument("--flatter-n", type=int, default=3)
    ap.add_argument("--flatter-saum", type=float, default=1.5)
    ap.add_argument("--flatter-boe", type=float, default=1.0)
    ap.add_argument("--flatter-welle", type=float, default=0.2)
    ap.add_argument("--flatter-senkrecht", type=float, default=0.4)
    ap.add_argument("--flatter-seed", type=int, default=3)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    os.makedirs(a.aus, exist_ok=True)

    nach = np.array([float(t) for t in a.nach.split(",")]) if a.nach else wind_im_koerper(a.kamera_az, a.jaeger_yaw, a.spiegeln)
    reihe = [float(t) for t in a.reihe.split(",")] if a.reihe else None
    wk_param = {k: getattr(a, k) for k in windkurve.PARAMETER}
    richtungen = None
    if windkurve.aktiv(wk_param):
        wk = windkurve.wind(a.dauer, int(round(a.dauer * 20)), wk_param)
        if reihe is None:
            reihe = wk["f"].tolist()
        if not a.nach and (np.abs(wk["gier"]).max() > 0 or np.abs(wk["nick"]).max() > 0):
            richtungen = [wind_im_koerper(a.kamera_az, a.jaeger_yaw, a.spiegeln, g, n_) for g, n_ in zip(wk["gier"], wk["nick"])]
        wk_param = wk["param"]
        print("WINDKURVE min %.2f max %.2f, Boegen %s" % (wk["f"].min(), wk["f"].max(), json.dumps(wk["teile"])), flush=True)
    flatter = None
    if a.flatter_a > 0:
        flatter = dict(a=a.flatter_a, hz=[float(x) for x in a.flatter_hz.split(",")], n=a.flatter_n, saum=a.flatter_saum,
                       boe=a.flatter_boe, welle=a.flatter_welle, senkrecht=a.flatter_senkrecht, seed=a.flatter_seed)
    sz = ml.szenario_eigen(a.name, a.dauer, nach, a.staerke, reihe=reihe, takt=a.takt, richtungen=richtungen, flatter=flatter)
    param = ml.param_lesen(a.param)
    print("WIND nach", np.round(nach, 4).tolist(), "aus_grad", sz["wind"]["aus"], "s", a.staerke, "Szenario", sz["name"], flush=True)

    fig = ml.Figur(os.path.abspath(a.glb), a.symmetrie)
    rig, ausn = ml.rig_bauen(fig, param)
    res = ml.simuliere(rig, sz, grenzen=True, vorlauf=a.dauer)     # ganze Periode Vorlauf: die Schleife ist eingeschwungen
    folge = ml.folge_cache(fig, rig, res, ausn, a.cache, ml.cache_name(sz["name"], param, False, a.symmetrie))
    rot = ml.durchdringung_pruefen(fig, res, folge, sz["name"], a.check_bilder)
    ml.bewegung_schreiben(fig, res, folge, os.path.join(a.aus, "bewegung_%s.npz" % a.name))

    schritt = max(1, round(60 / a.fps))
    bilder = folge[::schritt].astype(np.float32)
    np.save(os.path.join(a.aus, "mantel_%s.npy" % a.name), bilder)
    np.save(os.path.join(a.aus, "mantel_ruhe.npy"), fig.mantel_v.astype(np.float32))   # Ruhelage (Modell) in derselben Eckenfolge
    ruhe = fig.mantel_v
    aus_m = np.linalg.norm(folge - ruhe[None], axis=2)
    # Schleifenfehler: Tick n waere wieder Tick 0; Abstand letzter -> erster Tick gegen den typischen Schritt
    sprung = float(np.linalg.norm(folge[0] - folge[-1], axis=1).max())
    schritt_typ = float(np.percentile(np.linalg.norm(np.diff(folge, axis=0), axis=2).max(axis=1), 95))
    info = dict(szenario=sz, nach=nach.tolist(), symmetrie=a.symmetrie, ticks=int(res["n"]), bilder=int(len(bilder)), fps=a.fps,
                auslenkung_m=dict(mittel=float(aus_m.mean()), max=float(aus_m.max()), mittel_max_je_tick=float(aus_m.max(axis=1).mean())),
                schleife_sprung_m=sprung, schritt_95_m=schritt_typ, durchdringung="ROT" if rot else "GRUEN",
                kamera_az=a.kamera_az, jaeger_yaw=a.jaeger_yaw, spiegeln=a.spiegeln,
                windkurve={k: (list(v) if isinstance(v, tuple) else v) for k, v in windkurve.parameter(wk_param).items()}, flatter=flatter)
    with open(os.path.join(a.aus, "mantel_wind.json"), "w", encoding="utf-8") as f:
        json.dump(info, f, indent=1)
    print("MANTEL_WIND_FERTIG", json.dumps({k: info[k] for k in ("auslenkung_m", "schleife_sprung_m", "schritt_95_m", "durchdringung")}), flush=True)
    if rot:
        sys.exit(1)


main()
