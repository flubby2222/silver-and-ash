"""Sechs Ansichten mit dem Modellrenderer der Probe."""
from pathlib import Path
out = Path(__file__).resolve().parent
__file__ = str(out.parent / "blatt2_kopf.py")
exec(compile(Path(__file__).read_text(encoding="utf8"), __file__, "exec"))
tempfile.tempdir = str(out)
clear()
cam = camera()
objects = []
for name in ["pistol", "pistol_hand"]:
    group = load(str(out), name+".glb", name)
    place(group, Matrix(), name)
    objects.extend(group)

views = [("Rechts", (-1,.08,.04)), ("Links", (1,.08,0)), ("Vorn", (-.24,-.25,1)),
         ("Oben", (-.08,1,-.08)), ("Hinten", (-.4,.28,-1)), ("Daumen und Manschette", (.84,.66,-.48))]
sheet = np.zeros((880, 1500, 3)) + FOG_COLOR
for i, (title, d) in enumerate(views):
    x,y = i%3*500, i//3*440
    text(sheet,title,x+12,y+6,20)
    c = V(0,-.038,-.045) if i!=5 else V(.012,-.025,-.065)
    tile = render(objects, cam, G(c+V(*d).normalized()*.9), G(c), 18 if i!=5 else 12, (496,400))
    sheet[y+38:y+438,x+2:x+498] = tile[:400,:496]
save_png(sheet[::-1], str(out/"ansichten.png"))
# Dieselbe Kamera, Brennweite und Beleuchtung an beiden Modellen.
detail = np.zeros((572, 1440, 3)) + FOG_COLOR
for i, folder in enumerate([out.parent/"astra", out]):
    clear()
    cam = camera()
    meshes = []
    for name in ("pistol", "pistol_hand"):
        group = load(str(folder), name+".glb", name)
        place(group, Matrix(), name)
        meshes.extend(group)
    c = V(-.026,-.008,-.049)
    d = V(.84,.66,-.48)
    image = render(meshes, cam, G(c+d.normalized()*.9), G(c), 4.7, (716,520))
    x = i*720
    text(detail,["Runde 1   /   Vorher", "Runde 2   /   Nachher"][i],x+12,8,24)
    detail[48:568,x+2:x+718] = image[:520,:716]
save_png(detail[::-1], str(out/"kerbe.png"))
Path(out/"pistole_txt.png").unlink(missing_ok=True)
