"""Archiv #1810, aus tools/models/wall_tile_shapes.py (Stand 34014b5a): der Speierkopf aus Probe #1517. Nicht lauffaehig allein."""


# ====================================================================================================== 5 Wasserspeier
def wasserspeier(wand):
    D = 0.25
    a, y0, ys, c, br = 0.34375, 1.75, 2.1875, 0.10, 0.09375
    innen = bogen(a, ys, c, 4)
    aussen = bogen(a + br, ys, c, 4)
    loch = [(a, y0)] + innen + [(-a, y0)]
    k = KB.Kachel()
    k.platte("wand", (-0.5, 0.0, 0.5, 2.75), [KB.Tasche(loch, D)])
    maler = basis_maler(k, wand)
    grund = KB.maler_wand(wand)

    def front(t):
        grund(t)
        # nasser Streifen unter dem Speier: nach unten schmaler werdend, unregelmaessiger Rand, zwei dunkle Bahnen
        unten = t.y < 1.64
        rand = 0.17 - 0.05 * np.clip((1.64 - t.y) / 1.6, 0, 1) + 0.05 * t.rauschen(6.0, 23, streck=(1.0, 3.0, 1.0))
        nass = unten & (np.abs(t.x) < rand)
        t.stufe[nass] -= 2.0
        kern = nass & ((np.abs(t.x + 0.035 + 0.02 * np.sin(t.y * 6.0)) < 1.6 * PX)
                       | (np.abs(t.x - 0.06 - 0.015 * np.sin(t.y * 4.3)) < 1.0 * PX))
        t.stufe[kern] -= 2.0
        t.stufe[unten & (t.y < 0.16) & (np.abs(t.x) < rand * 1.4)] -= 2.0             # Lache am Fuss

    maler.update({"wand": front, "laib": nischenlaib(D, 7.4, 9.0), "grund": nischengrund(1.6)})
    for i in range(len(innen) - 1):
        vieleck_prisma(k, [innen[i], aussen[i], aussen[i + 1], innen[i + 1]], -S / 2, S / 2, "bogen", daten=i)
    maler["bogen"] = keilstein_maler(innen, aussen, ys)
    for x0, x1 in ((-a - br, -a), (a, a + br)):
        quader(k, x0, x1, y0, ys, -S / 2, S / 2, "werk")
    quader(k, -a - br - S / 2, a + br + S / 2, y0 - 0.125, y0, -S, S, "werk")        # Sohlbank

    def ring_z(z, yc, rx, ry_o, ry_u):
        return [(rx * math.cos(w), yc + (ry_o if math.sin(w) > 0 else ry_u) * math.sin(w), z)
                for w in (math.radians(d) for d in (270, 325, 20, 65, 115, 160, 215))]

    yk = 2.14
    ab_kopf = len(k.flaechen)
    PF.loft(k, [ring_z(-0.20, yk - 0.01, 0.15, 0.15, 0.17), ring_z(-0.10, yk + 0.02, 0.155, 0.13, 0.11),
                ring_z(0.0, yk + 0.03, 0.140, 0.115, 0.065), ring_z(0.09, yk, 0.085, 0.075, 0.040),
                ring_z(0.21, yk - 0.008, 0.068, 0.052, 0.030), ring_z(0.25, yk + 0.01, 0.050, 0.038, 0.020)],
            "tier", "kopf")
    # Unterkiefer, weit offen, darueber die Zunge als Rinne
    PF.loft(k, [ring_z(-0.14, yk - 0.17, 0.11, 0.045, 0.045), ring_z(0.05, yk - 0.215, 0.085, 0.030, 0.035),
                ring_z(0.19, yk - 0.200, 0.052, 0.022, 0.028)], "tier", "kiefer")
    PF.loft(k, [ring_z(-0.10, yk - 0.14, 0.048, 0.018, 0.018), ring_z(0.12, yk - 0.180, 0.040, 0.014, 0.014),
                ring_z(0.27, yk - 0.150, 0.026, 0.010, 0.010)], "zunge", "zunge")
    quader(k, -0.08, 0.08, yk - 0.19, yk - 0.015, -0.20, -0.02, "maul")               # Rachen
    for x in (-0.052, 0.052):                                                          # Reisszaehne
        k.drehkoerper([(0.0, 0.0), (0.020, 0.0), (0.0, 0.085)], 4, lage(x, yk - 0.02, 0.18, nick=180), "zahn",
                      PF.neu("zahn"))
        k.drehkoerper([(0.0, 0.0), (0.016, 0.0), (0.0, 0.060)], 4, lage(x * 0.85, yk - 0.195, 0.16), "zahn",
                      PF.neu("zahn"))
    for s in (-1, 1):
        spiegel = (lambda pts: pts) if s > 0 else (lambda pts: pts[::-1])
        # schwere Brauen
        vieleck_prisma(k, spiegel([(s * 0.012, yk + 0.075), (s * 0.150, yk + 0.155), (s * 0.160, yk + 0.110),
                                   (s * 0.030, yk + 0.050)]), -0.03, 0.065, "tier", daten=7)
        # Hoerner: erst nach aussen, dann nach oben und vorn gebogen
        k.rohr([Vector(p) for p in ((s * 0.085, yk + 0.11, -0.04), (s * 0.20, yk + 0.19, -0.05),
                                    (s * 0.255, yk + 0.31, -0.02), (s * 0.215, yk + 0.43, 0.04))],
               [0.045, 0.034, 0.022, 0.006], 4, "horn", PF.neu("horn"))
        # kleine seitliche Ohren
        vieleck_prisma(k, spiegel([(s * 0.13, yk - 0.01), (s * 0.255, yk + 0.035), (s * 0.13, yk + 0.065)]),
                       -0.10, -0.06, "tier", daten=3)
    # den ganzen Kopf samt Hoernern zum Betrachter neigen: der Speier schaut von oben herab
    drehpunkt = Vector((0.0, yk, -0.12))
    m = Matrix.Translation(drehpunkt) @ Matrix.Rotation(math.radians(17), 4, "X") @ Matrix.Scale(1.14, 4) @ Matrix.Translation(-drehpunkt)
    for f in k.flaechen[ab_kopf:]:
        f["mal"] = [p.copy() for p in f["pts"]]
        f["pts"] = [m @ p for p in f["pts"]]
    anker = m @ Vector((0.0, yk - 0.15, 0.27))
    for s in (-1, 1):
        spiegel = (lambda pts: pts) if s > 0 else (lambda pts: pts[::-1])
        # Vorderbeine mit Klauen auf der Sohlbank
        k.rohr([Vector(p) for p in ((s * 0.11, yk - 0.13, -0.17), (s * 0.225, yk - 0.24, -0.08),
                                    (s * 0.205, y0 + 0.03, 0.005))], [0.060, 0.047, 0.040], 4, "tier",
               PF.neu("bein"))
        quader(k, min(s * 0.14, s * 0.27), max(s * 0.14, s * 0.27), y0, y0 + 0.06, -0.06, 0.085, "klaue", daten=s + 1)
        for j in range(3):
            x = s * (0.16 + j * 0.045)
            quader(k, x - 0.016, x + 0.016, y0 - 0.055, y0 + 0.035, 0.062, 0.105, "klaue", daten=4 + j)
        # Fledermausfluegel als Relief vor dem Bogen
        sch, ell, t1, t2, t3 = ((s * 0.19, yk - 0.09), (s * 0.29, yk + 0.14), (s * 0.495, yk + 0.30),
                                (s * 0.475, yk - 0.02), (s * 0.37, yk - 0.22))
        for i, dreieck in enumerate(([sch, t3, ell], [ell, t3, t2], [ell, t2, t1])):
            vieleck_prisma(k, spiegel(dreieck), 0.027 + 0.002 * i, 0.044 + 0.002 * i, "fluegel", daten=i)
        for von, nach, r0 in ((sch, ell, 0.026), (ell, t1, 0.020), (ell, t2, 0.016), (ell, t3, 0.016)):
            k.rohr([Vector((von[0], von[1], 0.052)), Vector((nach[0], nach[1], 0.050))], [r0, 0.007], 4, "horn",
                   PF.neu("fluegel"))

    def tier(t):
        s = np.full(t.n, 12.6)
        s += 0.8 * (t.rauschen(9.0, 33) > 0.25) - 1.0 * (t.rauschen(14.0, 34) > 0.4)
        s -= 2.4 * (t.ny < -0.4)
        auge = (np.abs(np.abs(t.x) - 0.072) < 0.032) & (np.abs(t.y - (yk + 0.046)) < 0.024) & (t.z > -0.05)
        s[auge] = 1.0
        s[(np.abs(np.abs(t.x) - 0.064) < 0.8 * PX) & (np.abs(t.y - (yk + 0.046)) < 0.8 * PX) & (t.z > -0.05)] = 13.5
        nase = (np.abs(np.abs(t.x) - 0.022) < 1.3 * PX) & (np.abs(t.y - (yk + 0.02)) < 1.3 * PX) & (t.z > 0.2)
        s[nase] = 3.0
        runzel = (np.abs(np.mod(t.z, 0.050)) < 1.1 * PX) & (t.y > yk + 0.02) & (t.ny > 0.3) & (t.z > 0.06)
        s[runzel] -= 2.6
        lippe = (np.abs(t.y - (yk - 0.035)) < 1.1 * PX) & (t.z > 0.02) & (np.abs(t.ny) < 0.6)
        s[lippe] -= 3.4
        t.setzen(None, "Stein", s)

    def fluegel(t):
        s = np.full(t.n, 9.6) + 0.7 * (t.rauschen(10.0, 35) > 0.25) - 0.8 * (t.rauschen(15.0, 36) > 0.4)
        s[np.abs(t.x) > 0.40] -= 1.0
        t.setzen(None, "Stein", s)

    maler.update({"tier": tier, "maul": lambda t: t.setzen(None, "Stein", 0.4),
                  "zahn": lambda t: t.setzen(None, "Stein", 14.0), "horn": werkstein(11.0, 0),
                  "zunge": werkstein(7.4, 0), "klaue": werkstein(11.6, 0), "fluegel": fluegel})
    return k, maler, {"spout_anchor": tuple(anker)}
