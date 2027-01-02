"""Prueft Raumaufstellungen aus einzelnen Bauteilen: Traegt jedes Teil sichtbar etwas, liegt jede Last auf, steckt nichts zu
tief ineinander, sind Laufwege begehbar?

Aufruf:
    blender -b -t 2 --python-exit-code 1 --python tools/models/anschluss_pruefen.py -- <szenen.py> <modellordner> <szene[+wert+wert]> [...]
            [--gegenprobe | --gegenprobe=<Modellanfang,...>]

`szenen.py` liefert je Szene eine Liste (Modell, (x, y, z), Drehung um y in Grad) und die Tabellen
    AUFLAGER   [(Modellanfang, (y_von, y_bis) des Fusses im Teil, (Anfaenge moeglicher Traeger,))]
    TIEFE      [(Anfang A, Anfang B, groesste erlaubte Tiefe in m)]   sonst gilt TIEFE_SONST
    halbe_breite(szene)   halbe Raumbreite: was darueber hinausragt, steckt in der Aussenwand
    GEGENPROBE [(Modellanfang, Verschiebung)]
    WEGE       {Szenenanfang: [((x, z) von, (x, z) bis, Endhoehe)]}
    ANWAND     (Modellanfang, ...), freiwillig: Teile, die buendig an der Aussenwand stehen
    TREPPENKOPF {Szenenanfang: [((x, z) freie Ecke, innen, Hoehe)]}, freiwillig: wo ein Treppenlauf an eine Ebene stoesst. Die Ecke
               ist die raumseitige Kante des Laufs auf der Plattenkante, der Lauf liegt bei x * innen > 0 davon und kommt von +z
    FUGE       [(Modellanfang, erlaubte Spaltbreite im Boden)]        sonst LUFT
    STUETZE    [(Modellanfang, (Abstaende hinter der Kante, in denen die Ecke gestuetzt sein muss))]   sonst (0.04, 0.09)
    VORSTAND   [(Modellanfang, Mindestmass)], freiwillig: Stuetzen am Treppenkopf, die so weit vor die Plattenkante treten
    OBEN       [(Modellanfang, Hoechstmass)], freiwillig: so weit unter der Ebene darf eine Stuetze am Treppenkopf enden
    STEHT      [(Modellanfang, (Anfaenge moeglicher Traeger,), Mindestanteil)], freiwillig: Pfosten, die etwas ueberstehen duerfen
    HAELT      [(Modellanfang, (Anfaenge dessen, was es selbst beruehren muss,))], freiwillig: Stuetzen, neben denen noch etwas traegt
Pruefungen, alle an den ausgegebenen .glb gemessen (Zahlen in Metern):
    AUFLAGER   jede Ecke der Fussflaeche liegt auf einem Traeger: Abstand der Traegeroberkante zur Ecke hoechstens 5 mm Luft
    STEHT      der angegebene Anteil der untersten Flaeche liegt auf Traeger oder Boden oder steckt darin, und zwar rings um die Mitte.
               TRAGWEG allein genuegt nicht: Ein Pfosten, der eine Wange nur seitlich streift, haengt sonst unbemerkt in der Luft
    TRAGWEG    jeder einzelne Koerper haengt ueber Beruehrungen (hoechstens 2 mm Luft) mit Boden (y = 0) oder Aussenwand zusammen
    TIEFE      wie tief Punkte des einen Teils im anderen stecken
    FLIMMERN   zwei sichtbare Flaechen verschiedener Teile liegen uebereinander in einer Ebene
    WEG        Hoehe alle 2 cm entlang der Linie: keine Stufe hoeher als 0,26 und kein Loch; darueber 2,0 frei; quer zur Linie
               mindestens 1,0 m Platz (Spieler 0,7 m), gemessen 0,4 und 1,0 m ueber dem Tritt
    HAELT      eine Stuetze beruehrt die Last selbst, auch wenn ein Nachbar dieselbe Stelle mittraegt
    SPALT      zwischen einem Teil aus ANWAND und der naechsten Aussenwand bleibt kein Streifen schmaler als 1,5 m
    KOPF       Boden laeuft von der letzten Stufe auf die Ebene ohne Spalt und Versatz; unter der freien Plattenecke liegt eine Stuetze
               an, tritt so weit vor die Kante wie in VORSTAND und reicht so hoch wie in OBEN; der Handlauf der Treppe endet so hoch,
               wie der auf der Ebene weiterlaeuft
`~szene:Modellanfang[,Modellanfang...]` misst die LICHTE HOEHE unter diesen Teilen (Raster 5 cm, ohne Saeulen und Treppen daneben).
`=modell` statt einer Szene misst den DURCHBLICK eines Gelaenders (Anteil freier Strahlen, auch fuer 8 cm dicke Geschosse).
Ende: ERGEBNIS in Ordnung | n Fehler (Exit-Code 1). --gegenprobe verschiebt nacheinander Teile und erwartet dafuer Fehler;
mit Modellanfaengen nur diese (jede Gegenprobe rechnet die ganze Szene neu, rund 30 s).
"""

import importlib.util
import json
import math
import os
import struct
import sys

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

LUFT, STUFE, KOPF, TIEFE_SONST, FUSS = 0.005, 0.26, 2.0, 0.07, 0.04
QUER, SPALT = 1.0, 1.5


def lade_glb(pfad):
    """Dreiecke (n, 3, 3) aus der .glb, in Spielachsen (y oben)."""
    roh = open(pfad, "rb").read()
    n = struct.unpack_from("<I", roh, 12)[0]
    j = json.loads(roh[20:20 + n])
    daten = roh[28 + n:]

    def feld(i):
        a = j["accessors"][i]
        v = j["bufferViews"][a["bufferView"]]
        art = {5126: "<f4", 5123: "<u2", 5125: "<u4", 5121: "u1"}[a["componentType"]]
        k = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}[a["type"]]
        return np.frombuffer(daten, art, a["count"] * k, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, k)
    out = []
    for knoten in j["nodes"]:
        if "mesh" not in knoten:
            continue
        assert not {"rotation", "scale", "matrix"} & set(knoten), "gedrehte Knoten kennt dieser Leser nicht: " + pfad
        for p in j["meshes"][knoten["mesh"]]["primitives"]:
            out.append(feld(p["attributes"]["POSITION"])[feld(p["indices"]).ravel().astype(int)].reshape(-1, 3, 3)
                       + np.array(knoten.get("translation", (0, 0, 0))))
    return np.concatenate(out).astype(float)


def baum(d):
    p = d.reshape(-1, 3)
    return BVHTree.FromPolygons([Vector(q) for q in p], [(i, i + 1, i + 2) for i in range(0, len(p), 3)])


def _koerper(dreiecke):
    """Zerlegt in zusammenhaengende geschlossene Koerper: nur gegen einen einzelnen Koerper gilt innen/aussen."""
    ecken, eltern = {}, []

    def wurzel(a):
        while eltern[a] != a:
            eltern[a] = eltern[eltern[a]]
            a = eltern[a]
        return a
    ids = []
    for t in dreiecke:
        e = []
        for q in t:
            k = tuple(np.round(q, 4))
            if k not in ecken:
                ecken[k] = len(eltern)
                eltern.append(len(eltern))
            e.append(ecken[k])
        for b in e[1:]:
            eltern[wurzel(b)] = wurzel(e[0])
        ids.append(e[0])
    gruppen = {}
    for t, i in zip(dreiecke, ids):
        gruppen.setdefault(wurzel(i), []).append(t)
    return [np.array(g) for g in gruppen.values()]


class Teil:
    vorrat = {}

    def __init__(self, name, ort, grad, ordner):
        if name not in Teil.vorrat:
            Teil.vorrat[name] = _koerper(lade_glb(os.path.join(ordner, name + ".glb")))
        w = math.radians(grad)
        D = np.array([[math.cos(w), 0, math.sin(w)], [0, 1, 0], [-math.sin(w), 0, math.cos(w)]])
        self.name, self.ort = name, np.array(ort, float)
        self.koerper = [k @ D.T + self.ort for k in Teil.vorrat[name]]
        self.baeume = [baum(k) for k in self.koerper]
        self.alle = np.concatenate(self.koerper)
        self.lo, self.hi = self.alle.reshape(-1, 3).min(0), self.alle.reshape(-1, 3).max(0)

    def __str__(self):
        return "%s@%g,%g,%g" % (self.name, *self.ort)

    def einzeln(self):
        """Je Koerper ein eigenes Teil, fuer den Tragweg."""
        out = []
        for k, b in zip(self.koerper, self.baeume):
            t = object.__new__(Teil)
            t.name, t.ort, t.koerper, t.baeume, t.alle = self.name, self.ort, [k], [b], k
            t.lo, t.hi = k.reshape(-1, 3).min(0), k.reshape(-1, 3).max(0)
            out.append(t)
        return out

    def proben(self, schritt=0.12):
        """Punkte auf der Oberflaeche, etwa alle `schritt` Meter."""
        if not hasattr(self, "_p"):
            out = []
            for a, b, c in self.alle:
                n = max(1, int(math.ceil(max(np.linalg.norm(b - a), np.linalg.norm(c - a), np.linalg.norm(c - b)) / schritt)))
                i, j = np.meshgrid(np.arange(n + 1), np.arange(n + 1))
                m = i + j <= n
                out.append(a + (b - a) * (i[m] / n)[:, None] + (c - a) * (j[m] / n)[:, None])
            self._p = np.unique(np.round(np.concatenate(out), 4), axis=0)
        return self._p


STRAHLEN = [Vector(r).normalized() for r in ((0.3713, 0.5571, 0.7428), (-0.61, 0.33, 0.72), (0.27, -0.83, 0.49))]


def innen(b, p):
    """Punkt im geschlossenen Koerper? Mehrheit aus drei schiefen Strahlen, weil einer genau eine Kante treffen kann."""
    return sum(_durchstoesse(b, p, r) % 2 for r in STRAHLEN) >= 2


def _durchstoesse(b, p, r):
    q, n = Vector(p), 0
    while True:
        ort, _, _, _ = b.ray_cast(q, r)
        if ort is None:
            return n
        n, q = n + 1, ort + r * 1e-5


def beruehrt(a, b, luft=0.002):
    if np.any(a.lo > b.hi + luft) or np.any(b.lo > a.hi + luft):
        return False
    for x in a.baeume:
        for y in b.baeume:
            if x.overlap(y):
                return True
    for u, v in ((a, b), (b, a)):
        P = u.proben()
        P = P[np.all((P > v.lo - luft) & (P < v.hi + luft), axis=1)]
        for p in P:
            for y in v.baeume:
                if y.find_nearest(Vector(p), luft)[0] is not None:
                    return True
    return False


def tiefe(a, b):
    """Groesste Tiefe, mit der Oberflaechenpunkte von a in einem Koerper von b stecken."""
    P = a.proben()
    P = P[np.all((P > b.lo + 0.02) & (P < b.hi - 0.02), axis=1)]
    t, wo = 0.0, None
    for p in P:
        for y in b.baeume:
            d = y.find_nearest(Vector(p))[3]
            if d > t and innen(y, p):
                t, wo = d, p
    return t, wo


def _kreuz(a, b):
    return a[0] * b[1] - a[1] * b[0]


def _schnitt(a, b):
    """Schnittflaeche zweier Dreiecke in der Ebene (Sutherland-Hodgman): Vieleck oder leer."""
    if _kreuz(b[1] - b[0], b[2] - b[0]) < 0:
        b = b[::-1]
    v = list(a)
    for i in range(3):
        p, q = b[i], b[(i + 1) % 3]
        d = [float(_kreuz(q - p, x - p)) for x in v]
        neu = []
        for k in range(len(v)):
            m = (k + 1) % len(v)
            if d[k] >= 0:
                neu.append(v[k])
            if (d[k] > 0) != (d[m] > 0) and d[k] != d[m]:
                neu.append(v[k] + (v[m] - v[k]) * d[k] / (d[k] - d[m]))
        v = neu
        if len(v) < 3:
            return None
    return np.array(v)


def flimmern(teile, aussen, eben=0.0015, klein=0.002):
    """Sichtbare Flaechen, die in derselben Ebene uebereinander liegen und in dieselbe Richtung zeigen (im Spiel flimmern
    sie): zweier Teile oder zweier Koerper desselben Teils."""
    T = np.concatenate([t.alle for t in teile])
    wer = np.concatenate([[i] * len(t.alle) for i, t in enumerate(teile)])
    n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    gross = np.linalg.norm(n, axis=1)
    ok = gross > 1e-6
    T, wer, n = T[ok], wer[ok], n[ok] / gross[ok][:, None]
    d = np.einsum("ij,ij->i", n, T[:, 0])
    lo, hi = T.min(1), T.max(1)
    out = {}
    ordnung = np.argsort(d)
    ds = d[ordnung]
    for a, i in enumerate(ordnung):
        J = ordnung[a + 1:np.searchsorted(ds, ds[a] + eben)]
        J = J[(n[J] @ n[i] > 0.9999)
              & np.all((lo[J] <= hi[i] + eben) & (hi[J] >= lo[i] - eben), axis=1)]
        for j in J:
            u = T[i][1] - T[i][0]
            u /= np.linalg.norm(u)
            v = np.cross(n[i], u)
            A, B = np.stack([T[i] @ u, T[i] @ v], 1), np.stack([T[j] @ u, T[j] @ v], 1)
            f = _schnitt(A, B)
            if f is None:
                continue
            x, y = f[:, 0], f[:, 1]
            flaeche = abs(np.dot(x, np.roll(y, -1)) - np.dot(y, np.roll(x, -1))) / 2
            if flaeche < klein:
                continue
            m = f.mean(0)
            ort = m[0] * u + m[1] * v + d[i] * n[i] + n[i] * 0.004
            if max(abs(ort[0]), abs(ort[2])) > aussen or ort[1] < 0:
                continue
            if any(np.all(ort > t.lo) and np.all(ort < t.hi) and any(innen(b, ort) for b in t.baeume) for t in teile):
                continue
            k = tuple(sorted((int(wer[i]), int(wer[j]))))
            out[k] = (out.get(k, (0, None))[0] + flaeche, ort)
    return ["FLIMMERN %s: %.4f m2 in einer Ebene bei (%.3f, %.3f, %.3f)"
            % ("%s in sich" % teile[a] if a == b else "%s und %s" % (teile[a], teile[b]), f, *o) for (a, b), (f, o) in out.items()]


def durchblick(t, breite=0.03):
    """Anteil waagerechter Strahlen quer durch ein Gelaender, die nichts treffen; und der Anteil mit 8 cm dickem Geschoss."""
    b = baum(t.alle)
    X = np.arange(t.lo[0] + 0.02, t.hi[0], breite)
    Y = np.arange(max(t.lo[1], t.ort[1]) + 0.02, t.hi[1], breite)
    frei = np.array([[b.ray_cast(Vector((x, y, t.hi[2] + 1)), Vector((0, 0, -1)))[0] is None for x in X] for y in Y])
    dick = frei.copy()
    k = max(1, round(0.04 / breite))
    for a, c in ((k, 0), (-k, 0), (0, k), (0, -k)):
        dick &= np.roll(np.roll(frei, a, 1), c, 0)
    return frei.mean(), dick.mean()


def lichte_hoehe(teile, namen, aussen, schritt=0.05):
    """Freie Hoehe ueber dem Boden unter den genannten Teilen, je Rasterpunkt im Raum."""
    b = baum(np.concatenate([t.alle for t in teile if t.name.startswith(namen)]))
    X = np.arange(-aussen + schritt / 2 + 0.0007, aussen, schritt)
    h = [b.ray_cast(Vector((x, 0.0, z)), Vector((0, 1, 0)))[3] for x in X for z in X + 0.0011]
    return np.array([q for q in h if q is not None])


def _von_oben(b, x, y, z, weit=9.0):
    ort = b.ray_cast(Vector((x, y, z)), Vector((0, -1, 0)), weit)[0]
    return -9.0 if ort is None else ort[1]


def treppenkopf(modul, szene, teile, platte=0.25):
    """Oberer Anschluss eines Treppenlaufs an eine Ebene."""
    alles = baum(np.concatenate([t.alle for t in teile]))
    fuge = max([g for n, g in getattr(modul, "FUGE", ()) if any(t.name.startswith(n) for t in teile)] or [LUFT])
    hinten = next((d for n, d in getattr(modul, "STUETZE", ()) if any(t.name.startswith(n) for t in teile)), (0.04, 0.09))
    fehler, zeilen = [], []
    for anfang, koepfe in getattr(modul, "TREPPENKOPF", {}).items():
        for (x, z), innen_, hoch in koepfe if szene.startswith(anfang) else ():
            wo, schritt = "KOPF (%.2f, %.2f)" % (x, z), 0.0025
            offen = versatz = 0.0
            for dx in (0.4, 0.8, 1.2):
                tief = flach = 0.0                        # laufende Laenge mit Loch und mit kleinem Versatz
                for i in range(int(0.7 / schritt)):
                    d = abs(_von_oben(alles, x + innen_ * dx, hoch + 0.5, z + 0.25 - i * schritt + 0.0007) - hoch)
                    tief = tief + schritt if d > 0.1 else 0.0
                    flach = flach + schritt if d > 0.002 else 0.0
                    offen, versatz = max(offen, tief), max(versatz, d if d <= 0.1 and flach > fuge + schritt else 0.0)
            # knapp innerhalb der Plattenecke von ihrer Unterseite nach unten auf die Stuetze
            luft = 0.0
            for dx in (0.04, 0.12):
                for dz in hinten:
                    p = Vector((x + innen_ * dx, hoch - platte - 0.001, z - dz))
                    if not any(innen(b, p) for t in teile for b in t.baeume):
                        luft = max(luft, p[1] - _von_oben(alles, *p))
            m = x + innen_ * 0.125                       # Achse des Treppengelaenders
            laeufe = [_von_oben(alles, m, hoch + 1.6, z + 0.12), _von_oben(alles, m - innen_ * 0.4, hoch + 1.6, z - 0.25)]
            zeilen.append("Treppenkopf (%g, %g): Spalt im Boden %.4f, Versatz %.4f, Luft unter der freien Ecke %.3f, Handlauf %.3f und %.3f"
                          % (x, z, offen, versatz, luft, *laeufe))
            def am_kopf(name):
                return [t for t in teile if t.name.startswith(name) and abs(t.ort[0] - x) < 0.5 and abs(t.ort[2] - z) < 0.5]

            for name, mindestens in getattr(modul, "VORSTAND", ()):
                for t in am_kopf(name):
                    vor = t.hi[2] - z
                    zeilen.append("Treppenkopf (%g, %g): %s steht %.4f vor der Plattenkante" % (x, z, t.name, vor))
                    if vor < mindestens - LUFT / 10:
                        fehler.append("%s: %s steht nur %.4f vor der Plattenkante (verlangt %.4f)" % (wo, t, vor, mindestens))
            for name, hoechstens in getattr(modul, "OBEN", ()):
                for t in am_kopf(name):
                    tiefer = hoch - t.hi[1]
                    zeilen.append("Treppenkopf (%g, %g): %s endet %.4f unter der Ebene" % (x, z, t.name, tiefer))
                    if tiefer > hoechstens:
                        fehler.append("%s: %s endet %.4f unter der Ebene (erlaubt %.4f)" % (wo, t, tiefer, hoechstens))
            if offen > fuge + schritt:
                fehler.append("%s: Spalt von %.3f im Boden" % (wo, offen))
            if versatz > 0.002:
                fehler.append("%s: Stufe von %.3f zwischen Treppe und Ebene" % (wo, versatz))
            if luft > LUFT:
                fehler.append("%s: freie Plattenecke ohne Stuetze, %.3f Luft" % (wo, luft))
            if abs(laeufe[0] - laeufe[1]) > 0.002 or laeufe[0] < hoch + 0.8:
                fehler.append("%s: Handlauf springt von %.3f auf %.3f" % (wo, *laeufe))
    return fehler, zeilen


def aufstand(t, traeger, n=15):
    """Raster ueber die unterste Flaeche von t: wo liegt sie auf Boden oder Traeger oder steckt darin? Dazu die groesste Luft darunter."""
    fuss = t.alle.reshape(-1, 3)
    fuss = fuss[fuss[:, 1] < t.lo[1] + 1e-3]
    lo, hi = fuss.min(0), fuss.max(0)
    auf, luft = np.zeros((n, n), bool), 0.0
    for i in range(n):
        for j in range(n):
            p = Vector((lo[0] + (hi[0] - lo[0]) * (i + 0.5) / n + 0.0003, lo[1], lo[2] + (hi[2] - lo[2]) * (j + 0.5) / n + 0.0004))
            tief = 0.0                                                    # Oberkante des naechsten Traegers, mindestens der Boden
            for q in traeger:
                for b in q.baeume:
                    if innen(b, p):
                        tief = p[1]
                    tief = max(tief, _von_oben(b, p[0], p[1] + 1e-4, p[2]))
            auf[i, j] = p[1] - tief <= LUFT
            luft = max(luft, p[1] - tief)
    return auf, luft


def pruefe(modul, szene, teile):
    aussen = modul.halbe_breite(szene)
    fehler, zeilen = [], []
    n, schlimmste = 0, 0.0
    for name, (y0, y1), traeger in modul.AUFLAGER:
        for t in teile:
            if not t.name.startswith(name):
                continue
            E = np.unique(np.round(t.alle.reshape(-1, 3), 4), axis=0)
            fuss = E[(E[:, 1] >= t.ort[1] + y0 - 1e-3) & (E[:, 1] <= t.ort[1] + y1 + 1e-3)]
            if not len(fuss):
                fehler.append("AUFLAGER %s: keine Fussflaeche gefunden" % t)
            moegliche = [q for q in teile if q is not t and q.name.startswith(tuple(traeger))]
            for p in fuss:
                if max(abs(p[0]), abs(p[2])) > aussen - 1e-3:         # liegt in der Aussenwand
                    continue
                best = 9.0
                for q in moegliche:
                    if np.any(p[[0, 2]] < q.lo[[0, 2]] - 0.01) or np.any(p[[0, 2]] > q.hi[[0, 2]] + 0.01):
                        continue
                    for b in q.baeume:
                        ort = b.ray_cast(Vector((p[0], p[1] + 0.08, p[2])), Vector((0, -1, 0)))[0]
                        if ort is not None:
                            best = min(best, max(0.0, p[1] - ort[1]))
                n += 1
                if best > LUFT:
                    fehler.append("AUFLAGER %s: Ecke (%.3f, %.3f, %.3f) %s" % (t, *p, "ohne Traeger" if best > 8 else "%.3f Luft" % best))
                else:
                    schlimmste = max(schlimmste, best)
    zeilen.append("Auflager: %d Fussecken, groesste Luft %.4f" % (n, schlimmste))
    for name, traeger, anteil in getattr(modul, "STEHT", ()):
        for t in teile:
            if not t.name.startswith(name):
                continue
            auf, luft = aufstand(t, [q for q in teile if q is not t and q.name.startswith(tuple(traeger))])
            h = auf.shape[0] // 2                          # traegt es vor, hinter, links und rechts der Mitte, kippt der Pfosten nicht
            mitte = auf[:h].any() and auf[h + 1:].any() and auf[:, :h].any() and auf[:, h + 1:].any()
            zeilen.append("Steht: %s zu %.0f %% auf" % (t, 100 * auf.mean()))
            if auf.mean() < anteil or not mitte:
                fehler.append("STEHT %s: nur %.0f %% des Fusses liegen auf (verlangt %.0f %%%s), darunter bis zu %.3f Luft"
                              % (t, 100 * auf.mean(), 100 * anteil, "" if mitte else ", nur auf einer Seite der Mitte", luft))
    # Tragweg: jeder einzelne Koerper (Balken, Stufe, Pfosten) zaehlt fuer sich
    ganze, teile = teile, [q for t in teile for q in t.einzeln()]
    fest = {i for i, t in enumerate(teile) if t.lo[1] < 0.002 or max(-t.lo[0], t.hi[0], -t.lo[2], t.hi[2]) > aussen + 0.02}
    offen, rand = set(range(len(teile))) - fest, list(fest)
    paare = 0
    while rand:
        i = rand.pop()
        for j in list(offen):
            if beruehrt(teile[i], teile[j]):
                offen.discard(j)
                rand.append(j)
                paare += 1
    fehler += ["TRAGWEG %s: Koerper um (%.2f, %.2f, %.2f) haengt an nichts" % (teile[i], *((teile[i].lo + teile[i].hi) / 2)) for i in sorted(offen)]
    zeilen.append("Tragweg: %d Koerper aus %d Teilen, %d auf Boden oder in der Wand, %d ueber Nachbarn" % (len(teile), len(ganze), len(fest), paare))
    teile = ganze
    for name, last in getattr(modul, "HAELT", ()):
        for t in teile:
            if t.name.startswith(name) and not any(beruehrt(t, q) for q in teile if q is not t and q.name.startswith(tuple(last))):
                fehler.append("HAELT %s: beruehrt nichts von %s" % (t, "/".join(last)))
    # Tiefe
    groesste = (0.0, "")
    for i, a in enumerate(teile):
        for j, b in enumerate(teile):
            if i == j or np.any(a.lo > b.hi) or np.any(b.lo > a.hi):
                continue
            t, wo = tiefe(a, b)
            grenze = max([g for x, y, g in modul.TIEFE if (a.name.startswith(x) and b.name.startswith(y))
                          or (a.name.startswith(y) and b.name.startswith(x))] or [TIEFE_SONST])
            if t > grenze + 1e-3:
                fehler.append("TIEFE %s steckt %.3f in %s bei (%.2f, %.2f, %.2f), erlaubt %.3f" % (a, t, b, *wo, grenze))
            if t > groesste[0]:
                groesste = (t, "%s in %s" % (a, b))
    zeilen.append("Tiefe: groesste %.3f (%s)" % groesste)
    f = flimmern(teile, aussen)
    fehler += f
    zeilen.append("Flimmern: %d sichtbare Flaechenpaare in einer Ebene" % len(f))
    f, z = treppenkopf(modul, szene, teile)
    fehler += f
    zeilen += z
    # Spalt zur Wand
    for t in teile:
        if not t.name.startswith(tuple(getattr(modul, "ANWAND", ())) or ("?",)):
            continue
        s = min(aussen + t.lo[0], aussen - t.hi[0], aussen + t.lo[2], aussen - t.hi[2])
        zeilen.append("Wandabstand: %s %.3f" % (t, s))
        if LUFT < s < SPALT:
            fehler.append("SPALT %s: Streifen von %.3f m zur Wand" % (t, s))
    # Wege
    alles = baum(np.concatenate([t.alle for t in teile]))
    for anfang, wege in modul.WEGE.items():
        if not szene.startswith(anfang):
            continue
        for (x0, z0), (x1, z1), ende in wege:
            k = int(math.hypot(x1 - x0, z1 - z0) / 0.02)
            y, hoch, kopf, quer = 0.0, 0.0, 9.0, 9.0
            r = Vector((z1 - z0, 0, x0 - x1)).normalized()
            for i in range(k + 1):
                x, z = x0 + (x1 - x0) * i / k + 0.0013, z0 + (z1 - z0) * i / k + 0.0017
                # ein Fuss ueberbrueckt schmale Spalte zwischen Dielen und Trittbohlen
                neu = max(0.0, *(_von_oben(alles, x + a * r[2], y + 1.0, z - a * r[0], y + 1.0) for a in (-FUSS, 0, FUSS)))
                hoch = max(hoch, abs(neu - y))
                if abs(neu - y) > STUFE:
                    fehler.append("WEG (%.2f, %.2f): Hoehe springt von %.3f auf %.3f" % (x, z, y, neu))
                    break
                y = neu
                d = alles.ray_cast(Vector((x, y + 0.05, z)), Vector((0, 1, 0)))[3]
                kopf = min(kopf, 9.0 if d is None else d + 0.05)
                for h in (0.4, 1.0):
                    p = Vector((x, y + h, z))
                    wand = [min([(aussen - abs(p[a])) if v[a] * p[a] > 0 else aussen + abs(p[a]) for a in (0, 2) if abs(v[a]) > 0.5]) for v in (r, -r)]
                    frei = [alles.ray_cast(p, v)[3] for v in (r, -r)]
                    quer = min(quer, sum(w if f is None else min(w, f) for w, f in zip(wand, frei)))
            if abs(y - ende) > 0.01:
                fehler.append("WEG endet auf %.3f statt %.3f" % (y, ende))
            if kopf < KOPF:
                fehler.append("WEG nur %.2f Kopfhoehe" % kopf)
            if quer < QUER:
                fehler.append("WEG nur %.2f m breit" % quer)
            zeilen.append("Weg (%g, %g) nach (%g, %g): Ende %.3f, groesste Stufe %.3f, Kopfhoehe %.2f, Breite %.2f" % (x0, z0, x1, z1, y, hoch, kopf, quer))
    return fehler, zeilen


def main():
    argv = sys.argv[sys.argv.index("--") + 1:]
    sys.stdout.reconfigure(line_buffering=True)            # Laeufe mit Gegenprobe dauern lange, Zwischenstand sofort zeigen
    nur = [a.partition("=")[2] for a in argv if a.startswith("--gegenprobe")]
    gegen = bool(nur)
    argv = [a for a in argv if not a.startswith("--gegenprobe")]
    spec = importlib.util.spec_from_file_location("szenen", argv[0])
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    schlecht = 0
    for szene in argv[2:]:
        if szene.startswith("="):
            print("DURCHBLICK %-24s frei %.0f %%, fuer 8 cm Geschoss %.0f %%" % (szene[1:], *(100 * q for q in durchblick(Teil(szene[1:], (0, 0, 0), 0, argv[1])))))
            continue
        hoehe = szene.startswith("~")
        szene, _, namen = szene.lstrip("~").partition(":")
        f = szene.split("+")
        liste = getattr(modul, f[0])(*f[1:])
        teile = [Teil(n, o, g, argv[1]) for n, o, g in liste]
        if hoehe:
            h = lichte_hoehe(teile, tuple(namen.split(",")), modul.halbe_breite(szene))
            print("LICHTE HOEHE %s unter %s: %.2f bis %.2f, Mitte der Werte %.2f; %s" % (szene, namen, h.min(), h.max(), np.median(h), ", ".join(
                "%.0f %% unter %.2f" % (100 * (h < g - 1e-3).mean(), g) for g in (2.0, 2.25, 2.5, 2.75))))
            continue
        fehler, zeilen = pruefe(modul, szene, teile)
        print("SZENE", szene)
        for z in zeilen:
            print("   ", z)
        for z in fehler[:12]:
            print("    FEHLER", z)
        schlecht += len(fehler)
        if gegen:
            for name, um in modul.GEGENPROBE:
                if nur[0] and not name.startswith(tuple(nur[0].split(","))):
                    continue
                i = next((i for i, e in enumerate(liste) if e[0].startswith(name)), None)
                if i is None:
                    continue
                n, o, g = liste[i]
                falsch = list(teile)
                falsch[i] = Teil(n, np.array(o, float) + um, g, argv[1])
                neu = [q for q in pruefe(modul, szene, falsch)[0] if q not in fehler]
                print("    Gegenprobe %s um %s: %s" % (n, um, "erkannt, z. B. " + neu[0] if neu else "NICHT ERKANNT"))
                schlecht += not neu
    print("ERGEBNIS", "in Ordnung" if not schlecht else "%d Fehler" % schlecht)
    sys.exit(1 if schlecht else 0)


if __name__ == "__main__":
    main()
