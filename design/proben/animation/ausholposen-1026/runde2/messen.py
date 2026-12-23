"""Schreibt messung.txt: Spruenge je Tick, Durchdringung, Boden, stehende Haende/Fuesse, Kopf in der Kopfzone,
Naht und Umriss der Fledermaus. Gemessen am echten Ablauf (lauf.json) Tick fuer Tick.

Aufruf (Blender-Python): python messen.py <lauf.json> <ordner mit ghoul.glb, ghoul_strong.glb>
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bild          # noqa: E402
import rig           # noqa: E402
import pruef         # noqa: E402
import ghul as G     # noqa: E402
import fledermaus as F   # noqa: E402

ARME = ["upper_arm_nx", "forearm_nx", "upper_arm_px", "forearm_px"]
RUMPF = ["torso", "head", "jaw", "thigh_nx", "shin_nx", "thigh_px", "shin_px"]
out = []


def zeile(s=""):
    print(s)
    out.append(s)


# ---------------------------------------------------------------------------------------------- Ghul
def arm_netz(m, r, seite):
    v, t, k = pruef.netz(m, r, ["upper_arm_" + seite, "forearm_" + seite])
    # Kanten am Schultergelenk zaehlen nicht: dort steckt der Arm immer im Rumpf
    schulter = (r["upper_arm_" + seite] @ np.r_[0, 0, 0, 1])[:3]
    weit = (np.linalg.norm(v[k[:, 0]] - schulter, axis=1) > 0.12) & (np.linalg.norm(v[k[:, 1]] - schulter, axis=1) > 0.12)
    return v, t, k[weit]


def stiche(m, r):
    rumpf = pruef.netz(m, r, RUMPF)
    a = {s: arm_netz(m, r, s) for s in ("nx", "px")}
    n = sum(int(pruef.schnitte(a[s], rumpf).sum()) for s in a)
    return n + int(pruef.schnitte(a["nx"], a["px"]).sum())


def ghul_reihe(m, m_lauf, art, tab, name):
    """Je Tick: Ecken aller Teile (Figur-Raum, mit Blickdrehung der Figur ausgenommen)."""
    reihe = []
    for x in m_lauf[name]:
        pose, figur = G.heute(x) if art == "heute" else G.neu(tab, x)
        reihe.append((x, pose, G.rahmen(m, pose, figur)))
    return reihe


def ghul(lauf, ordner):
    for datei in ("ghoul.glb", "ghoul_strong.glb"):
        m = G.modell(os.path.join(ordner, datei))
        tab = G.erholung_tabelle(m)   # eine Tabelle je Modell: die Schultern des Starken sitzen anders
        ruhe = G.rahmen(m, G.ruhe())
        boden_ruhe = min(G.tiefster(m, ruhe, n) for n in m.namen)
        zeile(f"== {datei}: Ruhe tiefster Punkt {boden_ruhe * 1000:.0f} mm, Arm-Kanten durch Rumpf/Gegenarm in Ruhe {stiche(m, ruhe)}")
        for art in ("heute", "neu"):
            for name in ("ghul_bleibt", "ghul_weicht"):
                reihe = ghul_reihe(m, lauf, art, tab, name)
                # erster Angriff: vom Ausholen bis 40 Ticks nach Ende der Erholung
                von = next(x["t"] for x, _, _ in reihe if x["state"] == "WindingUp") - 3
                bis = von + 3 + 30 + 36 + 40
                sprung, wo, boden, wob, kanten, wok = 0.0, "", 0.0, "", 0, ""
                sprung_erh = 0.0
                for i in range(von, bis):
                    x, _, r = reihe[i]
                    _, _, r0 = reihe[i - 1]
                    d = max(float(np.linalg.norm(m.welt(r, n) - m.welt(r0, n), axis=1).max()) for n in m.namen)
                    if d > sprung:
                        sprung, wo = d, f"Tick {x['t']} r={x['r']} {x['state']}"
                    if x["state"] == "Recovering":
                        sprung_erh = max(sprung_erh, d)
                    tief = min(G.tiefster(m, r, n) for n in m.namen)
                    if tief < boden:
                        boden, wob = tief, f"Tick {x['t']} r={x['r']} {min(m.namen, key=lambda n: G.tiefster(m, r, n))}"
                    k = stiche(m, r)
                    if k > kanten:
                        kanten, wok = k, f"Tick {x['t']} r={x['r']} {x['state']}"
                zeile(f"{art:5} {name:12} groesster Sprung je Tick {sprung * 100:5.1f} cm ({wo}); in der Erholung {sprung_erh * 100:5.1f} cm")
                zeile(f"      {'':12} tiefster Punkt {boden * 1000:5.0f} mm ({wob}); Arm-Kanten durch Koerper hoechstens {kanten} ({wok})")
        if datei == "ghoul.glb":
            stehen(m, tab)
            zone(m, tab)
    zeile("")


def stehen(m, tab):
    """Wie weit wandern Haende und Zehen, solange sie tragen (nicht in der Hebephase)?"""
    for s in ("nx", "px"):
        h, z = [], []
        for r, (pose, figur) in enumerate(tab[:-1]):
            R = G.rahmen(m, pose, figur)
            von, bis = G.ZURUECK[s]
            if r <= von:
                h.append((R["forearm_" + s] @ np.r_[m.hand[s], 1])[:3])
            z.append((R["shin_" + s] @ np.r_[m.zeh[s], 1])[:3])
        h, z = np.array(h), np.array(z)
        zeile(f"Hand {s}: Wandern vom Aufschlag bis zum Abheben (r 0..{G.ZURUECK[s][0]}) "
              f"{np.linalg.norm(h - h.mean(0), axis=1).max() * 100:.1f} cm; Zehen {s} ganze Erholung "
              f"{np.linalg.norm(z - z.mean(0), axis=1).max() * 100:.1f} cm")


def zone(m, tab):
    """Kopfmitte gegen die Trefferzone des Kopfes (BodySizes.Ghoul: Hoehe 0,69..0,95, vorn 0,22..0,44, |x| <= 0,11)."""
    zeile("Kopfmitte in der Erholung (Hoehe/vorn/seitlich in m; * = ausserhalb der Kopfzone):")
    teile = []
    for r, (pose, figur) in enumerate(tab):
        k = G.kopf(m, G.rahmen(m, pose, figur))
        aus = not (0.69 <= k[1] <= 0.95 and 0.22 <= k[2] <= 0.44 and abs(k[0]) <= 0.11)
        teile.append(f"r{r}:{k[1]:.2f}/{k[2]:.2f}/{k[0]:+.2f}{'*' if aus else ''}")
    for i in range(0, len(teile), 6):
        zeile("  " + "  ".join(teile[i:i + 6]))


# ---------------------------------------------------------------------------------------------- Fledermaus
def fledermaus(lauf):
    m = F.modell()
    paare = {s: pruef.nahtpaare(m, "wing_in_" + s, "wing_out_" + s) for s in ("nx", "px")}

    def netze(r):
        return (pruef.netz(m, r, ["body", "head", "jaw"]),
                {s: pruef.netz(m, r, ["wing_in_" + s, "wing_out_" + s]) for s in ("nx", "px")})

    R, Fr = netze(F.rahmen(m, "heute", 0))
    basis = {s: pruef.schnitte(Fr[s], R) for s in Fr}
    # Ausholen im echten Ablauf: Ticks mit SpitWindUpProgress > 0, dazu der Tick der Ankuendigung
    warn = next(x["t"] for x in lauf["speien"] if "BatSpitWindUp" in x["events"])
    spat = next(x["t"] for x in lauf["speien"] if "BatSpat" in x["events"] and x["t"] > warn)
    zeile(f"Echter Ablauf Speien: Ankuendigung Tick {warn}, Schuss Tick {spat} ({spat - warn} Ticks)")
    zeile("Messung ueber 8 Phasen des Fluegelschlags (im Spiel beliebig), Ticks 0..36:")
    for art in ("heute", "a", "b"):
        sprung, rumpf_n, kreuz_n, spalt = 0.0, 0, 0, 0.0
        for phase in range(8):
            F.PHASE = phase * (60.0 / 7.0) / 8.0
            vor = None
            for t in range(0, 37):
                r = F.rahmen(m, art, t)
                rumpf, f = netze(r)
                rumpf_n = max(rumpf_n, sum(int((pruef.schnitte(f[s], rumpf) & ~basis[s]).sum()) for s in f))
                kreuz_n = max(kreuz_n, int(pruef.schnitte(f["nx"], f["px"]).sum() + pruef.schnitte(f["px"], f["nx"]).sum()))
                spalt = max(spalt, max(pruef.naht(m, r, "wing_in_" + s, "wing_out_" + s, paare[s]) for s in paare))
                if vor is not None:
                    sprung = max(sprung, max(float(np.linalg.norm(m.welt(r, n) - m.welt(vor, n), axis=1).max()) for n in m.namen))
                vor = r
        F.PHASE = 0.0
        zeile(f"{art:5} groesster Sprung je Tick {sprung * 100:5.1f} cm; Fluegelkanten durch Rumpf hoechstens {rumpf_n}; "
              f"Fluegel durch Fluegel {kreuz_n}; Naht klafft hoechstens {spalt * 100:.1f} cm")
    umrisse(m)
    zeile("")


def umrisse(m):
    """Umriss aus Spielersicht: Aehnlichkeit mit dem naechsten Bild des Fluegelschlags (IoU, 1 = gleich)."""
    zeile("Umriss aus Spielersicht (Auge 1,6 m, Fledermaus 2,4 m). Breite x Hoehe in Pixeln; Zahl dahinter: groesste")
    zeile("Uebereinstimmung mit irgendeiner Phase des normalen Schlags (IoU; kleiner = leichter als Ankuendigung lesbar):")
    for dist in (4.0, 7.5, 9.0):
        kam = bild.Kamera((0, 1.6, dist), (0, 2.4, 0))

        def maske(r):
            p = bild.Puffer()
            m.zeichnen(p, kam, r)
            return p.iz > 0

        flap = []
        for k in range(24):
            flap.append(maske(F.rahmen(m, "heute", k * (60 / 7) / 24)))
        for art in ("heute", "a", "b"):
            teile = []
            for t in (0, 3, 6, 9, 15, 23):
                mk = maske(F.rahmen(m, art, t))
                ys, xs = np.nonzero(mk)
                iou = max((mk & g).sum() / (mk | g).sum() for g in flap)
                teile.append(f"t{t} {np.ptp(xs) + 1}x{np.ptp(ys) + 1} {iou:.2f}")
            zeile(f"  {dist:3.1f} m {art:5} " + " | ".join(teile))


def main():
    lauf = G.lade_lauf(sys.argv[1])
    zeile("Messung Probe #1026 Runde 2 (messen.py, Core-Ablauf aus lauf.json)")
    zeile("")
    zeile("---- Ghul, Hieb und Erholung ----")
    ghul(lauf, sys.argv[2])
    zeile("---- Fledermaus, Speien ----")
    fledermaus(lauf)
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "messung.txt"), "w", encoding="utf-8") as f:
        f.write("\n".join(out) + "\n")


if __name__ == "__main__":
    main()
