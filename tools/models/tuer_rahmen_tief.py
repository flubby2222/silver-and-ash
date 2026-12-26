"""Steinrahmen fuer die einfluegeligen Tueren (#1574, Runde 3): vorn genau der Rahmen der Holztuer, hinten offene Nische.

Ein einzelnes, 1,6 m langes Blatt schwenkt oben an den hinteren Spitzbogen an (ab 54 Grad). Deshalb faellt nur der hintere
Bogen weg: Die Nische laeuft mit geradem Sturz und gebrochenen Ecken bis in den Raum durch. Die Vorderseite (+z), der
Anschlagbogen und die Pfosten sind dieselben Flaechen wie bei door_frame_normal. Der Fluegel oeffnet nur nach -z."""
import numpy as np

import tuer_fluegel as FL
import tuer_fluegel_schlank as FS
import tuer_rahmen as RA
import tuer_rahmen_schlank as RS
from tuer_werkzeug import PB, PX, flach, profil
from tuer_rahmen import FASE, FUSS, R_IN, flecken, steinschicht, zufall

STURZ_H = 3.3275                                             # Unterkante des hinteren Sturzes; die Nische ist 3,36 hoch
LAGEN = np.array([0.0, 0.25, 0.75, 1.0, 1.5, 2.0, 2.5, 3.0, STURZ_H, 3.6])


def sturz_vorn():
    return [(FUSS, 0), (FUSS, 2.0), (FUSS, 3.10), (0.845, 3.225), (0.775, STURZ_H), (0.0, STURZ_H)]


def rahmen(netz, kachel):
    """Baut beide Haelften und liefert die Maler; Flaechen der Rueckseite tragen h_ vor Tag und Feld."""
    v, h = PB.Netz(), PB.Netz()
    RS.einzelrahmen(v, RS.spitz_vorn(), FL.P_N, FL.PF_N, FL.NISCHE)
    RS.einzelrahmen(h, sturz_vorn(), FL.P_N, FL.PF_N, FL.NISCHE)
    netz.gruppe("portal_back")
    k = netz.neu()
    for quelle, node in ((h, "portal_back"), (v, "portal_front")):
        for f in quelle.flaechen:
            if f["node"] != node:
                continue
            f = dict(f)
            if node == "portal_back":
                f["k"] = k
                if f["tag"] in ("front", "leibung", "gewaende") or f["feld"] == ("feld", "rueck"):
                    f["tag"] = "h_" + f["tag"]
                    if f["feld"][0] == "feld":
                        f["feld"] = ("feld", "h_" + f["feld"][1])
            netz.flaechen.append(f)
        if node == "portal_back":
            netz.gruppe("portal_front")
            neu = netz.neu()
    for f in netz.flaechen:
        if f["node"] == "portal_front":
            f["k"] = neu
    return maler(kachel)


def maler(kachel):
    m = RS.maler_einzel(kachel, "spitz")
    vorn = np.array(sturz_vorn(), float)

    def abstand(t):
        p, d = np.stack([np.abs(t.x), t.y], 1), np.full(t.n, 9.0)
        for a, b in zip(vorn, vorn[1:]):
            f = np.clip(((p - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
            d = np.minimum(d, np.linalg.norm(p - a - f[:, None] * (b - a), axis=1))
        return d

    def fase(t, d):
        an = t.y > 0.25
        t.stufe[an & (d < FASE)] += 1.6
        t.stufe[an & (d >= FASE) & (d < FASE + PX)] -= 1.4

    def bogensteine(t, s):
        """Scheitrechter Sturz: schraege Stossfugen, in der Mitte der Schlussstein."""
        x = np.abs(t.x)
        for x0, neig in ((0.13, 0.25), (0.42, 0.40), (0.70, 0.55)):
            s[(np.abs(x - x0 - (t.y - STURZ_H) * neig) < 0.6 * PX) & (t.y >= STURZ_H - PX)] = 6.4
        nr = np.searchsorted([0.13, 0.42, 0.70], x)
        return s + (zufall(nr * 5 + 3) - 0.5) * 1.2 * (t.y >= STURZ_H - PX)

    def h_front(t):
        m["front_wand"](t)
        s = steinschicht(t, flecken(t, 11.4), t.y, LAGEN)
        sturz = t.y >= STURZ_H - PX
        s[sturz] = bogensteine(t, flecken(t, 11.6))[sturz]
        s[np.abs(t.x) > 1 - PX] = 6.0
        t.setzen(None, "Stein", s)
        fase(t, abstand(t))

    def h_gewaende(t):
        s = steinschicht(t, flecken(t, 11.4), t.y, LAGEN)
        s[t.y < 0.25] -= 0.8
        s[np.abs(t.x) > 1 - PX] = 6.0
        t.setzen(None, "Stein", s)
        fase(t, abstand(t))

    def h_leibung(t):
        s = steinschicht(t, flecken(t, 10.2), t.y, LAGEN)
        decke = t.ny < -0.8
        s[decke] = flecken(t, 9.6)[decke]
        for x0 in (0.13, 0.42, 0.70):
            s[decke & (np.abs(np.abs(t.x) - x0) < 0.6 * PX)] -= 3.0
        t.setzen(None, "Stein", s)
        fase(t, 1.0 - np.abs(t.z))

    def h_stirn(t):
        t.setzen(None, "Stein", flecken(t, 7.6))
    m["front_wand"] = lambda t: None
    m.update(h_front=h_front, h_gewaende=h_gewaende, h_leibung=h_leibung, h_stirn=h_stirn)
    return m


# ============================================================================================================== Eisentuer
def stufen():
    innen = FS.bogen_hoehe(RA.XC, R_IN, 2.0, 0.875)
    hinten = lambda x: np.interp(np.abs(x), [0, 0.775, 0.845, 0.875, 0.8751], [STURZ_H, STURZ_H, 3.225, 3.10, 0])      # noqa: E731
    return [(0, RS.TIEF, innen), (RS.TIEF, FL.P_N, lambda x: np.where(x < FL.NISCHE, RA.STURZ, 0)), (FL.P_N, 1.0, hinten)]


def eisentuer(n):
    """FS.eisentuer fuer den Rahmen der Holztuer: Dessen Pfosten steht 3 cm weiter aussen, also ist die Dichtleiste an der
    Saeule 3 cm breiter und das Blatt am Schloss 1 cm (hinter dem Gewaende, von vorn kaum zu sehen). Das Blech in der Kerbe
    neben der Saeulenspitze sitzt vorn statt in der Mitte und reicht bis an den Bogen: Weil das Blatt nur nach -z aufgeht,
    wandert es dabei vom Bogen weg. In der Mitte liesse es einen Spalt, den bisher der hintere Rahmen verdeckte."""
    alt = FS.PF_L, FS.stufen_einzel, FS.tafel, FS.kopf, FS.zwickel
    halb = -0.873
    bogen = FS.bogen_hoehe(RA.XC, R_IN, 2.0, 0.875)

    def kopf(px, lang, stufen_, dicke, winkel, stellen):
        weit = px - halb
        return alt[3](px, weit, stufen_, dicke, winkel, [weit if d == lang else d for d in stellen])

    def tafel(netz, aussen, *a, **kw):
        lo = -0.862
        return alt[2](netz, [(halb if abs(x - lo) < 1e-9 else x, y) for x, y in aussen], *a, **kw)

    def zwickel(netz, px, _umriss, tag, kante):
        P = [(px - 0.012, 2.30), (px - 0.105, 2.30), (px - 0.105, float(bogen(px - 0.105)) - 0.022), (px - 0.012, float(bogen(px - 0.012)) - 0.004)]
        profil(netz, P, 0.058, 0.0745, tag, flach(*kante), flach(*kante))
    FS.PF_L, FS.stufen_einzel, FS.tafel, FS.kopf, FS.zwickel = FL.PF_N, lambda art: stufen(), tafel, kopf, zwickel
    try:
        FS.eisentuer(n)
    finally:
        FS.PF_L, FS.stufen_einzel, FS.tafel, FS.kopf, FS.zwickel = alt
