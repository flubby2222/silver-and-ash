"""Misst die Tueren (#1574): Schwenk gegen den Rahmen, Entriegeln, Sitz der Beschlaege, Aussenmasse, Luecken.

  <Python mit numpy, etwa das von Blender> tools/models/tuer_messen.py <Modellordner> [--gegenprobe | --licht]

--gegenprobe verschiebt jeden Fluegel um 4 cm zum Pfosten: dann MUSS der Schwenk Schnitte melden.
--licht misst die Luecken der geschlossenen Tuer: Flaeche in cm2 in der Tuerebene, durch die ein Auge geradeaus auf die
andere Seite sieht, geteilt in unten (Bodenspalt), oben (Bogen, ueber 1,9 m) und Rest.
+Grad oeffnet nach +z, -Grad nach -z (bei Eisen- und Gittertuer die Seite der offenen Nische)."""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import check_closed as CC  # noqa: E402

HOLZ, TIEF = "door_frame_normal_a", "door_frame_locked_a"
# Tuer, Rahmen, Schwenk von bis (Grad) - so weit geht sie im Spiel oder im Musterraum auf
TUEREN = [("door_normal", HOLZ, -90, 90), ("door_locked", TIEF, -80, 0), ("door_boss", "door_frame_boss_a", -90, 90),
          ("door_merchant", HOLZ, -90, 90), ("door_loot", HOLZ, -90, 90), ("door_gate", TIEF, -85, 0)]
# Warum Eisen- und Gittertuer nur in ihrem Rahmen und nur nach -z aufgehen: Hier MUSS der Schwenk Schnitte melden
VERBOTEN = [("door_locked", HOLZ, -80, 0), ("door_locked", TIEF, 0, 80), ("door_gate", HOLZ, -85, 0)]
WEG = ("lock", "padlock", "shackle", "bail")                 # verschwindet mit dem Aufschliessen
RIEGELWEG = 0.13                                             # so weit zieht sich der Riegel der Gittertuer zurueck


def laden(pfad):
    """{Knoten: (Verschiebung in Weltlage, Dreiecke n x 3 x 3 in Knotenlage, Elternknoten)}"""
    js, blob = CC.read_glb(pfad)
    eltern = {c: i for i, n in enumerate(js["nodes"]) for c in n.get("children", [])}
    aus = {}
    for i, n in enumerate(js["nodes"]):
        if "mesh" not in n:
            continue
        T, k = np.zeros(3), i
        while k is not None:
            T += np.array(js["nodes"][k].get("translation", (0, 0, 0)))
            k = eltern.get(k)
        tri = []
        for p in js["meshes"][n["mesh"]]["primitives"]:
            pos = np.array(CC.accessor(js, blob, p["attributes"]["POSITION"]), float)
            idx = [r[0] for r in CC.accessor(js, blob, p["indices"])] if "indices" in p else range(len(pos))
            tri.append(pos[np.array(list(idx))].reshape(-1, 3, 3))
        e = eltern.get(i)
        aus[n["name"]] = (T, np.concatenate(tri), js["nodes"][e]["name"] if e is not None else None)
    return aus


def schnitte(A, B, eps=1e-4):
    """Punkte, an denen Kanten von A die Dreiecke von B echt durchstossen (Beruehren zaehlt nicht)."""
    P = np.concatenate([A[:, i] for i in range(3)])
    D = np.concatenate([A[:, (i + 1) % 3] for i in range(3)]) - P
    e1, e2 = B[:, 1] - B[:, 0], B[:, 2] - B[:, 0]
    N = np.cross(e1, e2)
    lang = np.linalg.norm(N, axis=1)
    gut = lang > 1e-10
    B, e1, e2, N, lang = B[gut], e1[gut], e2[gut], N[gut], lang[gut]
    n = N / lang[:, None]
    d0 = P @ n.T - (n * B[:, 0]).sum(1)
    d1 = (P + D) @ n.T - (n * B[:, 0]).sum(1)
    i, j = np.nonzero((d0 * d1 < 0) & (np.minimum(abs(d0), abs(d1)) > eps))
    if not len(i):
        return np.zeros((0, 3))
    t = d0[i, j] / (d0[i, j] - d1[i, j])
    Q = P[i] + t[:, None] * D[i]
    w = Q - B[j, 0]
    v = (np.cross(w, e2[j]) * N[j]).sum(1) / lang[j] ** 2
    u = (np.cross(e1[j], w) * N[j]).sum(1) / lang[j] ** 2
    return Q[(u > 1e-3) & (v > 1e-3) & (u + v < 1 - 1e-3)]


def gedreht(T, tri, grad):
    a = np.radians(grad)
    R = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]])
    return tri @ R.T + T


def offen(T, auge, x0, x1, y1, s=0.002):
    """Raster in der Tuerebene z = 0: wahr, wo kein Dreieck zwischen Auge und unendlich liegt."""
    nx, ny = int((x1 - x0) / s), int(y1 / s)
    M = np.zeros((ny, nx), bool)
    e = np.array(auge, float)
    Q = e[:2] + (T[:, :, :2] - e[:2]) * (-e[2] / (T[:, :, 2] - e[2]))[:, :, None]
    for a, b, c in Q:
        d = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(d) < 1e-12:
            continue
        lo, hi = np.minimum(np.minimum(a, b), c), np.maximum(np.maximum(a, b), c)
        i0, i1 = max(int((lo[0] - x0) / s - 0.5), 0), min(int((hi[0] - x0) / s + 1), nx)
        j0, j1 = max(int(lo[1] / s - 0.5), 0), min(int(hi[1] / s + 1), ny)
        if i0 >= i1 or j0 >= j1:
            continue
        X, Y = np.meshgrid(x0 + (np.arange(i0, i1) + 0.5) * s, (np.arange(j0, j1) + 0.5) * s)
        u = ((b[0] - X) * (c[1] - Y) - (b[1] - Y) * (c[0] - X)) / d
        v = ((c[0] - X) * (a[1] - Y) - (c[1] - Y) * (a[0] - X)) / d
        M[j0:j1, i0:i1] |= (u >= -1e-9) & (v >= -1e-9) & (u + v <= 1 + 1e-9)
    return ~M


def rollen(tri, grad):
    """Um die z-Achse des Drehpunkts; positiv = gegen den Uhrzeiger von vorn."""
    a = np.radians(grad)
    R = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
    return tri @ R.T


def stellung(F, tuer, grad, riegel=1.0, versatz=0.0, ohne=()):
    """{Knoten: Dreiecke in Weltlage}. grad: Oeffnung; riegel: 0 verriegelt bis 1 frei (Riegel haengt bzw. ist zurueck)."""
    aus = {}
    for name, (T, tri, _) in F.items():
        if name in ohne:
            continue
        if name == "pintle":                                 # der Kloben steckt im Stein
            aus[name] = tri + T
            continue
        links = name == "leaf_b"
        achse = F["leaf_b" if links else "leaf" if "leaf" in F else "leaf_a"][0]
        t = tri
        if name == "bolt":
            t = tri + np.array((RIEGELWEG * riegel, 0, 0)) if tuer == "door_gate" else rollen(tri, 90 * riegel)
        aus[name] = gedreht(achse + np.array((-versatz if links else versatz, 0, 0)), t + T - achse, -grad if links else grad)
    return aus


def alle(a, b):
    return np.concatenate([schnitte(a, b), schnitte(b, a)])


def schwenk(F, tuer, stein, von, bis, versatz=0.0):
    """[(Teil gegen Teil, Grad, Schnitte, Ort)] in Schritten von 1 Grad."""
    orte = []
    for grad in range(von, bis + 1):
        W = stellung(F, tuer, float(grad), 1.0, versatz, WEG if grad or tuer not in ("door_locked",) else ())
        paare = [(n + "/Rahmen", alle(W[n], stein)) for n in W if n != "pintle"]
        if "pintle" in W:
            q = alle(W["leaf"], W["pintle"])
            d = np.hypot(q[:, 0] - F["leaf"][0][0], q[:, 2] - F["leaf"][0][2])
            paare.append(("leaf/Kloben", q[d > 0.0285]))     # der Zapfen steckt im Auge, das ist gewollt
        if "leaf_b" in W:
            paare.append(("Fluegel/Fluegel", alle(np.concatenate([W[n] for n in W if n != "leaf_b"]), W["leaf_b"])))
        orte += [(a, grad, len(q), q.mean(0).round(2).tolist()) for a, q in paare if len(q)]
    return orte


def entriegeln(F):
    """Der Riegel der Beuteraumtuer schwenkt um den rechten Zapfen nach unten: [(Fluegel, Grad, Schnitte)]"""
    orte = []
    for g in range(0, 91, 2):
        W = stellung(F, "door_loot", 0.0, g / 90, ohne=WEG)
        orte += [(n, g, len(q)) for n in ("leaf_a", "leaf_b") for q in (alle(W["bolt"], W[n]),) if len(q)]
    return orte


def sitz(F, a, b):
    """Kleinster Abstand (m) in z zwischen Beschlag a und dem, was ihn traegt (b)."""
    A, B = F[a][1] + F[a][0], F[b][1] + F[b][0]
    lo, hi = A.reshape(-1, 3).min(0), A.reshape(-1, 3).max(0)
    m = np.all(B[:, :, :2].min(1) <= hi[:2], 1) & np.all(B[:, :, :2].max(1) >= lo[:2], 1) & (B[:, :, 2].max(1) <= hi[2])
    return A[:, :, 2].min() - B[m][:, :, 2].max()


SITZ = [("door_loot", "bolt", "leaf_a"), ("door_loot", "padlock", "leaf_a"), ("door_loot", "shackle", "bolt"),
        ("door_gate", "lockcase", "leaf"), ("door_gate", "padlock", "lockcase"), ("door_gate", "bail", "bolt"),
        ("door_gate", "bolt", "lockcase")]


def licht(ordner, s=0.002):
    for tuer, rahmen, _, _ in TUEREN:
        if tuer == "door_gate":                              # durch ein Gitter sieht man immer
            continue
        teile = {**laden(os.path.join(ordner, rahmen + ".glb")), **laden(os.path.join(ordner, tuer + ".glb"))}
        T = np.concatenate([tri + T for name, (T, tri, _) in teile.items() if name not in WEG])
        b, h = (0.98, 5.15) if "boss" in tuer else (0.87, 3.3)
        for auge in ((0, 1.6, -2.5), (0.7, 1.6, -2.5), (-0.7, 1.6, -2.5), (0, 1.6, -6)):
            M = offen(T, auge, -b, b, h, s) * s * s * 1e4
            y = (np.arange(len(M)) + 0.5) * s
            print("%-12s Auge %-16s offen %6.1f cm2 | unten %.1f | oben %.1f | Rest %.1f"
                  % (tuer, auge, M.sum(), M[y < 0.03].sum(), M[y > 1.9].sum(), M[(y >= 0.03) & (y <= 1.9)].sum()))


def main():
    if "--licht" in sys.argv:
        return licht(sys.argv[1])
    ordner, versatz = sys.argv[1], 0.04 if "--gegenprobe" in sys.argv else 0.0
    lade = lambda n: laden(os.path.join(ordner, n + ".glb"))      # noqa: E731
    for tuer, rahmen, von, bis in TUEREN + ([] if versatz else VERBOTEN):
        stein = np.concatenate([tri + T for T, tri, _ in lade(rahmen).values()])
        lo, hi = stein.reshape(-1, 3).min(0), stein.reshape(-1, 3).max(0)
        vorn = stein[np.all(np.abs(stein[:, :, 2] - 1.0) < 1e-5, 1)]
        flaeche = np.linalg.norm(np.cross(vorn[:, 1] - vorn[:, 0], vorn[:, 2] - vorn[:, 0]), axis=1).sum() / 2
        orte = schwenk(lade(tuer), tuer, stein, von, bis, versatz)
        print("%-13s in %s %d..%d Grad: %d Schnitte%s | Rahmen %s .. %s | Stirn in z=1: %.2f m2"
              % (tuer, rahmen, von, bis, sum(o[2] for o in orte), " (gewollt)" if (tuer, rahmen, von, bis) in VERBOTEN else "",
                 lo.round(3).tolist(), hi.round(3).tolist(), flaeche))
        for o in orte[:4]:
            print("     ", *o)
    if versatz:
        return
    print("Beuteraum entriegeln 0..90 Grad: %d Schnitte" % sum(o[2] for o in entriegeln(lade("door_loot"))))
    for tuer, a, b in SITZ:
        print("%s: %s auf %s, Abstand %.1f mm" % (tuer, a, b, sitz(lade(tuer), a, b) * 1000))


if __name__ == "__main__":
    main()
