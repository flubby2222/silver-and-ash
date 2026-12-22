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
# Gegenversatz des Ärmels im Dateisystem mit gespiegelter x-Achse.
r = math.radians(15)
shift = (.021565*math.cos(r), .021565*math.sin(r), .008)
mouth = tuple(x+y for x,y in zip((-.054,-.0594,-.1008),shift))
direction = (-.52,-.39,-1)
end = max(vertices,key=lambda p: math.hypot(*p))
print("Unterarm zur Handachse in Ruhe (Grad)", angle(direction,end))
print("Manschette zur Handachse (Grad)", angle(direction,
      [a-b for a,b in zip(pivot,mouth)]))

# Waffe und Manschette mit Hand sind starr. Das bewegliche Rohr prüfen die Core-Tests.
def points(parts):
    return set(p for part in parts for t in tris(part) for p in t)

def depth(p, kick, env, click):
    x,y,z = p
    roll = math.radians(15-25*env)
    lift = math.radians(14*kick+40*env)
    up = -x*math.sin(roll)+y*math.cos(roll)
    return (.263-.035*kick-.020*env-click+z*math.cos(lift)-up*math.sin(lift))*.5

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
    offset = (.134565+.01*env, -.075+.012*kick+click-tap, .263-.035*kick-.02*env-click)
    shoulder = (.736877,-.341709,-.752088)
    axis = [s-t-v for s,t,v in zip(shoulder,offset,orientation(pivot,kick,env))]
    return angle(orientation(direction,kick,env),axis)

print("Drehung am Ärmelgelenk (Grad)", "Ruhe", joint(0,0,0,0),
      "Schuss",joint(1,0,0,0), "Nachladen",joint(0,1,0,0))

# Die x-Koordinate ist vom Kippen um x und dem Auf und Ab unabhängig.
# Innerhalb des Bilds gilt z >= x / tan(horizontaler halber Öffnungswinkel).
def lower_bound(ps):
    halfwidth = math.tan(math.radians(35))*16/9
    return min((.134565+.01*e-x*math.cos(r)-y*math.sin(r))*.5/halfwidth
               for _,e,_ in poses() for r in [math.radians(15-25*e)] for x,y,z in ps)

cuff_faces = tris(hand["arm_cuff"])
for name,ps in [("Pistole",points(gun.values())),
                ("Hand",{p for t in cuff_faces[96:] for p in t}),
                ("Manschette",{p for t in cuff_faces[:96] for p in t})]:
    print(name, "Luft im Bild mindestens (mm)", round(lower_bound(ps)*1000-5,2))
    for label,seq in [("Ruhe",[(0,0,0)]),("Bewegung",poses())]:
        print(name,label,"Luft zur Nahebene in mm",round(1000*min(depth(p,*s) for s in seq for p in ps)-5,2))
# Die GLB hat an Farbstufen und harten Normalen getrennte Indizes.
# Geometrisch gleiche Punkte für die Kantenprüfung zusammenfassen.
from collections import Counter, defaultdict

def components(faces):
    neighbors = defaultdict(set)
    for a,b,c in faces:
        neighbors[a].update((b,c))
        neighbors[b].update((a,c))
        neighbors[c].update((a,b))
    while neighbors:
        pending = [next(iter(neighbors))]
        group = set()
        while pending:
            p = pending.pop()
            if p not in group:
                group.add(p)
                pending.extend(neighbors.pop(p))
        yield [t for t in faces if t[0] in group]

previous = out.parent/"astra"
assert (out/"pistol.glb").read_bytes() == (previous/"pistol.glb").read_bytes()
assert fabric == pixels(previous/"pistol_hand.glb")
original = read(previous/"pistol_hand.glb")
def check_shift(a,b):
    assert len(a)==len(b)
    error = max(math.dist(p,tuple(x+y for x,y in zip(q,shift)))
                for t,u in zip(a,b) for p,q in zip(t,u))
    print("Abweichung Arm in Ruhe (mm)",error*1000)
    assert error < 1e-6

check_shift(tris(hand["arm_forearm"]),tris(original["arm_forearm"]))
old = tris(original["arm_cuff"])
check_shift(cuff_faces[:96],old[:96])
parts = sorted(components(cuff_faces[96:]),key=len)
prior = sorted(components(old[96:]),key=len)
print("Teilnetze vorher/nachher",list(map(len,prior)),list(map(len,parts)))
# Der Ballen weicht der Manschette nur entlang der Unterarmachse aus.
def vertices_of(part):
    return {p for face in part for p in face}

before = vertices_of(prior[0])
after = vertices_of(parts[0])
assert len(before) == len(after) == 52
moves = []
for p in after - before:
    q = max(before - after, key=lambda v: angle([x-y for x,y in zip(p,v)],direction))
    moves.append(math.dist(q,p))
    assert angle([x-y for x,y in zip(p,q)], direction) > 179.99
print("Ballen",len(moves),"Punkte versetzt, maximal (mm)",max(moves)*1000)
for part in parts[1:-1]:
    assert sorted(part) in [sorted(t) for t in prior]
back = parts[-1]
edges = Counter((a,b) for t in back for a,b in zip(t,t[1:]+t[:1]))
assert all(a!=b and n==1 and edges[b,a]==1 for (a,b),n in edges.items())
v_count = len(set(p for t in back for p in t))
assert v_count-len(edges)//2+len(back) == 2
print("Rücken mit Zeigefinger", v_count, "Punkte",len(edges)//2,"Kanten",len(back),"Dreiecke")

# Laufmittelachse aus pistol.py. Tiefenwerte und Bildschirmwinkel in Ruhe,
# bei vollem Rückstoß und bei voller Neigung ohne Nachladestoß.
def barrel_angles(grip):
    result = []
    for kick,env in ((0,0),(1,0),(0,1)):
        line = []
        for z in (.020,.152):
            x,y,d = orientation((0,.007*1.8,z*1.8),kick,env)
            depth_cam = d + grip[2] - .035*kick - .02*env
            line.append(((x+grip[0]+.01*env)/depth_cam,
                         (y+grip[1]+.012*kick)/depth_cam))
        (x0,y0),(x1,y1) = line
        result.append(round(math.degrees(math.atan2(y1-y0,x0-x1)),1))
    return result

for grip in ((.095,-.08,.18),(.106,-.026,.265),(.134565,-.075,.263)):
    print("Neigung der Laufachse",grip,barrel_angles(grip))

# Heller Rüschensaum im Vergleichsblatt. Nur die zusammenhängende Fläche
# ab einem Punkt innerhalb des Saums messen, damit der Lauf nicht mitzählt.
def rim(i, j, seed, threshold=96):
    x0, y0 = j*width/3, i*320
    x1 = round(x0+1708/3)
    x0 = round(x0)
    todo = [(x0+seed[0],y0+seed[1])]
    seen = set()
    while todo:
        x,y = todo.pop()
        if (x,y) in seen or not (x0<=x<x1 and y0<=y<y0+320):
            continue
        r,g,b,_ = rgba[y*width+x]
        if min(r,g)<threshold or b<85:
            continue
        seen.add((x,y))
        todo.extend(((x+1,y),(x-1,y),(x,y+1),(x,y-1)))
    if seen:
        left = min(x for x,y in seen if not (i==1 and j==0 and y-y0>303))-x0
        # In der ersten Reihe grenzen die hellen Metallbeschläge
        # direkt an den Stoff. Oben am äußeren Ende des Saums messen.
        limit = (418,432,470)[j] if i==0 else 0
        top = min(y for x,y in seen if x-x0>=limit)-y0
        return len(seen),left,top,round(100*top/320,1),round(100*left/(x1-x0),1)

data = lesen((out/"vergleich.png").read_bytes())
width = data[0]
rgba = als_rgba(*data)
seeds = [[(370,291),(375,302),(410,290)],
         [(470,238),(495,262),(457,309)],
         [(503,292),(515,311),None]]
for i,row in enumerate(seeds):
    for j,seed in enumerate(row):
        if seed:
            print("Saum", i,j, rim(i,j,seed))

# Rüschensaum im maximal geneigten Nachladebild, ohne vertikalen Stoß.
# Die Extrempunkte der Projektion können außerhalb des Spielbildes liegen.
def reload_projection(p):
    x,y,z = orientation(p,0,1)
    f = 240/math.tan(math.radians(35))
    return (427+f*(x+.144565)/(z+.243),240-f*(y-.075)/(z+.243))

rim_points = {p for face in cuff_faces[:96] for p in face}
projection = [reload_projection(p) for p in rim_points if orientation(p,0,1)[2]+.243>.01]
print("Projektion", min(x for x,y in projection)/8.54,min(y for x,y in projection)/4.8)
