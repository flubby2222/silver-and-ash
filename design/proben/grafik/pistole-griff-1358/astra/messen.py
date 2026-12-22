"""python messen.py – Kontrolle der exportierten GLB-Dateien, ohne Blender."""
import math
from pathlib import Path
import sys

out = Path(__file__).resolve().parent
sys.path.insert(0, str(out.parents[4] / "tools"))
from png_schlank import lesen, als_rgba

# Nur den Leser übernehmen, der restliche Quelltext bearbeitet die Klinge.
src = (out.parent/"runde-5/quelle/faust_in_manschette.py").read_text(encoding="utf8")
exec(src[:src.index("def sub")])

def pixels(path):
    b = path.read_bytes()
    return als_rgba(*lesen(b[b.index(b"\x89PNG"):b.index(b"IEND")+8]))

def triangles(part):
    return sorted(tuple(sorted(t)) for t in tris(part))

d3 = out.parent/"runde-3/D3/pistol.glb"
d6 = out.parent/"runde-6/D6/pistol.glb"
gun = read(out/"pistol.glb")
hand = read(out/"pistol_hand.glb")
assert pixels(d3) == pixels(out/"pistol.glb")
for name, part in gun.items():
    expected = read(d6 if name=="cock" else d3)[name]
    assert triangles(part)==triangles(expected), name
    print(name, len(tris(part)), "Dreiecke identisch")

leather = pixels(out.parents[4]/"assets/models/blade_fist.glb")
fabric = pixels(out/"pistol_hand.glb")
assert all(leather[i]==fabric[i] for i in range(80*128,112*128) if i%128<64)

# Die beiden unverformten Teile aus arm.py haben je 96 Dreiecke.
# Der Export hängt die Hand hinter die Manschette.
def distances(faces):
    pts = set(p for face in faces for p in face)
    assert len(pts) == 50
    return sorted(math.dist(a,b) for a in pts for b in pts if a<b)

for name, original in read(d3.with_name("pistol_hand.glb")).items():
    before = distances(tris(original))
    after = distances(tris(hand[name])[:96])
    print(name, "max. Abweichung der Punktabstände in mm",
          max(abs(a-b) for a,b in zip(before,after))*1000)

def angle(a,b):
    dot = sum(x*y for x,y in zip(a,b))
    return math.degrees(math.acos(min(1,dot/math.hypot(*a)/math.hypot(*b))))

pivot,vertices,_ = hand["arm_forearm"]
direction = (-.52,-.39,-1)
end = max(vertices,key=lambda p: math.hypot(*p))
print("Unterarm zur Handachse in Ruhe (Grad)", angle(direction,end))
print("Manschette zur Handachse (Grad)", angle(direction,
      [a-b for a,b in zip(pivot,(-.054,-.0594,-.1008))]))

# Waffe und Manschette mit Hand sind starr. Das bewegliche Rohr prüfen die Core-Tests.
def points(parts):
    return set(p for part in parts for t in tris(part) for p in t)

def depth(p, kick, env, click):
    x,y,z = p
    roll = math.radians(15-25*env)
    lift = math.radians(14*kick+40*env)
    up = -x*math.sin(roll)+y*math.cos(roll)
    return (.265-.035*kick-.020*env-click+z*math.cos(lift)-up*math.sin(lift))*.5

def poses():
    for i in range(101):
        t = i/100
        yield t,0,0
        for w in (.5,1):
            u = min(1,t/.2,max(0,(.92-t)/.12))
            env = w*u*u*(3-2*u)
            click = .012*w*math.sin(math.pi*(t-.92)/.08) if t>.92 else 0
            yield 0,env,click

def orientation(p, kick, env):
    x,y,z = p
    r = math.radians(15-25*env)
    a = math.radians(14*kick+40*env)
    up = -x*math.sin(r)+y*math.cos(r)
    return (-x*math.cos(r)-y*math.sin(r), up*math.cos(a)+z*math.sin(a),
            z*math.cos(a)-up*math.sin(a))

def joint(kick, env, click, tap):
    offset = (.106+.01*env, -.026+.012*kick+click-tap, .265-.035*kick-.02*env-click)
    shoulder = (.729877,-.292709,-.758088)
    axis = [s-t-v for s,t,v in zip(shoulder,offset,orientation(pivot,kick,env))]
    return angle(orientation(direction,kick,env),axis)

print("Drehung am Ärmelgelenk (Grad)", "Ruhe", joint(0,0,0,0),
      "Schuss",joint(1,0,0,0), "Nachladen",joint(0,1,0,0))

# Die x-Koordinate ist vom Kippen um x und dem Auf und Ab unabhängig.
# Innerhalb des Bilds gilt z >= x / tan(horizontaler halber Öffnungswinkel).
def lower_bound(ps):
    halfwidth = math.tan(math.radians(35))*16/9
    return min((.106+.01*e-x*math.cos(r)-y*math.sin(r))*.5/halfwidth
               for _,e,_ in poses() for r in [math.radians(15-25*e)] for x,y,z in ps)

cuff_faces = tris(hand["arm_cuff"])
for name,ps in [("Pistole",points(gun.values())),
                ("Hand",{p for t in cuff_faces[96:] for p in t}),
                ("Manschette",{p for t in cuff_faces[:96] for p in t})]:
    print(name, "Luft im Bild mindestens (mm)", round(lower_bound(ps)*1000-5,2))
    for label,seq in [("Ruhe",[(0,0,0)]),("Bewegung",poses())]:
        print(name,label,"Luft zur Nahebene in mm",round(1000*min(depth(p,*s) for s in seq for p in ps)-5,2))
