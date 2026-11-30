"""Prueft, dass Griff und Klinge (Stiel und Kopf, Schaft und Lauf) jeder Waffe ohne Hand auf einer Achse liegen
(Art Bible, Regel 21 "Ein Stiel mit Kopf ist gerade"; Issue #841, Messung aus dem Probestueck zu #840).

Anlass: Die Silberklinge war in ihrer Datei fuer die Hand um 25 Grad zwischen Parierstange und Klinge geknickt. In der
Hand ist das die abgenommene Haltung; ueberall, wo dieselbe Datei ohne Aermel gezeigt wurde (HUD, Inventar, Beute), sah
man einen abgeknickten Griff. Seitdem gibt es fuer diese Ansichten eine eigene, gerade Datei (blade_whole.glb), und
dieses Skript haelt fest, dass sie und alle anderen Waffen ohne Hand gerade bleiben.

Je .glb: Das Netz wird in zusammenhaengende Teile zerlegt (Ecken gleicher Lage zusammengelegt). Fuer jedes Teil wird
die Hauptachse bestimmt (die Richtung seiner groessten Ausdehnung). Die Tabelle WAFFEN nennt je Datei zwei Teile ueber
einen Punkt in ihrer Naehe; der Winkel zwischen ihren Hauptachsen darf hoechstens TOLERANZ Grad vom erwarteten Winkel
abweichen. Erwartet ist 0 (gerade), ausser bei blade.glb: Das ist die Datei fuer die Hand, dort sind 25 Grad die
abgenommene Haltung - die Zeile haelt fest, dass der Knick dort Absicht ist und nirgends sonst.

Eine allgemeine Regel ohne Tabelle geht nicht: Der Griff der Pistole steht zu Recht schraeg, der Bogen der Armbrust
quer, die Parierstange quer zur Klinge.

Aufruf (normales Python 3, aus dem Repository-Wurzelverzeichnis):
    python tools/models/achsen.py                       die Waffen der Tabelle, mit Urteil
    python tools/models/achsen.py -v                    dazu jedes Teil mit Laenge, Mitte und Achse
    python tools/models/achsen.py <modell.glb> [...]    nur messen (alle Teile), ohne Urteil
    python tools/models/achsen.py --models <ordner>     die Waffen der Tabelle aus einem anderen Ordner (fuer die Gegenprobe)
Rueckgabewert 1, wenn eine Waffe der Tabelle nicht gerade ist oder ein genanntes Teil fehlt.

Die Pruefung laeuft mit den Tests (AchsenScriptTests): einmal ueber die Modelle des Spiels, einmal ueber eine Kopie, in
der die Klinge von blade_whole.glb um 8 Grad gegen den Griff gedreht ist - die muss am Winkel scheitern.
"""

import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from check_closed import accessor, read_glb  # noqa: E402

MODELS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "assets", "models")
TOLERANZ = 2.0          # Grad: so weit darf der Winkel vom erwarteten abweichen (Wurfmesser: 0,8; Pistole: 1,3)
NAEHE = 0.03            # Meter: so nah muss die Mitte eines Teils am genannten Punkt liegen
LAENGLICH = 1.8         # ein Teil hat nur dann eine Achse, wenn es so viel laenger als breit ist

# Datei -> (Name A, Punkt nahe der Mitte von A, Name B, Punkt nahe der Mitte von B, erwarteter Winkel in Grad).
# Punkte im Raum der Datei (x, y oben, z vorn), in Metern. Neue Waffe ohne Hand: eine Zeile hier.
WAFFEN = {
    "blade_whole.glb": ("Klinge", (0.0, 0.0, 0.155), "Griff", (0.0, 0.0, -0.038), 0.0),
    "blade.glb": ("Klinge", (0.0, 0.064, 0.142), "Griff", (0.0, 0.0, -0.038), 25.0),       # mit Hand: Haltung
    "club.glb": ("Kopf", (0.0, 0.0, 0.180), "Stiel", (0.0, 0.0, 0.052), 0.0),
    "hunters_axe.glb": ("Dorn", (0.0, 0.0, 0.386), "Stiel", (0.0, 0.0, 0.074), 0.0),
    "pistol.glb": ("Lauf", (0.0, 0.013, 0.156), "Schaft", (0.0, -0.009, 0.142), 0.0),
    "stake_crossbow_loaded.glb": ("Pflock", (0.0, 0.026, 0.042), "Schaft", (0.0, 0.004, 0.015), 0.0),
    "throwing_knife.glb": ("Klinge", (0.0, 0.003, 0.098), "Griff", (0.0, 0.0, -0.060), 0.0),
    "whip_rest.glb": ("Griffkopf", (0.0, 0.0, 0.355), "Griff", (0.0, 0.0, 0.073), 0.0),
}


# --- kleine Matrizenrechnung (ohne NumPy, damit das Skript ueberall laeuft) -------------------------------------------

def mat_mul(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]


def node_matrix(node):
    """Die Matrix eines glTF-Knotens (Spaltenvektoren): matrix oder Verschiebung * Drehung * Massstab."""
    if "matrix" in node:
        m = node["matrix"]
        return [[m[c * 4 + r] for c in range(4)] for r in range(4)]
    tx, ty, tz = node.get("translation", (0.0, 0.0, 0.0))
    x, y, z, w = node.get("rotation", (0.0, 0.0, 0.0, 1.0))
    sx, sy, sz = node.get("scale", (1.0, 1.0, 1.0))
    r = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
         [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
         [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]
    return [[r[0][0] * sx, r[0][1] * sy, r[0][2] * sz, tx],
            [r[1][0] * sx, r[1][1] * sy, r[1][2] * sz, ty],
            [r[2][0] * sx, r[2][1] * sy, r[2][2] * sz, tz],
            [0.0, 0.0, 0.0, 1.0]]


def lade(path):
    """Alle Dreiecke der Datei im Raum der Datei, Ecken gleicher Lage zusammengelegt: (Punkte, Dreiecke)."""
    js, blob = read_glb(path)
    parent = {}
    for i, node in enumerate(js["nodes"]):
        for child in node.get("children", ()):
            parent[child] = i
    pts, tris, index = [], [], {}
    for i, node in enumerate(js["nodes"]):
        if "mesh" not in node:
            continue
        world = node_matrix(node)
        up = i
        while up in parent:
            up = parent[up]
            world = mat_mul(node_matrix(js["nodes"][up]), world)
        for prim in js["meshes"][node["mesh"]]["primitives"]:
            pos = accessor(js, blob, prim["attributes"]["POSITION"])
            idx = [int(r[0]) for r in accessor(js, blob, prim["indices"])] if "indices" in prim else list(range(len(pos)))
            ids = []
            for x, y, z in pos:
                p = tuple(world[r][0] * x + world[r][1] * y + world[r][2] * z + world[r][3] for r in range(3))
                key = tuple(round(c * 1e5) for c in p)
                if key not in index:
                    index[key] = len(pts)
                    pts.append(p)
                ids.append(index[key])
            flat = [ids[k] for k in idx]
            tris.extend(flat[k:k + 3] for k in range(0, len(flat) - 2, 3))
    return pts, tris


def zusammenhaengend(n, tris):
    """Zerlegt die Ecken in Gruppen, die ueber Dreiecke verbunden sind."""
    parent = list(range(n))

    def find(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a

    for a, b, c in tris:
        ra = find(a)
        parent[find(b)] = ra
        parent[find(c)] = ra
    groups = {}
    for i in range(n):
        groups.setdefault(find(i), []).append(i)
    return list(groups.values())


def eigen(m):
    """Eigenwerte und -vektoren einer symmetrischen 3x3-Matrix (Jacobi-Verfahren), groesster zuerst."""
    a = [row[:] for row in m]
    v = [[1.0 if i == j else 0.0 for j in range(3)] for i in range(3)]
    for _ in range(60):
        p, q = max(((0, 1), (0, 2), (1, 2)), key=lambda pq: abs(a[pq[0]][pq[1]]))
        if abs(a[p][q]) < 1e-18:
            break
        theta = 0.5 * math.atan2(2 * a[p][q], a[q][q] - a[p][p])
        c, s = math.cos(theta), math.sin(theta)
        for k in range(3):
            akp, akq = a[k][p], a[k][q]
            a[k][p], a[k][q] = c * akp - s * akq, s * akp + c * akq
        for k in range(3):
            apk, aqk = a[p][k], a[q][k]
            a[p][k], a[q][k] = c * apk - s * aqk, s * apk + c * aqk
        for k in range(3):
            vkp, vkq = v[k][p], v[k][q]
            v[k][p], v[k][q] = c * vkp - s * vkq, s * vkp + c * vkq
    order = sorted(range(3), key=lambda i: -a[i][i])
    return [a[i][i] for i in order], [[v[k][i] for k in range(3)] for i in order]


def achse(p):
    """Mitte, Hauptachse und Ausdehnung entlang der drei Hauptrichtungen (groesste zuerst) einer Punktmenge."""
    n = len(p)
    c = [sum(q[k] for q in p) / n for k in range(3)]
    d = [[q[k] - c[k] for k in range(3)] for q in p]
    cov = [[sum(r[i] * r[j] for r in d) for j in range(3)] for i in range(3)]
    _, vecs = eigen(cov)
    ext = []
    for a in vecs:
        proj = [sum(r[k] * a[k] for k in range(3)) for r in d]
        ext.append(max(proj) - min(proj))
    ext, vecs = zip(*sorted(zip(ext, vecs), key=lambda e: -e[0]))
    a = list(vecs[0])
    if a[max(range(3), key=lambda k: abs(a[k]))] < 0:
        a = [-x for x in a]
    return c, a, list(ext)


def winkel(a, b):
    return math.degrees(math.acos(min(1.0, abs(sum(x * y for x, y in zip(a, b))))))


def teile(path):
    """Je zusammenhaengendem Teil mit mindestens vier Ecken: (Laenge, quer, Mitte, Achse, Ecken, laenglich)."""
    pts, tris = lade(path)
    rows = []
    for g in zusammenhaengend(len(pts), tris):
        if len(g) < 4:
            continue
        c, a, ext = achse([pts[i] for i in g])
        rows.append((ext[0], ext[1], c, a, len(g), ext[0] >= LAENGLICH * max(ext[1], 1e-9)))
    rows.sort(key=lambda r: -r[0])
    return rows, len(tris)


def zeige(path, rows, count):
    print("== %s: %d Dreiecke" % (os.path.basename(path), count))
    if not rows:
        return
    ref = rows[0][3]
    for length, second, c, a, n, lang in rows:
        print("  Teil %3d Ecken  Laenge %.3f  quer %.3f  Mitte (%+.3f %+.3f %+.3f)  Achse (%+.2f %+.2f %+.2f)  "
              "zum laengsten %5.1f Grad  zu z %5.1f Grad%s"
              % (n, length, second, c[0], c[1], c[2], a[0], a[1], a[2], winkel(a, ref),
                 winkel(a, (0.0, 0.0, 1.0)), "" if lang else "  (nicht laenglich)"))


def finde(rows, punkt):
    """Das laengliche Teil, dessen Mitte dem Punkt am naechsten liegt (hoechstens NAEHE entfernt), sonst None."""
    best = None
    for row in rows:
        if not row[5]:
            continue
        d = math.dist(row[2], punkt)
        if d <= NAEHE and (best is None or d < best[0]):
            best = (d, row)
    return best[1] if best else None


def pruefe(name, rows):
    """Urteil fuer eine Datei der Tabelle: (in Ordnung, Text)."""
    name_a, punkt_a, name_b, punkt_b, soll = WAFFEN[name]
    a, b = finde(rows, punkt_a), finde(rows, punkt_b)
    for teil, wer in ((a, name_a), (b, name_b)):
        if teil is None:
            return False, "%s: Teil '%s' nicht gefunden (kein laengliches Teil nahe dem Punkt der Tabelle)" % (name, wer)
    ist = winkel(a[3], b[3])
    gut = abs(ist - soll) <= TOLERANZ
    absicht = "" if soll == 0.0 else " (Haltung in der Hand, Absicht)"
    return gut, "%-28s %s zu %s: %5.1f Grad, erwartet %4.1f%s" % (name, name_a, name_b, ist, soll, absicht)


def main(argv):
    laut = "-v" in argv
    argv = [a for a in argv if a != "-v"]
    models = MODELS
    if "--models" in argv:
        at = argv.index("--models")
        if at + 1 >= len(argv):
            print("--models braucht einen Ordner.")
            return 2
        models = argv[at + 1]
        argv = argv[:at] + argv[at + 2:]
    paths = argv
    if paths:
        for path in paths:
            zeige(path, *teile(path))
        return 0
    fehler = 0
    for name in WAFFEN:
        path = os.path.join(models, name)
        rows, count = teile(path)
        if laut:
            zeige(path, rows, count)
        gut, text = pruefe(name, rows)
        print("%s %s" % ("OK    " if gut else "FEHLER", text))
        fehler += 0 if gut else 1
    if fehler:
        print("%d Waffe(n) nicht gerade: Griff und Klinge liegen nicht auf einer Achse (Toleranz %.1f Grad)." % (fehler, TOLERANZ))
        return 1
    print("Alle %d Waffen: Griff und Klinge auf einer Achse (Toleranz %.1f Grad)." % (len(WAFFEN), TOLERANZ))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
