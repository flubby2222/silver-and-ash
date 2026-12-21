# Hinterer Teil der Beschlaege je Entwurf (wird von griff_entwuerfe.py in dessen Namensraum ausgefuehrt).
GUARD = {
    "B": [(-0.010, 0.038), (-0.024, 0.031), (-0.031, 0.019), (-0.032, 0.008), (-0.0295, 0.0005), (-0.0285, -0.001)],
    "C": [(-0.010, 0.038), (-0.025, 0.032), (-0.033, 0.022), (-0.035, 0.012), (-0.032, 0.005), (-0.031, 0.0025)],
    "D": [(-0.010, 0.038), (-0.025, 0.030), (-0.033, 0.018), (-0.035, 0.006), (-0.0335, -0.0025), (-0.0315, -0.0065)],
}


def _rear(v):
    def f(part):
        st = VARIANTS[v]["st"]
        # Kolbenkappe aus Silber: zwei Ringe ueber dem Knauf-Schnitt, nach aussen (entlang der Griffrichtung) verschoben
        s0, s1 = st[0], st[1]
        dz, dy = (s0[0] + s0[2]) / 2 - (s1[0] + s1[2]) / 2, (s0[1] + s0[3]) / 2 - (s1[1] + s1[3]) / 2
        n = math.hypot(dz, dy)
        dz, dy = dz / n, dy / n
        rings = [ring_of(s0, 1.07, (-dz * 0.012, -dy * 0.012)), ring_of(s0, 1.07, (0, 0)),
                 ring_of(s0, 0.85, (dz * 0.004, dy * 0.004))]
        part.loft(rings, "silver", flat_end=True)
        mz, my = (s0[0] + s0[2]) / 2 + dz * 0.004, (s0[1] + s0[3]) / 2 + dy * 0.004
        part.spike(C(0, my, mz), C(0, my + dy * 0.010, mz + dz * 0.010 - 0.004), 0.005, "silver")
        # Seitenplatten wie bisher (Lage unveraendert)
        x = -0.0115
        pts = [C(x, -0.003, -0.004), C(x, 0.003, 0.0), C(x, 0.004, 0.024), C(x, -0.001, 0.032), C(x, -0.005, 0.016)]
        part.prism(pts, (0.0015, 0, 0), "silver")
        x = 0.0115
        pts = [C(x, -0.004, -0.002), C(x, 0.004, 0.0), C(x, 0.006, 0.026), C(x, -0.002, 0.032), C(x, -0.005, 0.012)]
        part.prism(pts, (-0.0015, 0, 0), "silver")
        # Abzugsbuegel dem Griff folgend, Abzug
        guard = [C(0, y, z) for y, z in GUARD[v]]
        part.loft(tube(guard, [(0.0028, 0.0022, 0.0022)] * len(guard), 4, ref_up=V(1, 0, 0)), "silver")
        part.prism([C(-0.002, -0.009, 0.0175), C(-0.002, -0.0215, 0.0145), C(-0.002, -0.0225, 0.0115), C(-0.002, -0.0185, 0.0115),
                    C(-0.002, -0.009, 0.0125)], (0.004, 0, 0), "steel")
    return [f]


for _v in "BCD":
    REAR[_v] = (lambda v=_v: _rear(v))
