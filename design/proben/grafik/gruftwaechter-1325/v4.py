import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bilder_lib as B
H = B.HERE
root = os.path.abspath(os.path.join(H, "..", "..", "..", ".."))
old = os.path.join(root, "assets", "models", "crypt_warden_rest.glb")
new = os.path.join(H, "warden_k2.glb")
def row(glb, tag):
    return [B.labeled(B.ansicht(glb, az=a, size=(300, 400), mode="hell", d=7, ty=1.2, fov=40, eye=1.3, tag=tag), f"{tag} {a}") for a in (0, 90, 180, 35)]
B.save_png(B.grid([row(old, "alt"), row(new, "neu")]), os.path.join(H, "_v4.png"))
