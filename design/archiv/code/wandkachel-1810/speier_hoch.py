"""Archiv #1810, aus tools/models/wall_tiles.py (Stand 34014b5a): die Kachel "gargoyle" vor der Betenden. Nicht lauffaehig allein."""


# ====================================================================================================== Speier hoch
def speier_hoch(wand):
    D, a, sohle, ys, c, br = 0.375, 0.75, 3.5, 4.375, 0.25, 0.125
    mass, dreh_alt, dreh_neu = 1.75, Vector((0.0, 2.14, -0.20)), Vector((0.0, 4.44, -0.34))
    spreizen = 1.14                                       # Fluegel zusaetzlich breiter: der Umriss traegt aus 9 m
    k = KB.Kachel()
    k.platte("wand", (-1.0, 3.0, 1.0, 5.5), [KB.Tasche(spitznische(0.0, a, sohle, ys, c, 6), D)])
    maler = basis(k, wand)
    grund = KB.maler_wand(wand)

    def front(t):
        grund(t)
        rand = 0.20 - 0.10 * np.clip((3.25 - t.y) / 0.25, 0, 1) + 0.05 * t.rauschen(6.0, 23, streck=(1.0, 3.0, 1.0))
        nass = (t.y < 3.25) & (t.y > 3.04) & (np.abs(t.x) < rand)
        t.stufe[nass] -= 2.0

    maler.update({"wand": front, "laib": nischenlaib(D, 6.6, 8.4), "grund": nischengrund(0.8)})
    keilsteine(k, maler, a, ys, c, br, 6, z=S)
    for x0, x1 in ((-a - br, -a), (a, a + br)):
        quader(k, x0, x1, sohle, ys, -S / 2, S, "werk")
    # Kragstein in drei Stufen
    quader(k, -a - br - S / 2, a + br + S / 2, sohle - 0.125, sohle, -S, S * 1.5, "werk")
    quader(k, -0.40, 0.40, sohle - 0.005, sohle + 0.25, -D, 0.30, "werk")
    quader(k, -0.30, 0.30, sohle - 0.24, sohle - 0.12, -S, 0.20, "werk")
    quader(k, -0.18, 0.18, sohle - 0.375, sohle - 0.23, -S, 0.11, "werk")
    # das Tier aus Runde 1, groesser; die Maler rechnen in dessen alten Koordinaten weiter
    alt, maler_alt, _ = R1.wasserspeier(wand)
    tags = ("tier", "maul", "zahn", "horn", "zunge", "klaue", "fluegel")
    koerper, stufig = {}, lambda p: dreh_neu + (p - dreh_alt) * mass
    for f in alt.flaechen:
        if f["tag"] not in tags:
            continue
        if f["k"] not in koerper:
            koerper[f["k"]] = k.neu()
        neu = dict(f, k=koerper[f["k"]])
        neu["mal"] = [p.copy() for p in f.get("mal", f["pts"])]
        neu["pts"] = [stufig(p) for p in f["pts"]]
        massfeld = mass
        if f["tag"] == "fluegel" or str(f["feld"][1]).startswith("fluegel"):
            for p in neu["pts"]:
                p.x *= spreizen
            massfeld = mass * 1.12
        if f["feld"][0] != "flach":
            neu["uv"] = [(u * massfeld, v * massfeld) for u, v in f["uv"]]
            neu["feld"] = (f["feld"][0], "r2" + f["feld"][1])
        k.flaechen.append(neu)
    maler.update({t: maler_alt[t] for t in tags})
    return k, maler, None
