"""Misst den Grundriss einer Raumvorlage: Flaechen, Engstellen, Rundwege, Sichtlinien, Eingangszonen, Gegnerpunkte.

Reines Python ohne Zusatzpakete. Zeichnen: tools/raum_grundriss.py (Blender). Ob das Spiel die Vorlage annimmt, sagt
nur der echte Loader (SilverAndAsh.Game --room <datei> --photo entrance --hidden), nicht dieses Skript.

Aufruf:  python tools/raum_messen.py <vorlage.txt> [weitere ...] [--balance assets/balance.json]
         [--zone 3x2] [--json ausgabe.json]
  --zone   Eingangszone je Tuer in Zellen, Breite x Tiefe (Standard 3x2 = 6 x 4 m)

Neben einer Vorlage darf <name>.plan.json liegen: {"titel": ..., "satz": ..., "felder": [[x, z, breite, tiefe], ...]},
Felder in Zellen des Rasters (mit Rand). Dann prueft das Skript die Gewoelbefelder: Jede freie Zelle liegt in genau einem Feld, ein Feld ist
4 x 4, 8 x 8 m oder ein Gurtstreifen 4 x 8 m, und jede Ecke beruehrt Mauerwerk.

Annahmen: Laufwege sind kuerzeste Wege um Mauerecken fuer einen Koerper mit Spielerradius; Sichtlinien laufen auf
Augenhoehe und werden alle 5 cm geprueft (wie LineOfSight im Spiel); gemessen wird ohne Gegner und ohne Kisten.
"""
import heapq
import json
import math
import os
import re
import sys

ZELLE = 2.0
R_SPIELER = 0.35
BREITEN = {"Fledermaus": 0.70, "Spieler": 0.70, "Ghul": 0.80, "Gruftwächter": 1.00, "starker Ghul": 1.04, "Gorm (breiteste Figur)": 1.80}
NEBEL_ENDE = 18.2


def lade_balance(pfad):
    """balance.json traegt //-Kommentare."""
    with open(pfad, encoding="utf-8-sig") as f:
        text = f.read()
    text = re.sub(r"//[^\n]*", "", text)
    text = re.sub(r",(\s*[}\]])", r"\1", text)
    return json.loads(text)


class Raum:
    def __init__(self, pfad, zone=(3, 2)):
        self.pfad, self.name = pfad, os.path.splitext(os.path.basename(pfad))[0]
        with open(pfad, encoding="utf-8") as f:
            zeilen = f.read().split("\n")
        while zeilen and not zeilen[-1].strip():
            zeilen.pop()
        self.b, self.t = max(map(len, zeilen)), len(zeilen)
        self.z = [zeile.ljust(self.b) for zeile in zeilen]
        self.zone_groesse = zone
        self.frei = {(x, z) for z in range(self.t) for x in range(self.b) if self.z[z][x] not in "# +"}
        self.tueren = []
        for z in range(self.t):
            for x in range(self.b):
                if self.z[z][x] == "+":
                    innen = (0, 1) if z == 0 else (0, -1) if z == self.t - 1 else (1, 0) if x == 0 else (-1, 0)
                    self.tueren.append(((x, z), innen))
        self.punkte = {s: [(x, z) for z in range(self.t) for x in range(self.b) if self.z[z][x] == s] for s in "GBC"}
        plan, self.plan = os.path.splitext(pfad)[0] + ".plan.json", {}
        if os.path.exists(plan):
            with open(plan, encoding="utf-8") as f:
                self.plan = json.load(f)
        self.felder = self.plan.get("felder")

    def fest(self, x, z):
        return (math.floor(x / ZELLE), math.floor(z / ZELLE)) not in self.frei

    def zone(self, tuer):
        (x, z), (ix, iz) = tuer
        b, t = self.zone_groesse
        return [(x + ix * k + iz * s, z + iz * k + ix * s) for k in range(1, t + 1) for s in range(-(b // 2), b // 2 + 1)]

    def zonen_rechteck(self, tuer):
        zellen = self.zone(tuer)
        xs, zs = [c[0] for c in zellen], [c[1] for c in zellen]
        return min(xs) * ZELLE, min(zs) * ZELLE, (max(xs) + 1) * ZELLE, (max(zs) + 1) * ZELLE

    # --- Sicht und Wege ---
    def sieht(self, a, b, schritt=0.05):
        n = max(1, math.ceil(math.dist(a, b) / schritt))
        return not any(self.fest(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n) for i in range(n + 1))

    def _begehbar(self, a, b, r=R_SPIELER - 0.02):
        n = max(1, math.ceil(math.dist(a, b) / 0.1))
        for i in range(n + 1):
            x, z = a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n
            if any(self.fest(x + sx * r, z + sz * r) for sx in (-1, 1) for sz in (-1, 1)):
                return False
        return True

    def _knoten(self):
        """Wegpunkte an allen vorspringenden Mauerecken, einen Koerperradius davor."""
        if not hasattr(self, "_kn"):
            self._kn = []
            for x in range(1, self.b):
                for z in range(1, self.t):
                    um = [(x + dx, z + dz) in self.frei for dx, dz in ((-1, -1), (0, -1), (-1, 0), (0, 0))]
                    if sum(um) == 3:
                        i = um.index(False)
                        dx, dz = (1, -1)[i % 2], (1, -1)[i // 2]
                        self._kn.append((x * ZELLE + dx * R_SPIELER, z * ZELLE + dz * R_SPIELER))
            self._kanten = {i: [] for i in range(len(self._kn))}
            for i, a in enumerate(self._kn):
                for j in range(i):
                    if self._begehbar(a, self._kn[j]):
                        d = math.dist(a, self._kn[j])
                        self._kanten[i].append((j, d))
                        self._kanten[j].append((i, d))
        return self._kn

    def wege_ab(self, starts):
        """Funktion ziel -> kuerzester Laufweg von irgendeinem der Startpunkte."""
        kn = self._knoten()
        d = [min([math.dist(s, k) for s in starts if self._begehbar(s, k)], default=math.inf) for k in kn]
        q = [(w, i) for i, w in enumerate(d) if w < math.inf]
        heapq.heapify(q)
        while q:
            w, i = heapq.heappop(q)
            if w > d[i]:
                continue
            for j, l in self._kanten[i]:
                if w + l < d[j]:
                    d[j] = w + l
                    heapq.heappush(q, (d[j], j))

        def ziel(p):
            direkt = min([math.dist(s, p) for s in starts if self._begehbar(s, p)], default=math.inf)
            return min([direkt] + [w + math.dist(k, p) for w, k in zip(d, kn) if w + math.dist(k, p) < direkt and self._begehbar(k, p)])

        return ziel

    def zonenrand(self, tuer):
        x0, z0, x1, z1 = self.zonen_rechteck(tuer)
        r = R_SPIELER
        punkte = set()
        n = 8
        for i in range(n + 1):
            x, z = x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n
            punkte |= {(x, z0), (x, z1), (x0, z), (x1, z)}
        return [p for p in punkte if self._begehbar(p, p, r)] or [mitte((tuer[0][0] + tuer[1][0], tuer[0][1] + tuer[1][1]))]

    # --- Kennzahlen ---
    def sperren(self):
        """Mauerstuecke, die ringsum frei stehen."""
        offen = {(x, z) for x in range(self.b) for z in range(self.t)} - self.frei
        teile = []
        while offen:
            stapel, teil = [offen.pop()], set()
            while stapel:
                x, z = stapel.pop()
                teil.add((x, z))
                for dx in (-1, 0, 1):
                    for dz in (-1, 0, 1):
                        n = (x + dx, z + dz)
                        if n in offen:
                            offen.discard(n)
                            stapel.append(n)
            if not any(x in (0, self.b - 1) or z in (0, self.t - 1) for x, z in teil):
                teile.append(sorted(teil))
        return sorted(teile)

    def rundweg(self, teil):
        """Kuerzester Umlauf um eine Sperre: konvexe Huelle, einen Koerperradius davor. None, wenn anderes Mauerwerk im Weg ist."""
        ecken = [((x + dx) * ZELLE, (z + dz) * ZELLE) for x, z in teil for dx in (0, 1) for dz in (0, 1)]
        h = huelle(ecken)
        eigen = set(teil)
        for i, a in enumerate(h):
            b = h[(i + 1) % len(h)]
            n = max(1, int(math.dist(a, b) / 0.1))
            nx, nz = (b[1] - a[1]) / math.dist(a, b), -(b[0] - a[0]) / math.dist(a, b)
            for k in range(n + 1):
                p = (a[0] + (b[0] - a[0]) * k / n + nx * 0.7, a[1] + (b[1] - a[1]) * k / n + nz * 0.7)
                c = (math.floor(p[0] / ZELLE), math.floor(p[1] / ZELLE))
                if c not in self.frei and c not in eigen:
                    return None, h
        return sum(math.dist(h[i], h[(i + 1) % len(h)]) for i in range(len(h))) + 2 * math.pi * R_SPIELER, h

    def _lauf(self, x, z, dx, dz):
        n = 1
        for v in (1, -1):
            k = 1
            while (x + dx * v * k, z + dz * v * k) in self.frei:
                n, k = n + 1, k + 1
        return n

    def engste(self):
        breiten = {c: min(self._lauf(*c, 1, 0), self._lauf(*c, 0, 1)) for c in self.frei}
        b = min(breiten.values())
        return b * ZELLE, sum(1 for w in breiten.values() if w == b)

    def groesstes_quadrat(self):
        beste = (0, 0, 0)
        for x, z in sorted(self.frei, key=lambda c: (c[1], c[0])):
            n = 1
            while all((x + i, z + j) in self.frei for i in range(n + 1) for j in range(n + 1)):
                n += 1
            if n > beste[0]:
                beste = (n, x, z)
        return beste

    def freies_6x6(self):
        """Ein 3 x 3-Zellen-Feld ausserhalb aller Eingangszonen und ohne Kistenplatz, moeglichst nah an der Raummitte."""
        zonen = {c for t in self.tueren for c in self.zone(t)} | set(self.punkte["C"])
        kandidaten = [(x, z) for x, z in self.frei if all((x + i, z + j) in self.frei - zonen for i in range(3) for j in range(3))]
        return min(kandidaten, key=lambda c: (math.dist((c[0] + 1.5, c[1] + 1.5), (self.b / 2, self.t / 2)), c[1], c[0]), default=None), len(kandidaten)

    def laengste_sicht(self):
        p = [((x + dx) * ZELLE, (z + dz) * ZELLE) for x, z in self.frei for dx in (0.05, 0.5, 0.95) for dz in (0.05, 0.5, 0.95)]
        paare = sorted(((math.dist(a, b), i, j) for i, a in enumerate(p) for j, b in enumerate(p[:i]) if math.dist(a, b) > 16), reverse=True)
        for d, i, j in paare:
            if self.sieht(p[i], p[j], 0.2) and self.sieht(p[i], p[j]):
                return d, p[i], p[j]
        return 16.0, None, None

    def sicht_ab(self, tuer, strahlen=720, weit=80.0):
        """Sichtvieleck vom Auge eines Spielers in der Tueroeffnung (Mitte der Tuerzelle)."""
        (x, z), (ix, iz) = tuer
        auge = mitte((x, z))
        grund = math.atan2(iz, ix)
        punkte = []
        for i in range(strahlen + 1):
            w = grund + math.radians(-89 + 178 * i / strahlen)
            d = 0.0
            while d < weit:
                d += 0.05
                px, pz = auge[0] + math.cos(w) * d, auge[1] + math.sin(w) * d
                c = (math.floor(px / ZELLE), math.floor(pz / ZELLE))
                if c not in self.frei and c != (x, z):
                    break
            punkte.append((auge[0] + math.cos(w) * d, auge[1] + math.sin(w) * d))
        return auge, punkte

    def sichtbare_zellen(self, tuer):
        """Zellen, deren Mitte man aus der Tueroeffnung sieht: alle, und nur bis zum Ende des Nebels."""
        auge = mitte(tuer[0])
        alle = []
        for c in self.frei:
            m = mitte(c)
            n = max(1, math.ceil(math.dist(auge, m) / 0.05))
            if all((math.floor((auge[0] + (m[0] - auge[0]) * i / n) / ZELLE), math.floor((auge[1] + (m[1] - auge[1]) * i / n) / ZELLE)) in self.frei | {tuer[0]} for i in range(n + 1)):
                alle.append(c)
        return alle, [c for c in alle if math.dist(auge, mitte(c)) <= NEBEL_ENDE]

    def pruefe_felder(self):
        if self.felder is None:
            return None
        fehler, gedeckt = [], {}
        for x, z, b, t in self.felder:
            if (b, t) not in ((2, 2), (4, 4), (2, 4), (4, 2)):
                fehler.append(f"Feld {x},{z}: {b * 2} x {t * 2} m ist kein erlaubtes Maß")
            for i in range(b):
                for j in range(t):
                    if (x + i, z + j) in gedeckt:
                        fehler.append(f"Zelle {x + i},{z + j} doppelt gedeckt")
                    gedeckt[(x + i, z + j)] = True
            for ex, ez in ((x, z), (x + b, z), (x, z + t), (x + b, z + t)):
                if all((ex + dx, ez + dz) in self.frei for dx in (-1, 0) for dz in (-1, 0)):
                    fehler.append(f"Feldecke {ex},{ez} ohne Mauerwerk")
        for c in sorted(self.frei - set(gedeckt)):
            fehler.append(f"Zelle {c} ohne Feld")
        return sorted(set(fehler))


def mitte(c):
    return (c[0] + 0.5) * ZELLE, (c[1] + 0.5) * ZELLE


def huelle(p):
    p = sorted(set(p))

    def halb(q):
        h = []
        for a in q:
            while len(h) > 1 and (h[-1][0] - h[-2][0]) * (a[1] - h[-2][1]) - (h[-1][1] - h[-2][1]) * (a[0] - h[-2][0]) <= 0:
                h.pop()
            h.append(a)
        return h[:-1]

    return halb(p) + halb(p[::-1])


def reichweite(b):
    """Obergrenze fuer den Weg eines Spielers in der Auftauchzeit: Ausweichen, Dash und der Rest im besten Sprung mit Stiefeln."""
    s, zeit = b["player"], b["difficulty"]["emergeTime"]
    dash_zeit = s["dashDuration"]
    dodge_zeit = s["dodgeDuration"]
    tempo = s["maxSpeed"] * s["airSpeedMultiplier"] * (1 + s["perfectJumpSpeedBonus"]) * (1 + finde(b, "huntersBootsSpeed"))
    rest = max(0.0, zeit - dash_zeit - dodge_zeit)
    return s["dodgeSpeed"] * dodge_zeit + s["dashDistance"] + rest * tempo, s["maxSpeed"] * zeit + s["dashDistance"]


def finde(b, name):
    if isinstance(b, dict):
        if name in b:
            return b[name]
        for v in b.values():
            r = finde(v, name)
            if r is not None:
                return r
    return None


def messen(raum, b):
    voll, einfach = reichweite(b)
    noetig = voll + b["difficulty"]["playerDistance"]
    m = {"name": raum.name, "raster": [raum.b, raum.t], "zellen_frei": len(raum.frei), "flaeche": len(raum.frei) * 4,
         "noetig": noetig, "noetig_einfach": einfach + b["difficulty"]["playerDistance"]}
    zonen = {c for t in raum.tueren for c in raum.zone(t)}
    m["zonen_ganz_frei"] = all(c in raum.frei for t in raum.tueren for c in raum.zone(t))
    m["flaeche_ohne_zonen"] = len(raum.frei - zonen) * 4
    m["engste"], m["engste_zellen"] = raum.engste()
    m["quadrat"] = raum.groesstes_quadrat()[0] * 2
    m["frei6x6"], m["anzahl6x6"] = raum.freies_6x6()
    m["rundwege"] = []
    for teil in raum.sperren():
        l, h = raum.rundweg(teil)
        m["rundwege"].append({"sperre": [len(teil), min(c[0] for c in teil), min(c[1] for c in teil)], "laenge": l,
                              "spieler": l and l / b["player"]["maxSpeed"], "ghul": l and l / b["ghoul"]["speed"], "huelle": h})
    m["sicht"] = raum.laengste_sicht()
    m["felder"] = raum.pruefe_felder()
    m["tueren"] = []
    alle = [("G", c) for c in raum.punkte["G"]] + [("B", c) for c in raum.punkte["B"]]
    for t in raum.tueren:
        weg = raum.wege_ab(raum.zonenrand(t))
        wege = {f"{c[0]},{c[1]}": weg(mitte(c)) for _, c in alle}
        sicht, nah = raum.sichtbare_zellen(t)
        gut = [(a, c) for a, c in alle if wege[f"{c[0]},{c[1]}"] >= noetig]
        m["tueren"].append({"zelle": t[0], "wege": wege, "gut_G": sum(a == "G" for a, _ in gut), "gut_B": sum(a == "B" for a, _ in gut),
                            "gut_einfach": sum(w >= m["noetig_einfach"] for w in wege.values()),
                            "zellen_gut": sum(weg(mitte(c)) >= noetig for c in raum.frei),
                            "gut_sichtbar": sum(c in nah for _, c in gut),
                            "sicht_anteil": len(sicht) / len(raum.frei), "sicht_nebel": len(nah) / len(raum.frei),
                            "truhe": [round(weg(mitte(c)), 1) for c in raum.punkte["C"]]})
    if len(raum.tueren) > 1:
        d = [raum.wege_ab([mitte((a[0][0] + a[1][0], a[0][1] + a[1][1]))])(mitte((c[0][0] + c[1][0], c[0][1] + c[1][1])))
             for i, a in enumerate(raum.tueren) for c in raum.tueren[:i]]
        m["tuerwege"] = [min(d), max(d)]
    abst = [math.dist(mitte(a), mitte(c)) for i, (_, a) in enumerate(alle) for _, c in alle[:i]]
    m["punktabstand"] = min(abst, default=None)
    m["anzahl"] = {s: len(v) for s, v in raum.punkte.items()}
    return m


def main(argv):
    pfade, balance, zone, aus = [], "assets/balance.json", (3, 2), None
    it = iter(argv)
    for a in it:
        if a == "--balance":
            balance = next(it)
        elif a == "--zone":
            zone = tuple(int(v) for v in next(it).split("x"))
        elif a == "--json":
            aus = next(it)
        else:
            pfade.append(a)
    b = lade_balance(balance)
    alle = []
    for p in pfade:
        m = messen(Raum(p, zone), b)
        alle.append(m)
        print(f"== {m['name']}  {m['raster'][0]}x{m['raster'][1]} Zellen, frei {m['zellen_frei']} = {m['flaeche']} m2, ohne Zonen {m['flaeche_ohne_zonen']} m2")
        print(f"   engste Stelle {m['engste']} m ({m['engste_zellen']} Zellen), groesstes Quadrat {m['quadrat']} m, 6x6-Plaetze {m['anzahl6x6']}, Zonen ganz frei: {m['zonen_ganz_frei']}")
        for r in m["rundwege"]:
            print(f"   Rundweg um Sperre {r['sperre']}: " + (f"{r['laenge']:.1f} m, Spieler {r['spieler']:.1f} s, Ghul {r['ghul']:.1f} s" if r["laenge"] else "Huelle nicht frei"))
        print(f"   laengste Sichtlinie {m['sicht'][0]:.1f} m, Tuerwege {[round(v, 1) for v in m.get('tuerwege', [])]}, Punkte {m['anzahl']}, kleinster Punktabstand {m['punktabstand']}")
        print(f"   noetiger Abstand {m['noetig']:.1f} m (einfache Rechnung {m['noetig_einfach']:.1f} m)")
        for t in m["tueren"]:
            print(f"   Tuer {t['zelle']}: gueltig G {t['gut_G']} B {t['gut_B']} (einfach {t['gut_einfach']}), davon im Nebelradius sichtbar {t['gut_sichtbar']}, gueltige Zellen {t['zellen_gut']}, Sicht {t['sicht_anteil']:.0%} / bis Nebel {t['sicht_nebel']:.0%}, Truhe {t['truhe']}")
        print("   Gewoelbefelder:", "keine Angabe" if m["felder"] is None else m["felder"] or "alle gedeckt, jede Ecke auf Mauerwerk")
    if aus:
        with open(aus, "w", encoding="utf-8", newline="\n") as f:
            json.dump(alle, f, ensure_ascii=False, indent=1)
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main(sys.argv[1:]))
