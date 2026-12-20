import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bilder_lib as B
root = os.path.abspath(os.path.join(B.HERE, "..", "..", "..", ".."))
m = lambda n: os.path.join(root, "assets", "models", n + ".glb")
rows = [[B.labeled(B.ansicht(m(n), az=a, size=(360, 480), mode="hell", d=7, ty=ty, fov=40, eye=ty), n) for n, ty in (("crypt_warden_rest", 1.1), ("ghoul", 0.9), ("ghoul_strong", 0.9), ("gorm", 1.6)) for a in (30,)]]
B.save_png(B.grid(rows), "D:/Game/.claude/worktrees/grafik-1325/design/proben/grafik/gruftwaechter-1325/_alt4.png")
