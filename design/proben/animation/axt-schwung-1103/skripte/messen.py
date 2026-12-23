"""Messungen an den wirklich gezeichneten Matrizen (AXT_LOG der Probe, eine Zeile je Bild = je Tick, Kameraraum).

Aufruf (Blenders Python): python -I messen.py <wurzel des repositorys> <log> [<log> ...]
Je Log: Durchdringung Axt+Faust+Ärmel gegen Pistole+Pistolenärmel über alle Ticks, kleinster Abstand, Reichweite im Bild,
größter Sprung zwischen zwei Ticks, Axtkopf (Lage, im Bild, Verdeckung, Ärmelanteil) an den Treffer-Ticks.
Gegenprobe: derselbe Zähler muss Durchstiche melden, wenn die Axt in die Pistole geschoben wird.
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from netze import lade  # noqa: E402
from raum import BREITE, HOEHE, NAHEBENE, abstand, durchstiche, projiziere, raster, wende  # noqa: E402

wurzel = sys.argv[1]
ordner = os.path.join(wurzel, "design/proben/animation/axt-schwung-1103/modell")
modelle = os.path.join(wurzel, "assets/models")
axt = lade(os.path.join(ordner, "axt_faust_probe.glb"))[0]["axe"]
hand = lade(os.path.join(modelle, "club_hand.glb"))[0]
pistole = lade(os.path.join(modelle, "pistol.glb"))[0]
phand = lade(os.path.join(modelle, "pistol_hand.glb"))[0]
NETZE = [axt, hand["arm_cuff"], hand["arm_forearm"],
         pistole["stock"], pistole["barrel"], pistole["cock"], pistole["fittings"],
         phand["arm_cuff"], phand["arm_forearm"]]
KOPF = axt[0][:, 2] > 0.15                                     # Ecken des Axtkopfs in der Datei
KOPF_D = np.all(KOPF[axt[1]], axis=1)
TREFFER = 0.25                                                 # WeaponPose.StrikeEnd


def lies(pfad):
    for zeile in open(pfad, encoding="utf-8"):
        w = zeile.split()
        werte = np.array(w[3:], dtype=np.float64)
        yield int(w[0]), float(w[1]), float(w[2]), werte.reshape(-1, 4, 4)


def gezeichnet(frames):
    return [(wende(v, m), d) for (v, d), m in zip(NETZE, frames)]


def im_bild(ecken):
    p = projiziere(ecken)
    return (ecken[:, 2] >= NAHEBENE) & (p[:, 0] >= 0) & (p[:, 0] <= BREITE) & (p[:, 1] >= 0) & (p[:, 1] <= HOEHE)


def bild_werte(n, stufe=3):
    marken = [(n[0][0], n[0][1][~KOPF_D], 1), (n[0][0], n[0][1][KOPF_D], 4), (*n[1], 2), (*n[2], 2)]
    marken += [(*teil, 3) for teil in n[3:]]
    alles = raster(marken, stufe)
    frei = raster([(n[0][0], n[0][1][KOPF_D], 4)], stufe)
    kopf_px = int((alles == 4).sum()) * stufe * stufe
    verdeckt = 1 - (alles == 4).sum() / max((frei == 4).sum(), 1)
    return kopf_px, float(verdeckt), float((alles == 2).mean())


for pfad in sys.argv[2:]:
    stiche_alle, stiche_bei, naechster, reich, reich_bei = 0, [], np.inf, 0.0, 0
    vorher, sprung, sprung_bei, sprung3, draussen, draussen_bei = None, 0.0, 0, 0.0, 0.0, 0
    bilder, treffer, getroffen, probe = 0, [], False, None
    for bild, schwung, ausholen, frames in lies(pfad):
        bilder += 1
        n = gezeichnet(frames)
        mein, anderes = n[:3], n[3:]
        s = durchstiche(mein, anderes)
        if s:
            stiche_alle += s
            stiche_bei.append(bild)
        naechster = min(naechster, abstand(mein, anderes))
        for ecken, _ in mein[:2]:
            drin = im_bild(ecken)
            if drin.any():
                r = float(np.linalg.norm(ecken[drin], axis=1).max())
                if r > reich:
                    reich, reich_bei = r, bild
        kopf = n[0][0][KOPF]
        mitte = projiziere(kopf).mean(0)
        raus = 1 - im_bild(kopf).mean()
        if raus > draussen:
            draussen, draussen_bei = float(raus), bild
        if vorher is not None:
            weg = float(np.linalg.norm(mitte - vorher[0]))
            if weg > sprung:
                sprung, sprung_bei = weg, bild
            sprung3 = max(sprung3, float(np.linalg.norm(kopf.mean(0) - vorher[1])))
        vorher = (mitte, kopf.mean(0))
        # Das erste gezeichnete Bild am oder nach dem Treffer jedes Schwungs.
        if schwung < TREFFER - 0.03:
            getroffen = False
        elif schwung < 0.75 and not getroffen and schwung >= TREFFER - 0.03:
            getroffen = True
            treffer.append((bild, schwung, mitte.round().astype(int).tolist(), *bild_werte(n), 1 - im_bild(kopf).mean()))
        if probe is None:
            probe = n
    ruhe = bild_werte(probe)
    # Gegenprobe: die Axt mit dem Kopf in die Pistole schieben.
    ziel = np.vstack([e for e, _ in probe[3:7]]).mean(0)
    schub = probe[0][0] + (ziel - probe[0][0][KOPF].mean(0))
    kontrolle = durchstiche([(schub, probe[0][1])], probe[3:])
    print(f"== {os.path.basename(pfad)}: {bilder} Bilder (Ticks)")
    print(f"  Durchstiche Axt/Faust/Ärmel gegen Pistole/Pistolenärmel: {stiche_alle} in {len(stiche_bei)} Bildern {stiche_bei[:12]}"
          f"; Gegenprobe (Axt in die Pistole geschoben): {kontrolle}")
    print(f"  kleinster Abstand Ecke-Ecke: {naechster * 1000:.0f} mm (geschrumpfter Raum)")
    print(f"  Reichweite Axt/Faust/Stulpe im Bild: max {reich:.3f} m (Bild {reich_bei})")
    print(f"  größter Schritt Kopfmitte je Tick: {sprung:.0f} px (Bild {sprung_bei}), {sprung3 * 1000:.0f} mm")
    print(f"  Kopf höchstens zu {draussen:.0%} außerhalb des Bildes (Bild {draussen_bei})")
    print(f"  Ruhe: Kopf {ruhe[0]} px, verdeckt {ruhe[1]:.0%}, Ärmel {ruhe[2]:.1%} des Bildes")
    for bild, schwung, mitte, px, verdeckt, aermel, raus in treffer:
        print(f"  Treffer Bild {bild} (Schwung {schwung:.2f}): Kopf {mitte}, {px} px, verdeckt {verdeckt:.0%}, "
              f"außerhalb {raus:.0%}, Ärmel {aermel:.1%}")
