"""Gegenprobe und Zweitmessung fuer den harten Durchdringungs-Check (Issue #1074, Runde 5).

Wozu:
  1. Gegenprobe: eine Mantelbewegung aus einem ALTEN Stand der Bibliothek (etwa Runde 2, bekannt rot am Stiefelrand) mit einem
     waehlbaren Stand des Checks pruefen. So zeigt man, dass eine Aenderung am Check bekannte Durchstiche weiter findet.
  2. Zweitmessung: jeden INNEN-Treffer mit zwei vom Check unabhaengigen Messungen gegenpruefen:
       parity  Anteil von 16 waagerechten Strahlen, die das Zielnetz ungerade oft kreuzen (1,0 = sicher innen, 0,0 = sicher aussen).
               Funktioniert auch bei der zweibeinigen Hose (ein Strahl durch das andere Bein kreuzt es zweimal = gerade).
       profil  Abstand zur Hosen-/Stiefeloberflaeche aus dem Radialprofil des Beins (mantel_lib.BeinProfil, in der Ruhelage
               des Beins gemessen); negativ = innerhalb des Profils. Nur fuer leg_hose und boot_*.
     Urteil ECHT, sobald eine Messung innen sagt (parity >= 0,5 oder profil < 0); FEHLALARM nur, wenn beide aussen sagen; UNKLAR,
     wenn es kein Profil gibt (Hand, Manschette) und parity aussen sagt: dann Trefferbild ansehen. Parity allein taugt nicht fuer
     hohle Teile (Stiefelschaft: der Strahl kreuzt Innen- und Aussenwand). Das Profil ist grob (3 cm x 15 Grad, nach aussen gerundet).

Aufruf (Blender):
  blender --background --python tools/models/mantel_gegenprobe.py -- <hunter.glb>
      [--lib pfad/zu/mantel_lib.py]          Bibliothek, mit der die Bewegung gerechnet wird (Standard: die aktuelle)
      [--check pfad/zu/durchdringung_check.py]  Check-Stand (Standard: der aktuelle)
      [--szenarien ruhe,lauf] [--param k=v,...] [--cache ordner] [--jeden 1] [--bilder ordner]
      [--zweitmessung]                      INNEN-Treffer zusaetzlich mit parity/profil messen
      [--alle-innen]                        Zweitmessung auch fuer Punkte, die der Check NICHT als innen meldet (sucht verpasste)
Ausgabe: die Zeilen des Checks (DURCHDRINGUNG ...), dazu je Treffer-Bild ZWEIT ... Zeilen. Exit-Code 1 bei rotem Check.
"""
import argparse
import importlib.util
import math
import os
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HIER)
import numpy as np


def modul(pfad, name):
    spec = importlib.util.spec_from_file_location(name, pfad)
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m


def parity(bvh, p, n_dir=16):
    """Anteil waagerechter Strahlen mit ungerader Zahl von Kreuzungen mit dem Netz (Punkt im geschlossenen Teil des Netzes)."""
    from mathutils import Vector
    odd = 0
    for k in range(n_dir):
        w = 2 * math.pi * (k + 0.37) / n_dir
        d = Vector((math.sin(w), 0.0, math.cos(w)))
        o = Vector(p)
        c = 0
        for _ in range(64):
            h = bvh.ray_cast(o, d, 3.0)
            if h[0] is None:
                break
            c += 1
            o = h[0] + d * 1e-5
        odd += c % 2
    return odd / n_dir


def profil_abstand(akt, profile, res, i, teil, p):
    """Abstand von p zur Beinoberflaeche aus dem Radialprofil (m, negativ = innen); None, wenn kein Bein."""
    if teil == "leg_hose":
        seite = "l" if p[0] < 0 else "r"
    elif teil in ("boot_l", "boot_r"):
        seite = teil[-1]
    else:
        return None
    th, ka = res["theta_" + seite][i], res["kappa_" + seite][i]
    g = akt.GELENKE[seite]
    h, k = np.array(g["huefte"]), np.array(g["knie"])
    kp = akt.rot_x(k, th, h)
    hdir = (h - kp) / np.linalg.norm(h - kp)
    P = np.asarray(p, float)[None]
    schaft = ((P - kp) @ hdir) < 0.0
    q = akt.rot_x(P, -th, h)
    Q = np.where(schaft[:, None], akt.rot_x(q, -ka, k), q)
    r, _, _, rp, im, _, _ = profile[seite].werte(Q)
    return float(r[0] - rp[0]) if im[0] else None


def urteil(par, pa):
    """ECHT, sobald eine der beiden Zweitmessungen innen sagt. Parity allein reicht nicht: im hohlen Stiefelschaft kreuzt ein
    waagerechter Strahl Innen- und Aussenwand (gerade Zahl), obwohl der Punkt in der Oeffnung steckt (Gegenprobe Runde 2)."""
    if par >= 0.5 or (pa is not None and pa < 0.0):
        return "ECHT"
    return "FEHLALARM" if pa is not None else "UNKLAR"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("--lib", default=os.path.join(HIER, "mantel_lib.py"))
    ap.add_argument("--check", default=os.path.join(HIER, "durchdringung_check.py"))
    ap.add_argument("--szenarien", default="ruhe")
    ap.add_argument("--param", default="")
    ap.add_argument("--cache", default="")
    ap.add_argument("--symmetrie", default="rechts")
    ap.add_argument("--jeden", type=int, default=1)
    ap.add_argument("--bilder", default="")
    ap.add_argument("--zweitmessung", action="store_true")
    ap.add_argument("--alle-innen", action="store_true")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    import mantel_lib as akt                     # aktuelle Bibliothek: Rahmen der Bewegung, Ruhe-Ausnahme, Profile
    alt = modul(os.path.abspath(a.lib), "mantel_lib_stand")
    dc = modul(os.path.abspath(a.check), "durchdringung_check_stand")
    print("GEGENPROBE lib=%s check=%s" % (os.path.basename(a.lib), os.path.basename(a.check)))
    param = alt.param_lesen(a.param)
    fig = alt.Figur(os.path.abspath(a.glb), a.symmetrie)
    rig, ausn = alt.rig_bauen(fig, param)
    profile = {s: akt.BeinProfil(fig.beine[s], s) for s in ("l", "r")}
    rot = False
    for name in a.szenarien.split(","):
        res = alt.simuliere(rig, alt.szenario(name), grenzen=True)
        schl = "gp_" + os.path.splitext(os.path.basename(os.path.dirname(os.path.abspath(a.lib))))[0] + "_" + alt.cache_name(name, param, False, a.symmetrie)
        folge = alt.folge_cache(fig, rig, res, ausn, a.cache, schl)
        ruhe = akt.bewegung_rahmen(fig, akt.ruhe_res(), np.concatenate([fig.verts["coat_l"], fig.verts["coat_r"]])[None], 0)
        rahmen = lambda i: akt.bewegung_rahmen(fig, res, folge, i)
        tr, bl, sek = dc.pruefe(fig.verts, fig.tris, rahmen, res["n"], ("coat_l", "coat_r"), ruhe=ruhe, ruhe_ausnahme=akt.RUHE_AUSNAHME,
                                ausnahme_ab_y=akt.RAND_BEIN_BIS, jeden=a.jeden, bild_ordner=a.bilder, name=name)
        rot |= dc.bericht(tr, bl, sek, res["n"], name)
        if not a.zweitmessung:
            continue
        # Zweitmessung je Bild und Zielteil mit INNEN-Treffer (oder, mit --alle-innen, je Bild mit irgendeinem Treffer)
        faelle = sorted({(h["bild"], h["teil"], h["gegen"]) for h in tr if h["art"] == "INNEN" or a.alle_innen})
        for i, teil, ziel in faelle:
            fr = rahmen(i)
            pose = {z: fr.get(z, fig.verts[z]) for z in fig.verts}
            zb = dc._bvh(pose[ziel], fig.tris[ziel])
            vb = fr[teil]
            t = fig.tris[teil]
            pts = np.concatenate([vb, (vb[t[:, 0]] + vb[t[:, 1]] + vb[t[:, 2]]) / 3, (vb[t[:, 0]] + vb[t[:, 1]]) / 2,
                                  (vb[t[:, 1]] + vb[t[:, 2]]) / 2, (vb[t[:, 2]] + vb[t[:, 0]]) / 2])
            zv = pose[ziel]
            near = np.nonzero(((pts >= zv.min(axis=0) - 0.06) & (pts <= zv.max(axis=0) + 0.06)).all(axis=1))[0]
            innen, abst = dc._innen(zb, zv, pts[near])
            kand = near[innen] if not a.alle_innen else near[np.isfinite(abst)]
            for k in kand:
                p = pts[k]
                par = parity(zb, p)
                pa = profil_abstand(akt, profile, res, i, ziel, p)
                ci = bool(innen[list(near).index(k)])
                if a.alle_innen and not ci and par < 0.5:
                    continue
                print("ZWEIT %s bild=%d teil=%s gegen=%s punkt=[%.3f, %.3f, %.3f] check_innen=%s abstand_mm=%.1f parity=%.2f profil_mm=%s urteil=%s" % (
                    name, i, teil, ziel, p[0], p[1], p[2], ci, abst[list(near).index(k)] * 1000, par,
                    "-" if pa is None else "%.1f" % (pa * 1000), urteil(par, pa)))
    sys.exit(1 if rot else 0)


main()
