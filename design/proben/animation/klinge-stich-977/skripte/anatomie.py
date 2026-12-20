"""Anatomie-Messung je Haltung (gleiche Rechnung wie das Spiel, siehe haltung.py).

handgelenk : Winkel zwischen Klingenachse und Verlaengerung des Unterarms (Schulter->Hand), Grad. 0 = gerade.
unterarm   : Drehung des Unterarms gegen die Manschette gegenueber der Ruhe (ForearmTurn), Grad; je groesser, desto
             eher klafft die Manschette hinten auf (Innenflaeche/Textur sichtbar).
hand_im_bild: Anteil der Ecken des Manschettenmunds (vorderer Ring) im Bild (0..1).
Aufruf: python anatomie.py tabelle.csv   -> Zeile je Tick 0..17
"""
import math
import sys

import haltung as h

PIVOT = (0.063, -0.036, -0.126)
ACHSE = (0.0, 0.395, 1.0)     # Klingenachse im Dateiraum (Klinge steigt 22 Grad gegen die Dateiachse z)


def _n(v):
    l = math.sqrt(sum(c * c for c in v))
    return tuple(c / l for c in v)


def _ang(a, b):
    a, b = _n(a), _n(b)
    return math.degrees(math.acos(max(-1.0, min(1.0, sum(x * y for x, y in zip(a, b))))))


def _rot(m, v):
    return tuple(v[0] * m[0][c] + v[1] * m[1][c] + v[2] * m[2][c] for c in range(3))


def _inv_pt(m, p):
    q = tuple(p[c] - m[3][c] for c in range(3))
    return tuple(sum(q[c] * m[r][c] for c in range(3)) for r in range(3))


def messen(p):
    m = h.haltung(p)
    achse = _rot(m, ACHSE)
    hand = h.punkt(m, PIVOT)
    arm = tuple(hand[c] - h.SHOULDER[c] for c in range(3))
    ruhe = h.haltung(h.RUHE)
    d0 = _n(tuple(a - b for a, b in zip(_inv_pt(ruhe, h.SHOULDER), PIVOT)))
    d1 = _n(tuple(a - b for a, b in zip(_inv_pt(m, h.SHOULDER), PIVOT)))
    ecken = [v for v in h.modell()["manschette"] if v[2] > -0.05]     # Mund der Manschette (vorderer Ring)
    ein = 0
    for v in ecken:
        pr = h.proj(h.punkt(m, v))
        if pr is not None and 0 <= pr[0] <= h.W and 0 <= pr[1] <= h.H:
            ein += 1
    t = h.messen(p)
    return dict(handgelenk=_ang(achse, arm), unterarm=_ang(d0, d1), hand_im_bild=ein / len(ecken),
                spitze=t["spitze_px"], hand_px=h.proj(hand))


def tabelle(pfad):
    keys = ("roll", "kipp", "gier", "sx", "sy", "sz")
    return [dict(zip(keys, (float(x) for x in l.split(",")))) for l in open(pfad) if l.strip()]


def bericht(tab):
    zeilen = ["Tick handgelenk unterarm hand_im_bild spitze_px hand_px"]
    for t in range(18):
        p = tab[min(int(round(t * 10)), 168)] if t < 17 else tab[-1]
        m = messen(p)
        hp = m["hand_px"] or (float("nan"), float("nan"))
        zeilen.append("%4d %8.1f %8.1f %6.2f   (%4.0f,%4.0f)  (%4.0f,%4.0f)" % (
            t, m["handgelenk"], m["unterarm"], m["hand_im_bild"], m["spitze"][0], m["spitze"][1], hp[0], hp[1]))
    return "\n".join(zeilen)


if __name__ == "__main__":
    print(bericht(tabelle(sys.argv[1])))


def min_z(p):
    """Kleinste Kamera-Tiefe der Manschettenecken (vor dem Schrumpfen); Nahebene schneidet bei z < 0,01."""
    m = h.haltung(p)
    return min(h.punkt(m, v)[2] for v in h.modell()["manschette"])
