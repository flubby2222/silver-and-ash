"""Zweite Schicht ueber den Level-Kacheln: Flecken, die an der Weltposition haengen (nur numpy).

Probe fuer assets/shaders/level.fs - die Rechnung ist so gehalten, dass sie sich Zeile fuer Zeile uebertragen laesst:
Ganzzahl-Hash, Wertrauschen, 4x4-Punktmuster auf dem Texelraster (64 px/m, es klebt an der Flaeche) und eine
Verschiebung um 1 bis 3 Stufen in der Reihe Stein. Keine Textur, keine Periode.

Urteil des Menschen (#1400, 22.12.2026): nur B ist angenommen (sparsam, begruendet, staerke=2). A entfaellt und bleibt
nur als Option (teile='A' oder 'AB'); beim Einbau teile='B' verwenden.

  A  Weltflecken   grobes 3D-Rauschen (Zellen 1,9 m und 0,55 m), dunkelt um 1 bis 2 Stufen
  B  gesetzt       Schmutz am Wandfuss, Feuchte in Ecken und als Laeufer von der Decke, Russ ueber Fackeln
  Toenung          wahlweise ('punkt': jeder vierte Texel, 'fuge': nur dunkle Texel): im Fleck die helligkeitsgleiche
                   Farbe der Reihe Eisen (Feuchte, kuehler) oder Holz (Schmutz, waermer). Widerspricht Art-Bible
                   'Farben' Regel 1 und 2, deshalb ist die Voreinstellung '0' (nur Reihe Stein).

Koordinaten wie im Blender-Nachbau: x nach rechts, y Tiefe, z Hoehe (Meter).
"""
import json
import os

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
PALETTE = os.path.join(HERE, "..", "..", "assets", "palette", "hauptpalette.json")


def _reihen():
    with open(PALETTE, encoding="utf-8") as f:
        p = json.load(f)
    return {r["name"]: np.array(r["farben"], int) for gruppe in ("grund", "akzent") for r in p[gruppe]}


REIHEN = _reihen()
STEIN = REIHEN["Stein"]
BAYER = np.array([0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5]).reshape(4, 4)
GEWICHT = np.array([0.299, 0.587, 0.114])
FEUCHT, SCHMUTZ = 1, 2
FUGE_BIS = 7
# Laeufer und Russ: 1 = Stand der Runde 3, 2 = kraeftiger, damit man beides aus 10 m erkennt (Runde 4)
STAERKE = {
    1: dict(lauf_weit=1.0, lauf_grenzen=(0.0, 0.45), lauf_schmal=0.65, pfuetze=(0.0, 0.55), nass_oben=(0.1,),
            russ_fuss=0.10, russ_breit=0.30, russ_hoch=2.6, russ_grenzen=(0.0, 0.3, 0.6), russ_oben=(0.0,),
            russ_radius=0.9),
    2: dict(lauf_weit=1.45, lauf_grenzen=(-0.05, 0.25, 0.55), lauf_schmal=0.5, pfuetze=(0.0, 0.3, 0.6),
            nass_oben=(0.0, 0.45), russ_fuss=0.16, russ_breit=0.34, russ_hoch=3.8, russ_grenzen=(-0.05, 0.18, 0.38, 0.62),
            russ_oben=(0.0, 0.45), russ_radius=1.3),
}


def _toene(reihe):
    """Je Stein-Stufe die Farbe der anderen Reihe mit der naechsten Helligkeit."""
    hell = REIHEN[reihe] @ GEWICHT
    return np.array([REIHEN[reihe][np.abs(hell - h).argmin()] for h in STEIN @ GEWICHT])


KALT, WARM = _toene("Eisen"), _toene("Holz")


def zufall(ix, iy, iz, seed):
    """Ganzzahl-Hash auf 0..1, in GLSL mit uint genauso."""
    with np.errstate(over="ignore"):
        h = (ix.astype(np.uint32) * np.uint32(73856093)) ^ (iy.astype(np.uint32) * np.uint32(19349663)) \
            ^ (iz.astype(np.uint32) * np.uint32(83492791)) ^ (np.uint32(seed) * np.uint32(2654435761))
        h ^= h >> np.uint32(16)
        h *= np.uint32(2246822519)
        h ^= h >> np.uint32(13)
    return (h >> np.uint32(8)).astype(float) / float(1 << 24)


def rauschen(p, zelle, seed):
    """Wertrauschen 0..1 an den Punkten p (n x 3), Zellenweite in Metern."""
    q = p / zelle
    i = np.floor(q).astype(np.int64)
    f = q - i
    f = f * f * (3 - 2 * f)
    w = 0.0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                g = (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
                w = w + g * zufall(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz, seed)
    return w


def texel(p):
    """Weltpunkt auf die Mitte seines Texels; liefert (Punkt, Punktmuster-Schwelle 0..1)."""
    q = np.floor(p * 64.0 + 0.01).astype(np.int64)
    schwelle = (BAYER[(q[:, 2] + q[:, 1]) % 4, (q[:, 0] + q[:, 1]) % 4] + 0.5) / 16.0
    return (q + 0.5) / 64.0, schwelle


def _stufen(wert, schwelle, grenzen, band):
    """Wie viele Grenzen der Wert ueberschreitet; an der Grenze entscheidet das Punktmuster."""
    w = wert + (schwelle - 0.5) * band
    return sum((w > g).astype(int) for g in grenzen)


def weltflecken(p, schwelle):
    """A: 0, 1 oder 2 Stufen dunkler."""
    m = 0.68 * rauschen(p, 1.9, 11) + 0.32 * rauschen(p, 0.55, 12)
    m = m + (rauschen(p, 0.16, 13) - 0.5) * 0.07                    # ausgefranster Rand
    return _stufen(m, schwelle, (0.57, 0.70), 0.022)


def gesetzt(p, schwelle, art, nr, raum, laeufe=(), russe=(), staerke=1):
    """B: (Stufen dunkler, Art 0/1/2).  art: 0 Wand, 1 Boden, 2 Decke; nr: Wand 0..3 (links, hinten, rechts, vorn).

    raum = (Breite, Tiefe, Hoehe). laeufe: (wand, u, Laenge, Breite); russe: (wand, u, Hoehe); u Meter vom Wandanfang.
    staerke: Schluessel in STAERKE; wirkt nur auf Laeufer und Russ."""
    s = STAERKE[staerke]
    breite, tiefe, hoch = raum
    x, y, z = p[:, 0], p[:, 1], p[:, 2]
    links, rechts, hinten, vorn = x + breite / 2, breite / 2 - x, tiefe - y, y
    wand, boden, decke = art == 0, art == 1, art == 2
    laengs = np.select([nr == 0, nr == 1, nr == 2], [y, x + breite / 2, tiefe - y], breite / 2 - x)
    lang = np.where((nr == 0) | (nr == 2), tiefe, breite)
    fein = rauschen(p, 0.11, 23) - 0.5
    grob = rauschen(p, 0.6, 21)

    n = p.shape[0]
    stufe, was = np.zeros(n, int), np.zeros(n, int)

    def lege(maske, wert, klasse):
        neu = np.where(maske, wert, 0)
        was[neu > stufe] = klasse
        np.maximum(stufe, neu, out=stufe)

    # Schmutz am Wandfuss: unruhige Oberkante, auf dem Boden ein Saum entlang der Waende
    h = 0.08 + 0.42 * grob
    lege(wand, _stufen(1 - z / h + fein * 0.5, schwelle, (0.0, 0.55), 0.35), SCHMUTZ)
    rand = np.minimum(np.minimum(links, rechts), np.minimum(hinten, vorn))
    w = 0.10 + 0.45 * grob
    lege(boden, _stufen(1 - rand / w + fein * 0.6, schwelle, (0.0, 0.6), 0.4), SCHMUTZ)
    # Feuchte in den vier senkrechten Ecken, nach unten breiter
    ecke = np.minimum(laengs, lang - laengs)
    w = (0.10 + 0.40 * rauschen(p, 0.8, 24)) * (1.35 - 0.6 * z / hoch)
    lege(wand, _stufen(1 - ecke / w + fein * 0.7, schwelle, (0.0, 0.5), 0.3), FEUCHT)
    # Laeufer von den Deckenfugen
    for wnr, u, laenge, weit in laeufe:
        tief = hoch - z
        schlinger = (rauschen(p, 0.45, 31) - 0.5) * 0.22
        halb = weit * s["lauf_weit"] / 2 * np.clip(1.0 - s["lauf_schmal"] * tief / laenge, 0.0, 1.0)
        kern = 1 - np.abs(laengs - u + schlinger) / np.maximum(halb, 1e-3)
        ende = np.clip((laenge - tief) / 0.35, -1.0, 1.0)
        v = np.minimum(kern, ende) + fein * 0.8
        lege(wand & (nr == wnr), _stufen(v, schwelle, s["lauf_grenzen"], 0.3), FEUCHT)
        sx, sy = _wandpunkt(wnr, u, breite, tiefe)
        d = np.hypot(x - sx, y - sy)
        lege(boden, _stufen(1 - d / (weit * s["lauf_weit"] * 1.1) + fein * 0.9, schwelle, s["pfuetze"], 0.35), FEUCHT)
        lege(decke, _stufen(1 - d / (weit * s["lauf_weit"] * 1.2) + fein * 0.9, schwelle, s["nass_oben"], 0.35), FEUCHT)
    # Russ ueber Fackeln: Faecher nach oben
    for wnr, u, fz in russe:
        dz = z - fz
        halb = s["russ_fuss"] + s["russ_breit"] * np.clip(dz, 0.0, None)
        v = 1 - np.abs(laengs - u) / halb - np.clip(dz, 0.0, None) / s["russ_hoch"] + fein * 0.9
        lege(wand & (nr == wnr) & (dz > 0.0), _stufen(v, schwelle, s["russ_grenzen"], 0.3), SCHMUTZ)
        sx, sy = _wandpunkt(wnr, u, breite, tiefe)
        d = np.hypot(x - sx, y - sy)
        lege(decke, _stufen(1 - d / s["russ_radius"] + fein * 0.6, schwelle, s["russ_oben"], 0.4), SCHMUTZ)
    return stufe, was


def _wandpunkt(wnr, u, breite, tiefe):
    """Fusspunkt (x, y) bei u Metern auf Wand wnr."""
    return ((-breite / 2, u), (-breite / 2 + u, tiefe), (breite / 2, tiefe - u), (breite / 2 - u, 0.0))[wnr]


def anwenden(farbe, p, art, nr, raum, teile="AB", toenung="0", laeufe=(), russe=(), staerke=1):
    """farbe: n x 3 Texturfarben (Reihe Stein). Liefert die Farben mit Schicht."""
    mitte, schwelle = texel(p)
    index = np.abs(farbe[:, None, :] - STEIN[None, :, :]).sum(axis=2).argmin(axis=1)
    stufe, was = np.zeros(len(farbe), int), np.zeros(len(farbe), int)
    if "B" in teile:
        stufe, was = gesetzt(mitte, schwelle, art, nr, raum, laeufe, russe, staerke)
    if "A" in teile:
        welt = weltflecken(mitte, schwelle)
        stufe = np.minimum(np.maximum(stufe, welt) + ((stufe > 0) & (welt > 0)), 3)
    neu = np.where(stufe > 0, np.maximum(index - stufe, 1), index)
    aus = np.where((stufe > 0)[:, None], STEIN[neu], farbe)
    if toenung != "0":
        # 'punkt': jeder vierte Texel; 'fuge': nur, was nach dem Abdunkeln dunkel ist (Fugen, Ritzen) - ruhiger
        punkt = schwelle < 0.25 if toenung == "punkt" else neu <= FUGE_BIS
        aus = np.where(((was == FEUCHT) & punkt)[:, None], KALT[neu], aus)
        aus = np.where(((was == SCHMUTZ) & punkt)[:, None], WARM[neu], aus)
    return aus
