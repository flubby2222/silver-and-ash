"""Misst die Todestabellen (.tod) je Tick und macht die Gegenproben. Python von Blender (numpy).

Aufruf:  python messung.py <Repository> <Ordner mit den Tabellen>        -> Text auf die Ausgabe
Grenzen wie beim abgenommenen Ghul-Tod (runde3): tief 5 mm, Rutschen 8 mm je Tick und 60 mm in Summe, Ruck 45 mm je Tick
(Aenderung der Bewegung von Tick zu Tick), Schweben am Ende 20 mm, Durchdringung am Ende hoechstens 12 mm mehr als am Start.

Rutschen = wie weit sich der ruhigste Aufliegepunkt (bis 10 mm ueber dem Boden) eines Koerpers in einem Tick waagrecht
bewegt; ein Teil, das um einen Punkt kippt oder rollt, rutscht damit nicht.
"""
import os
import sys

import numpy as np

import gemeinsam as g
import skelett
import waechter

LIFT = waechter.LIFT


def netz(repo, figur):
    datei = "crossbow_skeleton_rest.glb" if figur == "skelett" else "warden_r6.glb"
    return {n: (e, i) for n, _, e, i in g.lade_glb(os.path.join(repo, "assets", "models", datei))}


def koerper(repo, figur, urspruenge, zuordnung):
    """Je Koerper: Name, Ecken (wie in der Datei), Dreiecke."""
    teile = netz(repo, figur)
    namen = [n for n, _ in skelett.KNOCHEN] if figur == "skelett" else list(waechter.TEILE)
    aus = []
    for k, name in enumerate(namen):
        ecken, tris, n = [], [], 0
        for teil, nr in zuordnung:
            e, i = teile[teil]
            t = i.reshape(-1, 3)
            t = t[nr[t[:, 0]] == k]
            if not len(t):
                continue
            benutzt = np.unique(t)
            neu = np.zeros(len(e), int)
            neu[benutzt] = np.arange(len(benutzt)) + n
            ecken.append(e[benutzt])
            tris.append(neu[t])
            n += len(benutzt)
        aus.append((name, np.vstack(ecken), np.vstack(tris)))
    return aus


def lagen(teile, urspruenge, bilder):
    """Je Koerper ein Feld Ticks x Ecken x 3."""
    aus = []
    for k, (_, ecken, _) in enumerate(teile):
        p = np.empty((len(bilder), len(ecken), 3))
        for t in range(len(bilder)):
            p[t] = (ecken - urspruenge[k]) @ g.matrix(g.q_norm(bilder[t, k, 3:])).T + bilder[t, k, :3]
        aus.append(p)
    return aus


def abstand_dreiecke(punkte, ecken, tris):
    """Kleinster Abstand jedes Punkts zur Oberflaeche."""
    a, b, c = ecken[tris[:, 0]], ecken[tris[:, 1]], ecken[tris[:, 2]]
    n = np.cross(b - a, c - a)
    laenge = np.linalg.norm(n, axis=1)
    gut = laenge > 1e-10
    a, b, c, n = a[gut], b[gut], c[gut], n[gut] / laenge[gut, None]
    aus = np.full(len(punkte), np.inf)
    for s in range(0, len(punkte), 64):
        p = punkte[s:s + 64, None, :]
        hoehe = ((p - a) * n).sum(-1)
        fuss = p - hoehe[..., None] * n
        innen = np.ones(hoehe.shape, bool)
        rand = np.full(hoehe.shape, np.inf)
        for u, v in ((a, b), (b, c), (c, a)):
            d = v - u
            innen &= (np.cross(d, fuss - u) * n).sum(-1) >= 0
            lam = np.clip(((p - u) * d).sum(-1) / (d * d).sum(-1), 0, 1)
            rand = np.minimum(rand, np.linalg.norm(p - u - lam[..., None] * d, axis=-1))
        aus[s:s + 64] = np.where(innen, np.abs(hoehe), rand).min(1)
    return aus


def innen(punkte, ecken, tris):
    """Liegt der Punkt im (geschlossenen) Netz? Mehrheit aus drei Strahlen."""
    a, b, c = ecken[tris[:, 0]], ecken[tris[:, 1]], ecken[tris[:, 2]]
    e1, e2 = b - a, c - a
    stimmen = np.zeros(len(punkte), int)
    for richtung in ((0.5377, 0.6101, 0.5818), (-0.7071, 0.1234, 0.6964), (0.2111, -0.8777, -0.4301)):
        d = np.array(richtung)
        h = np.cross(d, e2)
        det = (e1 * h).sum(-1)
        gut = np.abs(det) > 1e-12
        for s in range(0, len(punkte), 128):
            o = punkte[s:s + 128, None, :] - a[gut]
            u = (o * h[gut]).sum(-1) / det[gut]
            q = np.cross(o, e1[gut])
            v = (q @ d) / det[gut]
            weit = (q * e2[gut]).sum(-1) / det[gut]
            treffer = (u >= 0) & (v >= 0) & (u + v <= 1) & (weit > 1e-9)
            stimmen[s:s + 128] += treffer.sum(1) % 2
    return stimmen >= 2


def nah(a, b, rand):
    return (a.min(0) - rand <= b.max(0)).all() and (b.min(0) - rand <= a.max(0)).all()


GELENKPAARE = {frozenset(x) for x in (("torso", "head"), ("torso", "eyes"), ("head", "eyes"), ("torso", "tabard"),
    ("torso", "thigh_l"), ("torso", "thigh_r"), ("thigh_l", "shin_l"), ("thigh_r", "shin_r"), ("shin_l", "foot_l"),
    ("shin_r", "foot_r"), ("torso", "upper_arm_l"), ("torso", "upper_arm_r"), ("upper_arm_l", "forearm_l"),
    ("upper_arm_r", "forearm_r"), ("forearm_l", "hand_l"), ("forearm_r", "hand_r"), ("pole", "lantern"), ("hand_r", "pole"))}


def tiefen(teile, p, t):
    """Je Paar (a in b): groesste Tiefe in mm."""
    aus = {}
    for i, (ni, _, _) in enumerate(teile):
        for j, (nj, _, tj) in enumerate(teile):
            if i == j or frozenset((ni, nj)) in GELENKPAARE or not nah(p[i][t], p[j][t], 0.0):
                continue
            pi, pj = p[i][t], p[j][t]
            drin = pi[((pi >= pj.min(0)) & (pi <= pj.max(0))).all(1)]
            if not len(drin):
                continue
            drin = drin[innen(drin, pj, tj)]
            if len(drin):
                aus[(ni, nj)] = float(abstand_dreiecke(drin, pj, tj).max() * 1000)
    return aus


def schwebend(teile, p, t):
    """Koerper, die weder den Boden noch (mittelbar) ein aufliegendes Teil beruehren: (Name, Hoehe mm)."""
    liegt = [float(q[t, :, 1].min()) <= 0.020 for q in p]
    weiter = True
    while weiter:
        weiter = False
        for i, (_, _, ti) in enumerate(teile):
            if liegt[i]:
                continue
            for j, (_, _, tj) in enumerate(teile):
                if not liegt[j] or not nah(p[i][t], p[j][t], 0.021):
                    continue
                if (abstand_dreiecke(p[i][t], p[j][t], tj).min() <= 0.020 or abstand_dreiecke(p[j][t], p[i][t], ti).min() <= 0.020
                        or innen(p[i][t], p[j][t], tj).any()):
                    liegt[i] = weiter = True
                    break
    return [(teile[i][0], float(p[i][t, :, 1].min() * 1000)) for i in range(len(teile)) if not liegt[i]]


def rutschen(teile, p, ab):
    """(groesster Schritt je Tick, (Name, Tick)), (groesste Summe, Name), in mm, ab Tick `ab`."""
    je, wo, summe, wer = 0.0, ("-", 0), 0.0, "-"
    for (name, _, _), q in zip(teile, p):
        s = 0.0
        for t in range(ab, len(q) - 1):
            m = (q[t, :, 1] <= 0.010) & (q[t + 1, :, 1] <= 0.010)
            if not m.any():
                continue
            v = float(np.linalg.norm((q[t + 1, m] - q[t, m])[:, [0, 2]], axis=1).min() * 1000)
            s += v
            if v > je:
                je, wo = v, (name, t + 1)
        if s > summe:
            summe, wer = s, name
    return je, wo, summe, wer


def ruck(teile, p):
    """(groesster Ruck in der Luft, Liste darueber), (groesster beim Aufschlag, Name, Tick) in mm.
    Aufschlag = der Eckpunkt ist in diesem oder im naechsten Tick am Boden (bis 10 mm)."""
    luft, ueber, auf = 0.0, [], (0.0, "-", 0)
    for (name, _, _), q in zip(teile, p):
        voll = np.concatenate([q[:1], q])   # vor Tick 0 steht die Figur still
        a = np.linalg.norm(voll[2:] - 2 * voll[1:-1] + voll[:-2], axis=2) * 1000
        unten = (voll[2:, :, 1] <= 0.010) | (voll[1:-1, :, 1] <= 0.010)
        if unten.any() and float(a[unten].max()) > auf[0]:
            t = int(np.where(unten, a, 0).max(1).argmax())
            auf = (float(a[unten].max()), name, t + 1)
        frei = np.where(unten, 0, a).max(1)
        luft = max(luft, float(frei.max()))
        if frei.max() > 45:
            ueber.append((name, int(frei.argmax()) + 1, float(frei.max()), int((frei > 45).sum())))
    return (luft, sorted(ueber, key=lambda u: -u[2])), auf


def gelenke(teile, p, urspruenge, bilder):
    """Nur Waechter: Beugung und Beugerichtung von Knie und Ellbogen, Luecke an den Gelenken."""
    nr = {n: i for i, (n, _, _) in enumerate(teile)}
    pivot = urspruenge

    def ort(teil, punkt, t):
        k = nr[teil]
        return g.matrix(g.q_norm(bilder[t, k, 3:])) @ (punkt - pivot[k]) + bilder[t, k, :3]

    def dreh(teil, t):
        return g.matrix(g.q_norm(bilder[t, nr[teil], 3:]))

    fehler, werte = [], {}
    ketten = [("Knie " + s, "thigh_" + s, "shin_" + s, "foot_" + s, "torso", 160) for s in "lr"]
    ketten += [("Ellbogen " + s, "upper_arm_" + s, "forearm_" + s, "hand_" + s, "torso", 150) for s in "lr"]
    for name, oben, unten, ende, rumpf, hoechst in ketten:
        a0, b0, c0 = (pivot[nr[n]] for n in (oben, unten, ende))
        knie = name.startswith("Knie")
        beugung, falsch = [], 0
        for t in range(len(bilder)):
            a, b, c = ort(oben, a0, t), ort(oben, b0, t), ort(unten, c0, t)
            u, v = b - a, c - b
            w = float(np.degrees(np.arccos(np.clip(u @ v / np.linalg.norm(u) / np.linalg.norm(v), -1, 1))))
            beugung.append(w)
            if knie:
                # Um die Querachse des Oberschenkels: Plus = Knie nach vorn. Mehr als 5 Grad dagegen ist ueberstreckt.
                x = dreh(oben, t) @ np.array([1.0, 0, 0])
                if np.degrees(np.arctan2(np.cross(u, v) @ x, u @ v)) < -5:
                    falsch += 1
                continue
            achse = (c - a) / max(np.linalg.norm(c - a), 1e-9)
            aus = (b - a) - achse * ((b - a) @ achse)
            if w > 25 and np.linalg.norm(aus) > 1e-6:
                # Ellbogen nach hinten aussen, mit dem Rumpf gedreht (Art Bible Regel 34/35).
                soll = dreh(rumpf, t) @ waechter.ellbogenpol(1 if name.endswith("r") else -1)
                soll = soll - achse * (soll @ achse)
                if np.linalg.norm(soll) > 0.2 and aus @ soll / np.linalg.norm(aus) / np.linalg.norm(soll) < -0.25:
                    falsch += 1
        werte[name] = (max(beugung), falsch)
        if max(beugung) > hoechst or falsch:
            fehler.append(f"{name}: max {max(beugung):.0f} Grad, {falsch} Ticks verkehrt herum")
    luecke = 0.0
    for kind, eltern in (("shin_l", "thigh_l"), ("shin_r", "thigh_r"), ("foot_l", "shin_l"), ("foot_r", "shin_r"),
                         ("forearm_l", "upper_arm_l"), ("forearm_r", "upper_arm_r"), ("hand_l", "forearm_l"),
                         ("hand_r", "forearm_r"), ("lantern", "pole")):
        for t in range(len(bilder)):
            c = pivot[nr[kind]]
            luecke = max(luecke, float(np.linalg.norm(ort(kind, c, t) - ort(eltern, c, t)) * 1000))
    return fehler, werte, luecke


def reichweite(p):
    alle = np.concatenate(p, axis=1)
    vorn = float(alle[:, :, 2].max())
    hinten = float(alle[:, :, 2].min())
    seite = float(np.abs(alle[:, :, 0]).max())
    ende = float(alle[-1, :, 1].max())
    naehe = {}
    for d in (1.5, 2.0, 2.5):
        abstand = np.linalg.norm(alle - np.array([0, 1.6, d]), axis=2).min(1)
        naehe[d] = (float(abstand.min()), int(abstand.argmin()))
    ruhig = 0
    for t in range(1, len(alle)):
        if np.abs(alle[t] - alle[t - 1]).max() > 0.002:
            ruhig = t
    return vorn, hinten, seite, ende, naehe, ruhig


def miss(repo, figur, urspruenge, zuordnung, bilder, lang=True):
    """Liefert (Zeilen, Menge der roten Pruefungen)."""
    teile = koerper(repo, figur, urspruenge, zuordnung)
    p = lagen(teile, urspruenge, bilder)
    zeilen, rot = [], set()

    tief, wo = 0.0, ("-", 0)
    for (name, _, _), q in zip(teile, p):
        d = -q[:, :, 1].min(1) * 1000
        if d.max() > tief:
            tief, wo = float(d.max()), (name, int(d.argmax()))
    zeilen.append(f"tief        {tief:6.1f} mm ({wo[0]}, Tick {wo[1]})   Grenze 5")
    if tief > 5:
        rot.add("tief")

    senk = 0.0 if figur == "skelett" else LIFT
    start = max(float(np.linalg.norm(q[0] - (e - [0, senk, 0]), axis=1).max()) for (_, e, _), q in zip(teile, p)) * 1000
    zeilen.append(f"Tick 0      {start:6.1f} mm Abstand zur Ruhehaltung der Datei")

    ab = 54 if figur == "skelett" else 0
    # Der Wappenrock ist Stoff und traegt nichts: er zaehlt beim Rutschen nicht.
    fest = [i for i, (n, _, _) in enumerate(teile) if figur == "skelett" or n != "tabard"]
    je, wo, summe, wer = rutschen([teile[i] for i in fest], [p[i] for i in fest], ab)
    zeilen.append(f"Rutschen    {je:6.1f} mm je Tick ({wo[0]}, Tick {wo[1]}), Summe hoechstens {summe:.0f} mm ({wer}), "
                  f"ab Tick {ab}   Grenze 8 / 60")
    if je > 8 or summe > 60:
        rot.add("rutschen")
    if ab:
        je, wo, summe, wer = rutschen(teile, p, 0)
        zeilen.append(f"            im ganzen Fall {je:.0f} mm je Tick ({wo[0]}), Summe {summe:.0f} mm ({wer}): lose Teile, ohne Grenze")

    (groesst, ueber), (auf, wer_auf, t_auf) = ruck(teile, p)
    zeilen.append(f"Ruck        {groesst:6.1f} mm je Tick in der Luft   Grenze 45; darueber: "
                  + (", ".join(f"{n} {a:.0f} (Tick {t}, {m}x)" for n, t, a, m in ueber[:6]) or "nichts")
                  + (f" und {len(ueber) - 6} weitere" if len(ueber) > 6 else ""))
    if ueber:
        rot.add("ruck")
    zeilen.append(f"Aufschlag   {auf:6.1f} mm ({wer_auf}, Tick {t_auf}): Stoss am Boden, ohne Grenze")

    frei = schwebend(teile, p, len(bilder) - 1)
    zeilen.append("schwebt     " + (", ".join(f"{n} {h:.0f} mm" for n, h in frei) or "kein Teil am Ende ohne Auflage (20 mm)"))
    if frei:
        rot.add("schwebt")

    vorher, nachher = tiefen(teile, p, 0), tiefen(teile, p, len(bilder) - 1)
    zu = sorted(((v - vorher.get(k, 0.0), k, v) for k, v in nachher.items() if v - vorher.get(k, 0.0) > 12), reverse=True)
    zeilen.append(f"Durchdring. am Ende {len(zu)} Paare mehr als 12 mm tiefer als am Start (verbundene Teile ausgenommen)"
                  + (": " + ", ".join(f"{a} in {b} {v:.0f} mm" for _, (a, b), v in zu[:6]) if zu else ""))
    if zu:
        rot.add("durchdringung")

    if figur == "waechter":
        fehler, werte, luecke = gelenke(teile, p, urspruenge, bilder)
        zeilen.append("Gelenke     " + ", ".join(f"{n} bis {w:.0f} Grad" for n, (w, _) in werte.items())
                      + f"; Luecke hoechstens {luecke:.0f} mm; " + (" / ".join(fehler) or "Beugerichtung richtig"))
        if fehler or luecke > 20:
            rot.add("gelenk")

    if lang:
        vorn, hinten, seite, hoehe, naehe, ruhig = reichweite(p)
        zeilen.append(f"Platz       nach vorn {vorn:.2f} m, hinten {-hinten:.2f} m, seitlich {seite:.2f} m; Hoehe am Ende {hoehe:.2f} m; "
                      f"ruhig ab Tick {ruhig}")
        zeilen.append("Kamera      Auge 1,6 m hoch in d Metern vor der Figur, kleinster Abstand eines Eckpunkts: "
                      + ", ".join(f"d {d}: {a:.2f} m (Tick {t})" for d, (a, t) in naehe.items()))
    return zeilen, rot


def gegenproben(repo, figur, urspruenge, zuordnung, bilder):
    """Jede absichtlich kaputte Tabelle muss die genannte Pruefung rot machen."""
    namen = [n for n, _ in skelett.KNOCHEN] if figur == "skelett" else list(waechter.TEILE)
    ende = len(bilder) - 1

    def tiefer(b):
        b[:, :, 1] -= 0.02

    def hoeher(b):
        b[:, :, 1] += 0.10

    def gleiten(b):
        for t in range(60, len(b)):
            b[t, :, 0] += 0.003 * (t - 59)

    def sprung(b):
        b[20:, :, 0] += 0.10

    def arm_im_rumpf(b):
        rumpf = namen.index("brust" if figur == "skelett" else "torso")
        arm = namen.index("unterarm_l" if figur == "skelett" else "forearm_l")
        teile = koerper(repo, figur, urspruenge, zuordnung)
        p = lagen(teile, urspruenge, b[ende:])
        ziel = (p[rumpf][0].max(0) + p[rumpf][0].min(0)) / 2
        b[ende, arm, :3] += ziel - (p[arm][0].max(0) + p[arm][0].min(0)) / 2

    def knie_durch(b):
        schien, fuss, schenkel = (namen.index(n) for n in ("shin_l", "foot_l", "thigh_l"))
        for t in range(10, len(b)):
            knie = b[t, schien, :3].copy()
            hueftachse = g.matrix(g.q_norm(b[t, schenkel, 3:])) @ np.array([1.0, 0, 0])
            drehung = g.q_achse(hueftachse, -70)
            for k in (schien, fuss):
                b[t, k, :3] = g.matrix(drehung) @ (b[t, k, :3] - knie) + knie
                b[t, k, 3:] = g.q_mal(drehung, b[t, k, 3:])

    proben = [("2 cm tiefer", tiefer, "tief"), ("10 cm hoeher", hoeher, "schwebt"), ("gleitet 3 mm je Tick", gleiten, "rutschen"),
              ("10 cm Sprung bei Tick 20", sprung, "ruck"), ("Unterarm im Rumpf", arm_im_rumpf, "durchdringung")]
    if figur == "waechter":
        proben.append(("Knie 70 Grad verkehrt herum", knie_durch, "gelenk"))
    zeilen = []
    for name, tat, pruefung in proben:
        kopie = bilder.copy()
        tat(kopie)
        _, rot = miss(repo, figur, urspruenge, zuordnung, kopie, lang=False)
        zeilen.append(f"  {name:30s} -> {pruefung}: {'rot (gut)' if pruefung in rot else 'NICHT ERKANNT'}")
    return zeilen


if __name__ == "__main__":
    repo, ordner = sys.argv[1:3]
    for figur in ("skelett", "waechter"):
        for fassung in ("A", "B"):
            urspruenge, zuordnung, bilder = g.lies(os.path.join(ordner, f"{figur}_{fassung}.tod"))
            zeilen, rot = miss(repo, figur, urspruenge, zuordnung, bilder)
            print(f"== {figur} {fassung} ({len(bilder)} Ticks)")
            for z in zeilen:
                print("  " + z)
            print("  rot: " + (", ".join(sorted(rot)) or "nichts"))
            if fassung == "A":
                print("  Gegenproben an " + figur + " A:")
                for z in gegenproben(repo, figur, urspruenge, zuordnung, bilder):
                    print("  " + z)
            sys.stdout.flush()
