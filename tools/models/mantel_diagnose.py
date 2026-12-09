"""Ursache eines Durchstichs messen (Issue #1074, Runde 5): welche Stufe der Mantelrechnung legt einen Punkt ins Bein?

Fuer jedes Bild und jeden Ort (aus einer DURCHDRINGUNG- oder ZWEIT-Zeile) sucht das Skript die Mantel-Dreiecke (--naechste N), deren Stuetzpunkte
(Ecken, Schwerpunkt, Kantenmitten wie im Check) dem Ort im fertigen Bild am naechsten liegen, und gibt fuer seine drei Ecken und seinen Schwerpunkt aus, wo sie nach jeder Stufe liegen:
  roh       Verschiebungs-Haut ohne Grenzen (rig.verformen(..., grenzen=False))
  kapsel    nach Profil-/Kapsel-Projektion (rig.verformen mit Grenzen, das was das Spiel rechnen wuerde)
  fein      nach dem Feinschliff gegen die echten Netze (ohne Nachschliff)
  ende      nach dem Nachschliff (das, was der Check sieht)
Je Stufe: Profilabstand zum linken/rechten Bein (mm, negativ = im Bein, mantel_lib.BeinProfil), Winkel um die linke Beinachse
(Grad, 0 = vorn, -90 = innen zum anderen Bein; liegen die Ecken eines Dreiecks auf verschiedenen Seiten, spannt es sich ueber
das Bein), Verschiebung gegen die Stufe davor.
Dazu je Ecke: Ruhelage, fest_fak (0 = haengt fest an Hand/Scheide/Guertel, 1 = frei) und ob sie zur Handzone gehoert.

Aufruf (Blender):
  blender --background --python tools/models/mantel_diagnose.py -- <hunter.glb> --szenario lauf --ort 50:-0.068,0.689,0.196
      [--ort bild:x,y,z ...] [--param k=v,...] [--symmetrie rechts]
Mehrere --ort erlaubt. Laeuft in Sekunden (rechnet nur die Simulation und die genannten Bilder).
"""
import argparse
import os
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HIER)
import numpy as np
import mantel_lib as ml


def profil(rig, res, i, P):
    """Profilabstand (mm) der Punkte P zu beiden Beinen im Bild i: dict seite -> Feld (nan ausserhalb des Hoehenbereichs)."""
    out = {}
    for s in ("l", "r"):
        th, ka = res["theta_" + s][i], res["kappa_" + s][i]
        g = ml.GELENKE[s]
        h, k = np.array(g["huefte"]), np.array(g["knie"])
        kp = ml.rot_x(k, th, h)
        hdir = (h - kp) / np.linalg.norm(h - kp)
        schaft = ((P - kp) @ hdir) < 0.0
        q = ml.rot_x(P, -th, h)
        Q = np.where(schaft[:, None], ml.rot_x(q, -ka, k), q)
        r, dx, dz, rp, im, _, _ = rig.profil[s].werte(Q)
        out[s] = np.where(im, (r - rp) * 1000, np.nan)
        out["w" + s] = np.degrees(np.arctan2(dx, dz))
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("glb")
    ap.add_argument("--szenario", required=True)
    ap.add_argument("--ort", action="append", required=True, help="bild:x,y,z")
    ap.add_argument("--param", default="")
    ap.add_argument("--symmetrie", default="rechts")
    ap.add_argument("--naechste", type=int, default=1, help="so viele Dreiecke mit dem kleinsten Abstand zum Ort ausgeben")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    fig = ml.Figur(os.path.abspath(a.glb), a.symmetrie)
    rig, ausn = ml.rig_bauen(fig, ml.param_lesen(a.param))
    res = ml.simuliere(rig, ml.szenario(a.szenario), grenzen=True)
    zone = set()
    for t in ausn.values():
        zone |= set(np.unique(fig.mantel_t[sorted(t)]).tolist())
    orig_ns = ml.nachschliff
    for o in a.ort:
        b, xyz = o.split(":")
        i, p = int(b), np.array([float(x) for x in xyz.split(",")])
        X = res["X"][i]
        arg = (res["theta_l"][i], res["kappa_l"][i], res["theta_r"][i], res["kappa_r"][i])
        st = {"roh": rig.verformen(X, arg, grenzen=False), "kapsel": rig.verformen(X, arg, grenzen=True)}
        ml.nachschliff = lambda fig_, V, netze, frei, **kw: V
        st["fein"] = ml.fein(fig, rig, st["kapsel"], res, i, ausn)
        ml.nachschliff = orig_ns
        st["ende"] = ml.fein(fig, rig, st["kapsel"], res, i, ausn)
        T = fig.mantel_t
        E = st["ende"][T]
        # Stuetzpunkte wie im Check: Ecken, Schwerpunkt, Kantenmitten; je Dreieck der naechste zum Ort
        S = np.stack([E[:, 0], E[:, 1], E[:, 2], E.mean(axis=1), (E[:, 0] + E[:, 1]) / 2, (E[:, 1] + E[:, 2]) / 2, (E[:, 2] + E[:, 0]) / 2], axis=1)
        dmin = np.linalg.norm(S - p, axis=2).min(axis=1)
        for ti in np.argsort(dmin)[:a.naechste]:
          ti = int(ti)
          ecken = T[ti]
          seite = "coat_l" if ecken[0] < fig.n_l else "coat_r"
          print("DIAG %s bild=%d ort=%s dreieck=%d (%s) abstand_mm=%.1f theta_l=%.2f kappa_l=%.2f theta_r=%.2f kappa_r=%.2f" % (
            a.szenario, i, p.round(3).tolist(), ti, seite, dmin[ti] * 1000, *arg))
          for e in ecken:
              print("  ecke %d ruhe=%s fest_fak=%.2f handzone=%s ruhe_profil_l=%.1f" % (
                  e, fig.mantel_v[e].round(3).tolist(), rig.fest_fak[e], e in zone, profil(rig, ml.ruhe_res(), 0, fig.mantel_v[e][None])["l"][0]))
          vor = None
          for name in ("roh", "kapsel", "fein", "ende"):
              V = st[name]
              P = np.concatenate([V[ecken], V[ecken].mean(axis=0)[None]])
              pr = profil(rig, res, i, P)
              schub = "" if vor is None else " schub_mm=" + ",".join("%.0f" % (np.linalg.norm(V[e] - vor[e]) * 1000) for e in ecken)
              print("  %-6s l_mm=%s r_mm=%s winkel_l_grad=%s%s" % (name, ",".join("%.0f" % x for x in pr["l"]), ",".join("%.0f" % x for x in pr["r"]),
                                                         ",".join("%.0f" % x for x in pr["wl"]), schub))
              vor = V


main()
