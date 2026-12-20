import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bilder_lib as B
H = B.HERE
root = os.path.abspath(os.path.join(H, "..", "..", "..", ".."))
old = os.path.join(root, "assets", "models", "crypt_warden_rest.glb")
new = os.path.join(H, "warden_k2.glb")
PAR = {"head": "torso", "eyes": "head", "tabard": "torso", "upper_arm_l": "torso", "forearm_l": "upper_arm_l", "hand_l": "forearm_l",
       "upper_arm_r": "torso", "forearm_r": "upper_arm_r", "hand_r": "forearm_r", "pole": "hand_r", "lantern": "pole",
       "shin_l": "thigh_l", "foot_l": "shin_l", "shin_r": "thigh_r", "foot_r": "shin_r"}
os.makedirs(os.path.join(H, "bilder"), exist_ok=True)
# Spielersicht: Auge 1,6 m, Blick geradeaus, 70 Grad, 854x480 -> hier 427x240 je Bild
def sicht(glb, tag):
    out = []
    for d in (3, 6):
        out.append(B.labeled(B.ansicht(glb, az=20, size=(427, 240), mode="spiel", d=d, eye=1.6, ty=1.45, fov=70, raum=True, tag=tag), f"{tag} {d} m"))
    out.append(B.labeled(B.ansicht(glb, az=90, size=(240, 240), mode="hell", d=7, eye=1.3, ty=1.2, fov=40, tag=tag), f"{tag} Seite"))
    return out
B.save_png(B.grid([sicht(old, "alt"), sicht(new, "neu")]), os.path.join(H, "bilder", "vergleich_alt_neu.png"))
# Drei Haltungen
P = {
 "Ruhe": {},
 "Stab hoch": {"torso": (-12, 0, 0), "upper_arm_r": (-110, 0, 0), "forearm_r": (-30, 0, 0), "pole": (-40, 0, 0), "head": (10, 0, 0)},
 "gebueckt": {"torso": (35, 0, 0), "head": (-25, 0, 0), "thigh_l": (-25, 0, 0), "shin_l": (40, 0, 0), "thigh_r": (-25, 0, 0), "shin_r": (40, 0, 0),
              "upper_arm_l": (20, 0, 0), "forearm_l": (-25, 0, 0)},
}
row = [B.labeled(B.ansicht(new, parents=PAR, angles=a, az=60, size=(330, 440), mode="hell", d=7, eye=1.3, ty=1.2, fov=40, tag="neu"), n) for n, a in P.items()]
B.save_png(B.grid([row]), os.path.join(H, "bilder", "haltungen.png"))
row = [B.labeled(B.ansicht(new, az=a, size=(300, 400), mode="hell", d=7, ty=1.2, fov=40, eye=1.3, tag="neu"), f"neu {a}") for a in (0, 90, 180)]
row.append(B.labeled(B.ansicht(new, az=35, size=(300, 400), mode="hell", d=7, ty=1.2, fov=40, eye=3.5, tag="neu"), "schraeg oben"))
B.save_png(B.grid([row]), os.path.join(H, "bilder", "ansichten.png"))
