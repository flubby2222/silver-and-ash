"""Misst die Tueren (#1574): Schwenk gegen den Rahmen, Lage der Rahmenstirn in der Wandebene, Aussenmasse.

  <Python mit numpy, etwa das von Blender> messen.py <Modellordner> [--gegenprobe]

--gegenprobe verschiebt jeden Fluegel um 4 cm zum Pfosten: dann MUSS der Schwenk Schnitte melden."""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "..", "tools", "models"))
import check_closed as CC  # noqa: E402

TUEREN = [("door_normal", "door_frame_normal_a", 90), ("door_locked", "door_frame_locked_a", 80), ("door_boss", "door_frame_boss_a", 90)]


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


def main():
    ordner, versatz = sys.argv[1], 0.04 if "--gegenprobe" in sys.argv else 0.0
    for tuer, rahmen, weit in TUEREN:
        R = laden(os.path.join(ordner, rahmen + ".glb"))
        stein = np.concatenate([tri + T for T, tri, _ in R.values()])
        lo, hi = stein.reshape(-1, 3).min(0), stein.reshape(-1, 3).max(0)
        vorn = stein[np.all(np.abs(stein[:, :, 2] - 1.0) < 1e-5, 1)]
        flaeche = np.linalg.norm(np.cross(vorn[:, 1] - vorn[:, 0], vorn[:, 2] - vorn[:, 0]), axis=1).sum() / 2
        F = laden(os.path.join(ordner, tuer + ".glb"))
        treffer, orte = 0, []
        for grad in np.arange(-weit, weit + 1, 5.0):
            teile = {}
            for name, (T, tri, eltern) in F.items():
                if name == "lock" and abs(grad) > 0:          # das Schloss ist weg, sobald die Tuer aufgeht
                    continue
                dreh = F[eltern][0] if eltern in F else T
                s = 1 if dreh[0] >= 0 else -1
                ort = dreh + np.array((s * versatz, 0, 0))
                teile[name] = gedreht(ort, tri + (T - dreh), s * grad)
            for name, W in teile.items():
                q = np.concatenate([schnitte(W, stein), schnitte(stein, W)])
                if len(q):
                    treffer += len(q)
                    orte.append((name, float(grad), len(q), q.mean(0).round(2).tolist()))
            if len(teile) == 2 and "lock" not in teile:
                a, b = teile.values()
                q = np.concatenate([schnitte(a, b), schnitte(b, a)])
                if len(q):
                    treffer += len(q)
                    orte.append(("Fluegel/Fluegel", float(grad), len(q), q.mean(0).round(2).tolist()))
        print("%-12s Schwenk +-%d Grad: %d Schnitte | Rahmen %s .. %s | Stirn in z=1: %.2f m2"
              % (tuer, weit, treffer, lo.round(3).tolist(), hi.round(3).tolist(), flaeche))
        for o in orte[:12]:
            print("     ", *o)


main()
