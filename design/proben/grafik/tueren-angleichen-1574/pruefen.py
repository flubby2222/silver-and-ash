"""Misst die angeglichenen Tueren (#1574): Schwenk, Entriegeln, Sitz der Beschlaege, Luecken, Farben.

  <Python mit numpy, etwa das von Blender> pruefen.py <Modellordner> [--gegenprobe]

Erwartet darin auch door_locked.glb, door_frame_normal_a.glb und door_frame_locked_a.glb (Runde 3: vorn Spitzbogen, hinten
offene Nische; Eisen- und Gittertuer oeffnen nur nach -z). --gegenprobe verschiebt die Fluegel um 4 cm zum
Pfosten: dann MUSS der Schwenk Schnitte melden. +Grad oeffnet nach +z (zum Spieler), -Grad nach -z."""
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HIER, "..", "tueren-1574"))
from messen import gedreht, laden, licht, offen, schnitte  # noqa: E402,F401

AUF_GITTER, AUF_EISEN = 85, 80


def rollen(tri, grad):
    """Um die z-Achse des Drehpunkts; positiv = gegen den Uhrzeiger von vorn."""
    a = np.radians(grad)
    R = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
    return tri @ R.T


def stellung(F, art, grad, riegel=1.0, versatz=0.0, ohne=()):
    """{Knoten: Dreiecke in Weltlage}. grad: Oeffnung; riegel: 0 verriegelt bis 1 frei (Riegel haengt bzw. ist zurueck)."""
    aus = {}
    for name, (T, tri, _) in F.items():
        if name in ohne:
            continue
        if art == "door_gate":
            if name == "pintle":
                aus[name] = tri + T
                continue
            achse = F["leaf"][0]
            t = tri + T - achse + (np.array((0.13 * riegel, 0, 0)) if name == "bolt" else 0)
            aus[name] = gedreht(achse + np.array((versatz, 0, 0)), t, grad)
        elif art == "door_locked":
            achse = F["leaf"][0]
            aus[name] = gedreht(achse + np.array((versatz, 0, 0)), tri + T - achse, grad)
        else:
            links = name == "leaf_b"
            achse = F["leaf_b" if links else "leaf_a"][0]
            t = rollen(tri, 90 * riegel) if name == "bolt" else tri
            aus[name] = gedreht(achse + np.array((-versatz if links else versatz, 0, 0)), t + T - achse, -grad if links else grad)
    return aus


def alle(a, b):
    return np.concatenate([schnitte(a, b), schnitte(b, a)])


def schwenk(F, art, stein, grade, versatz=0.0):
    treffer = {}
    for g in grade:
        W = stellung(F, art, float(g), 1.0, versatz, ohne=("padlock", "shackle", "bail", "lock"))
        paare = [(n, "Rahmen", alle(W[n], stein)) for n in W if n != "pintle"]
        if art == "door_gate":
            q = alle(W["leaf"], W["pintle"])
            d = np.hypot(q[:, 0] - F["leaf"][0][0], q[:, 2] - F["leaf"][0][2])
            paare.append(("leaf", "Kloben", q[d > 0.0285]))      # der Zapfen steckt im Auge, das ist gewollt
        elif art != "door_locked":
            rechts = np.concatenate([W[n] for n in W if n != "leaf_b"])
            paare.append(("Fluegel", "Fluegel", alle(rechts, W["leaf_b"])))
        for a, b, q in paare:
            if len(q):
                treffer.setdefault((a, b), []).append((int(g), len(q), q.mean(0).round(2).tolist()))
    return treffer


def zeigen(titel, treffer):
    print("%s: %s" % (titel, "kein Schnitt" if not treffer else ""))
    for (a, b), l in treffer.items():
        print("    %s gegen %s: %d Stellungen (%d bis %d Grad), z. B. %s" % (a, b, len(l), l[0][0], l[-1][0], l[len(l) // 2]))


def main():
    ordner, versatz = sys.argv[1], 0.04 if "--gegenprobe" in sys.argv else 0.0
    lade = lambda n: laden(os.path.join(ordner, n + ".glb"))      # noqa: E731
    stein = {n: np.concatenate([tri + T for T, tri, _ in lade(n).values()]) for n in ("door_frame_normal_a", "door_frame_locked_a")}
    H, B, G, E = lade("door_merchant"), lade("door_loot"), lade("door_gate"), lade("door_locked")
    zeigen("Eisen 0..-80 Grad im neuen Rahmen", schwenk(E, "door_locked", stein["door_frame_locked_a"], range(-AUF_EISEN, 1), versatz))
    zeigen("Haendler -90..+90 Grad im Rahmen der Holztuer", schwenk(H, "door_merchant", stein["door_frame_normal_a"], range(-90, 91), versatz))
    zeigen("Beuteraum -90..0 Grad (vom Spieler weg)", schwenk(B, "door_loot", stein["door_frame_normal_a"], range(-90, 1), versatz))
    zeigen("Beuteraum 0..+90 Grad (zum Spieler)", schwenk(B, "door_loot", stein["door_frame_normal_a"], range(0, 91), versatz))
    zeigen("Gitter 0..-85 Grad im neuen Rahmen", schwenk(G, "door_gate", stein["door_frame_locked_a"], range(-AUF_GITTER, 1), versatz))
    if versatz:
        return
    zeigen("Eisen 0..-80 Grad im Rahmen der Holztuer", schwenk(E, "door_locked", stein["door_frame_normal_a"], range(-AUF_EISEN, 1)))
    zeigen("Eisen 0..+80 Grad (zum Spieler) im neuen Rahmen", schwenk(E, "door_locked", stein["door_frame_locked_a"], range(0, AUF_EISEN + 1)))
    zeigen("Gitter 0..-85 Grad im Rahmen der Holztuer", schwenk(G, "door_gate", stein["door_frame_normal_a"], range(-AUF_GITTER, 1)))
    # Entriegeln: Der Riegel schwenkt um den rechten Zapfen nach unten, frei von Haken, Baendern und Schlagleiste
    t = {}
    for g in range(0, 91, 2):
        W = stellung(B, "door_loot", 0.0, g / 90, ohne=("padlock", "shackle"))
        for n in ("leaf_a", "leaf_b"):
            q = alle(W["bolt"], W[n])
            if len(q):
                t.setdefault(("bolt", n), []).append((g, len(q), q.mean(0).round(2).tolist()))
    zeigen("Beuteraum: Riegel schwenkt 0..90 Grad", t)
    # Sitz: kleinster Abstand der Beschlaege in z zu dem, was sie traegt
    for art, F, paare in (("Beuteraum", B, (("bolt", "leaf_a"), ("padlock", "leaf_a"), ("shackle", "bolt"))),
                          ("Gitter", G, (("lockcase", "leaf"), ("padlock", "lockcase"), ("bail", "bolt"), ("bolt", "lockcase")))):
        for a, b in paare:
            za = (F[a][1] + F[a][0])[:, :, 2].min()
            A3, B3 = F[a][1] + F[a][0], F[b][1] + F[b][0]
            lo, hi = A3.reshape(-1, 3).min(0), A3.reshape(-1, 3).max(0)
            m = np.all(B3[:, :, :2].min(1) <= hi[:2], 1) & np.all(B3[:, :, :2].max(1) >= lo[:2], 1) & (B3[:, :, 2].max(1) <= hi[2])
            print("%s: %s auf %s, Abstand %.1f mm" % (art, a, b, (za - B3[m][:, :, 2].max()) * 1000))
    # Luecken der geschlossenen Holztueren, gemessen wie in tueren-1574 (Luke eigens)
    for name, F in (("Haendler", H), ("Beuteraum", B), ("Eisen", {k: v for k, v in E.items() if k != "lock"})):
        T = np.concatenate([stein["door_frame_locked_a" if name == "Eisen" else "door_frame_normal_a"]] + [tri + T for T, tri, _ in F.values()])
        M = offen(T, (0, 1.6, 6), -0.87, 0.87, 3.3) * 0.002 * 0.002 * 1e4
        y, x = (np.arange(M.shape[0]) + 0.5) * 0.002, (np.arange(M.shape[1]) + 0.5) * 0.002 - 0.87
        L = np.ix_((y > 1.40) & (y < 1.80), (x > 0.05) & (x < 0.70))
        print("%s geschlossen, Auge 6 m davor: offen %.0f cm2, davon Luke %.0f, unter der Tuer %.0f"
              % (name, M.sum(), M[L].sum(), M[y < 0.03].sum()))


if __name__ == "__main__":
    main()
