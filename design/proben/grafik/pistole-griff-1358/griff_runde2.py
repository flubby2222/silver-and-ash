"""Pistole #1358, Runde 2: Entwurf D (Vogelkopf) mit Anschluss des Griffruecken an die Laufspitze.

Aenderungen gegenueber D aus Runde 1 (Lauf, Vorderschaft, Ladestock, Hahn, Pfanne, Batterie bleiben unveraendert):
  1. Der Griffruecken steigt bis zur hinteren Laufspitze (Station 7 und 8 sowie TAIL), das Holz liegt dort bueendig an ihr.
  2. Die Kolbenkappe umschliesst das Holz als Zwinge (Ringe aus den Stationen des Holzes, 6 % Uebergroesse) und
     laeuft ohne Absatz in den Dorn aus.
  3. Die Seitenplatten liegen am Holz: jede Ecke sitzt auf der Holzflaeche (Ellipse der Station), Rueckseite im Holz.
Ausgabe: runde-2/D2/pistol.glb, pistol_hand.glb, pistol.png, runde-2/pruefung.txt (Vergleich vorn mit D aus Runde 1).
Aufruf: "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python griff_runde2.py
"""
import math
import os

_here = os.path.dirname(os.path.abspath(__file__))
_s = open(os.path.join(_here, "griff_entwuerfe.py"), encoding="utf-8").read()
exec(compile(_s[:_s.index("REAR = {}")], "griff_entwuerfe.py", "exec"), globals())
OUT = os.path.join(HERE, "runde-2")
REAR = {}
exec(open(os.path.join(HERE, "griff_hinten.py"), encoding="utf-8").read())

# --- Stationen D2: die ersten sechs wie D, der Ruecken steigt zur Laufspitze (z 0,0025; y 0,007) ----------------------
TAIL2 = [(0.012, -0.0124, 0.012, 0.0062, 0.0109), (0.030, -0.0120, 0.030, 0.0030, 0.00954)]
VARIANTS["D2"] = dict(name="D Runde 2", st=VARIANTS["D"]["st"][:6] + [
    (0.0100, -0.0150, -0.0060, 0.0032, 0.0108), (0.0115, -0.0130, 0.0045, 0.0074, 0.0108)] + TAIL2)

FORE_RINGS = [(0.012, -0.002, 0.0105, 0.010, 0.006), (0.06, -0.004, 0.009, 0.009, 0.005)]


def surf_x(y, z, st):
    """Halbe Breite des Schaftes an der Stelle (y, z) in der Seitenansicht: groesster Wert aus Hinterschaft (Stationen)
    und unveraendertem Vorderschaft; 0, wenn der Punkt ausserhalb der Silhouette liegt."""
    best = 0.0
    for fz, fy, tz, ty, w in catmull(st, 8):
        cz, cy = tz - fz, ty - fy
        L = math.hypot(cz, cy)
        ez, ey = cz / L, cy / L
        pz, py = z - fz, y - fy
        along = (pz * ez + py * ey) / L * 2 - 1
        perp = abs(-pz * ey + py * ez)
        if abs(along) < 1 and perp < 0.0012:
            best = max(best, w * math.sqrt(1 - along * along))
    (z0, yc0, w0, d0, u0), (z1, yc1, w1, d1, u1) = FORE_RINGS
    if z0 <= z <= 0.06:
        t = (z - z0) / (z1 - z0)
        yc, w, d, u = (yc0 + (yc1 - yc0) * t, w0 + (w1 - w0) * t, d0 + (d1 - d0) * t, u0 + (u1 - u0) * t)
        h = u if y > yc else d
        r = (y - yc) / h
        if abs(r) < 1:
            best = max(best, w * math.sqrt(1 - r * r))
    return best


PLATE = [(-0.0075, -0.004), (-0.0045, -0.002), (-0.0015, 0.0), (-0.0005, 0.012), (-0.001, 0.024), (-0.003, 0.0315),
         (-0.0055, 0.032), (-0.0075, 0.024), (-0.009, 0.016), (-0.0085, 0.006)]


def plate(part, side, st):
    """Seitenplatte: Aussenflaeche 0,0008 ueber dem Holz, Rueckseite 0,0016 im Holz; Ecken folgen der Holzflaeche."""
    pts = []
    dicht = []
    for k, (y, z) in enumerate(PLATE):
        y2, z2 = PLATE[(k + 1) % len(PLATE)]
        dicht += [(y, z), ((y + y2) / 2, (z + z2) / 2)]
    for y, z in dicht:
        x = surf_x(y, z, st)
        pts.append((side * (x + 0.0016), y, z))
    # Spielachsen: C(xr, y, z) -> V(-xr, y, z); Rueckseite zur Mitte hin
    game = [C(*p) for p in pts]
    part.prism([tuple(g) for g in game], (side * 0.0045, 0, 0), "silver")


def cap_d2(part):
    st = VARIANTS["D2"]["st"]
    s0, s1 = st[0], st[1]
    cz, cy = s0[2] - s0[0], s0[3] - s0[1]
    L = math.hypot(cz, cy)
    nz, ny = -cy / L, cz / L
    mid0 = ((s0[0] + s0[2]) / 2, (s0[1] + s0[3]) / 2)
    mid1 = ((s1[0] + s1[2]) / 2, (s1[1] + s1[3]) / 2)
    if (mid0[0] - mid1[0]) * nz + (mid0[1] - mid1[1]) * ny < 0:
        nz, ny = -nz, -ny
    s_in = tuple(a + (b - a) * 0.55 for a, b in zip(s0, s1))
    sh = lambda d: (nz * d, ny * d)
    rings = [ring_of(s_in, 1.06), ring_of(s0, 1.06), ring_of(s0, 1.06, sh(0.004)), ring_of(s0, 0.82, sh(0.0075)),
             ring_of(s0, 0.40, sh(0.011)), ring_of(s0, 0.14, sh(0.0145)), ring_of(s0, 0.05, sh(0.0185))]
    part.loft(rings, "silver", flat_end=True)


def rear_d2(part):
    cap_d2(part)
    st = VARIANTS["D2"]["st"]
    plate(part, -1, st)
    plate(part, 1, st)
    guard = [C(0, y, z) for y, z in GUARD["D"]]
    part.loft(tube(guard, [(0.0028, 0.0022, 0.0022)] * len(guard), 4, ref_up=V(1, 0, 0)), "silver")
    part.prism([C(-0.002, -0.009, 0.0175), C(-0.002, -0.0215, 0.0145), C(-0.002, -0.0225, 0.0115),
                C(-0.002, -0.0185, 0.0115), C(-0.002, -0.009, 0.0125)], (0.004, 0, 0), "steel")


VARIANTS["D2"]["rear"] = [rear_d2]


def main2():
    rects = NS["RECTS"]
    tex = NS["paint_atlas"](rects, NS["PAINTERS"], NS["TEX"], colors=32, seed=5)
    cut = CUT * NS["SCALE"]
    VARIANTS["D"]["rear"] = REAR["D"]()
    res = {"D": run("D", tex, None), "D2": run("D2", tex, None)}
    lines = []
    for name in ("barrel", "cock", "stock", "fittings"):
        a = {t for t in res["D"][name] if all(p[2] >= cut for p in t)}
        b = {t for t in res["D2"][name] if all(p[2] >= cut for p in t)}
        lines.append(f"D2 {name}: Dreiecke vor z={CUT}: D Runde 1 {len(a)}, D2 {len(b)}, gleich: {a == b}")
    for name in ("barrel", "cock"):
        lines.append(f"D2 {name} ganz: gleich wie D Runde 1: {set(res['D'][name]) == set(res['D2'][name])}")
    for v in ("D", "D2"):
        lines.append(f"{v} Dreiecke: " + ", ".join(f"{k} {len(t)}" for k, t in res[v].items())
                     + f" = {sum(len(t) for t in res[v].values())} (ohne Muendungsfeuer und Aermel)")
    open(os.path.join(OUT, "pruefung.txt"), "w", encoding="utf-8").write("\n".join(lines) + "\n")
    print("\n".join(lines))


main2()
