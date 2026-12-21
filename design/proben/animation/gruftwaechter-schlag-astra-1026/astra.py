import bpy, json, struct, math, sys
from pathlib import Path
import numpy as np
from mathutils.bvhtree import BVHTree
from mathutils import Vector, Matrix
from collections import defaultdict

root = Path(__file__).resolve().parent
raw = (root/'vorlage/warden_r6.glb').read_bytes()
end = 20 + struct.unpack_from('<I', raw, 12)[0]
doc = json.loads(raw[20:end])
def data(i):
    a = doc['accessors'][i]
    b = doc['bufferViews'][a['bufferView']]
    typ = {5123:'H',5125:'I',5126:'f'}[a['componentType']]
    return np.frombuffer(raw, typ, b['byteLength']//np.dtype(typ).itemsize,
                         end+8+b.get('byteOffset',0)).reshape(a['count'],-1)

P,V,N,U,F = {},{},{},{},{}
for node in doc['nodes']:
    n = node['name']
    P[n] = np.array(node['translation'])
    m = doc['meshes'][node['mesh']]['primitives'][0]
    v,N[n],U[n] = [data(m['attributes'][k]) for k in ('POSITION','NORMAL','TEXCOORD_0')]
    V[n] = v + P[n]
    F[n] = data(m['indices']).reshape(-1,3)
I = np.eye(3)
def rot(axis,a):
    return np.array(Matrix.Rotation(math.radians(a),3,axis))
def X(a): return rot('X',a)
def Y(a): return rot('Y',a)
def Z(a): return rot('Z',a)

# Tick, Becken x/y/z, Hüftdrehung, Brustdrehung, Vorlage, Seite, Nicken,
# Oberarm vor/ab, Ellbogen, Hand Y/X/Z im Raum, Gegenarm vor/ab/beugen
keys = np.array([
[-24,0,0,0,0,0,0,0,0, 0,0,0,0,0,0, 0,0,0],
[-11,0,0,0,0,0,-1,0,1, 1,0,0,0,0,0, 1,0,0],
[0,0,0,0,0,0,0,0,0, 0,0,0,0,0,0, 0,0,0],
[15,.025,-.03,-.02,5,12,4,-3,-5, 14,6,6,10,0,-10, 14,4,8],
[40,.11,-.135,-.105,16,46,9,-10,-11, 45,25,10,19,-18,-59, 44,10,18],
[49,.12,-.16,-.11,18,51,10,-10,-12, 49,26,8,20,-20,-65, 47,11,18],
[54,.04,-.11,.01,2,27,12,-4,-12, 51,20,-7,16,-15,-50, 27,16,10],
[59,-.035,-.095,.09,-9,-9,16,3,-14, 58,9,-32,6,40,11, -9,21,0],
[62,-.08,-.09,.135,-15,-24,18,6,-14, 68,4,-35,4,21,54, -22,22,0],
[67,-.13,-.14,.11,-20,-52,24,11,5, 66,1,-29,-14,22,78, -44,34,-8],
[73,-.11,-.14,.11,-16,-43,18,8,9, 60,6,-21,-12,24,73, -35,32,-4],
[91,-.085,-.17,.055,-12,-32,24,9,16, 51,12,-15,-9,25,72, -29,30,1],
[110,-.04,-.14,.02,-6,-13,15,6,-4, 39,14,-4,-4,22,47, -12,22,5],
[132,.01,-.025,-.01,2,4,2,-1,-5, 11,5,3,3,5,6, 6,5,3],
[144,0,0,0,0,0,0,0,0, 0,0,0,0,0,0, 0,0,0],
[156,0,0,0,0,0,-1,0,1, 1,0,0,0,0,0, 1,0,0],
[168,0,0,0,0,0,0,0,0, 0,0,0,0,0,0, 0,0,0]])
# Monotone kubische Interpolation mit waagrechten Tangenten an Umkehrpunkten
slope = np.diff(keys[:,1:],axis=0)/np.diff(keys[:,0,None],axis=0)
tan = np.zeros_like(keys[:,1:])
a,b = slope[:-1],slope[1:]
np.divide(2*a*b,a+b,out=tan[1:-1],where=a*b>0)
def pose(t):
    i = max(0,keys[:,0].searchsorted(t)-1)
    h = keys[i+1,0]-keys[i,0]
    u = (t-keys[i,0])/h
    k = u*u*(3-2*u)
    x,y,z,hip,yaw,lean,side,nod,up,out,bend,hy,hx,hz,left,wide,curl = (
        (1-k)*keys[i,1:]+k*keys[i+1,1:]+h*u*(1-u)*((1-u)*tan[i]-u*tan[i+1]))
    R,W = {},{}
    def put(n,q,r):
        R[n] = r
        W[n] = (V[n]-P[n])@r.T+q
    def child(n,parent,r):
        q = W[parent][0]+R[parent]@(P[n]-V[parent][0])
        put(n,q,r)
    base = P['torso']+[x,y,z]
    body = Y(yaw)@Z(side)@X(lean)
    put('torso',base,body)
    child('head','torso',body@X(nod)@Y(-yaw*.74))
    child('eyes','head',R['head'])
    child('tabard','torso',Y(hip)@X(-lean*.5))
    for s,sign in [('l',-1),('r',1)]:
        thigh,shin,foot,arm,fore,hand = [j+'_'+s for j in ('thigh','shin','foot','upper_arm','forearm','hand')]
        # Zweigliedrige IK, Knie immer vor der Hüft-Knöchel-Linie
        q = base+Y(hip)@(P[thigh]-P['torso'])
        d = P[foot]-q
        L = np.linalg.norm(d)
        axis = d/L
        f = Y(hip*.5+sign*7)[:,2]
        f -= axis*(axis@f)
        f /= np.linalg.norm(f)
        v,w = P[shin]-P[thigh],P[foot]-P[shin]
        along = (L*L+v@v-w@w)/(2*L)
        knee = q+axis*along+f*math.sqrt(v@v-along**2)
        def align(a,b): return np.array(Vector(a).rotation_difference(Vector(b)).to_matrix())
        put(thigh,q,align(v,knee-q))
        put(shin,knee,align(w,P[foot]-knee))
        put(foot,P[foot],I)
        lift,spread,flex = (up,out,bend) if sign==1 else (left,-wide,curl)
        child(arm,'torso',body@Z(spread)@X(-lift))
        child(fore,arm,R[arm]@X(-flex))
        child(hand,fore,Y(hy)@X(hx)@Z(hz) if sign==1 else R[fore])
    # Unterarm dreht um seine Längsachse mit dem Griff
    fore='forearm_r'
    axis = Vector(P['hand_r']-P[fore]).normalized()
    delta = Matrix(R[fore].T@R['hand_r']).to_quaternion()
    twist = delta.to_swing_twist('Z')[1]
    child(fore,'upper_arm_r',R[fore]@np.array(Matrix.Rotation(.75*twist,3,axis)))
    child('pole','hand_r',R['hand_r'])
    child('lantern','pole',R['pole'])
    for v in W.values(): v[:,1] -= V['foot_r'][:,1].min()
    return W,R

def project(v):
    return (v[:,:2]-[0,1.6])*[240/math.tan(math.radians(35)),-240/math.tan(math.radians(35))]/(3-v[:,2:])+[427,240]

issues = defaultdict(list)
pairs = [('torso',n) for n in ('head','tabard','thigh_l','thigh_r','upper_arm_l','upper_arm_r')]
for s in ('l','r'):
    for chain in [('thigh','shin','foot'),('upper_arm','forearm','hand')]:
        pairs.extend((a+'_'+s,b+'_'+s) for a,b in zip(chain,chain[1:]))
pairs += [('hand_r','pole'),('pole','lantern')]
values = defaultdict(list)
def measure(label,val,low,high):
    values[label].append(val)
    if not low<=val<=high: issues[label].append(t)
def angle(r):
    return math.degrees(math.acos(np.clip((np.trace(r)-1)/2,-1,1)))
for t in range(-24,169):
    W,R = pose(t)
    for s in ('l','r'):
        def part(n): return n+'_'+s
        foot,shin,thigh,arm,fore,hand = map(part,('foot','shin','thigh','upper_arm','forearm','hand'))
        def point(n): return W[n][0]+R[n]@(P[n]-V[n][0])
        def segment(a,b): return R[a]@(P[b]-P[a])
        def flexion(v,w):
            return math.degrees(math.atan2(v[1]*w[2]-v[2]*w[1],v@w))
        measure('Knie '+s,flexion(segment(thigh,shin),segment(shin,foot)),0,135)
        measure('Ellbogen '+s,-flexion(P[fore]-P[arm],R[arm].T@segment(fore,hand)),0,145)
        measure('Schulter '+s,angle(R['torso'].T@R[arm]),0,120)
        measure('Hüfte '+s,angle(R[thigh]),0,100)
        measure('Handgelenk '+s,angle(R[fore].T@R[hand]),0,70)
        measure('Sohlenhöhe mm '+s,1000*W[foot][:,1].min(),-.01,.01)
        measure('Rutschen mm '+s,1000*np.max(abs(W[foot][:,[0,2]]-V[foot][:,[0,2]])),0,.01)
        for a,b in [(thigh,shin),(shin,foot),(arm,fore),(fore,hand)]:
            measure('Drehpunktfehler mm',1000*np.linalg.norm(point(a)+segment(a,b)-point(b)),0,.01)
    measure('Hals',angle(R['torso'].T@R['head']),0,60)
    measure('Bodenfreiheit mm',1000*min(v[:,1].min() for v in W.values()),-.01,.01)
    measure('Reichweite +Z (m)',W['lantern'][:,2].max(),-3,3)
    trees = {n:BVHTree.FromPolygons(v.tolist(),F[n].tolist(),all_triangles=True,epsilon=1e-6) for n,v in W.items()}
    for a,b in pairs:
        if not trees[a].overlap(trees[b]) and min(trees[a].find_nearest(v)[3] for v in W[b])>.0001: issues['Lücke '+a+' '+b].append(t)
    for n in ('hand_l','hand_r','forearm_l','forearm_r','upper_arm_l','upper_arm_r'):
        for j in ('head','tabard','thigh_l','thigh_r','torso'):
            if (j,n) not in pairs and trees[n].overlap(trees[j]): issues[n+' in '+j].append(t)
    for n in ('pole','lantern'):
        p = project(W[n])
        measure('Randabstand px '+n,min(p.min(),([854,480]-p).min()),0,480)
        if (p<0).any() or (p>=[854,480]).any(): issues['Rand '+n].append(t)
        for j in W:
            if j not in ('pole','lantern','hand_r') and trees[n].overlap(trees[j]): issues[n+' in '+j].append(t)
report = [
    "Gruftwächter R6 | #1026 | Tick -24 bis 168 einschließlich (193 Stichproben)",
    "Treffer 60 | 854 × 480 | 3 m | Augenhöhe 1,60 m | 70° vertikal",
    "Knie und Ellbogen positiv in Beugerichtung, Winkel in Grad.",
    "Prüfgrenzen Knie 0–135, Ellbogen 0–145, Schulter bis 120, Hüfte bis 100, Hals bis 60, Hand bis 70.",
    "Kontakt an 16 Übergängen per Dreiecksschnitt oder Abstand bis 0,1 mm.",
    "Boden, Sohlen und horizontale Fußbewegung mit 0,01 mm Toleranz.",
    "Bildrand über alle projizierten Ecken, ohne Verdeckungstest.",
    "", "Minimum / Maximum"]
report.extend(f"{n:24} {min(l):8.3f} / {max(l):8.3f}" for n,l in values.items())
report.append("")
if not issues:
    report.extend(["Gelenkverstöße, Lücken, Schweben, Bodendurchtritt, Rutschen jeweils 0.",
        "Stab außerhalb des Bildes in keinen Ticks. Laterne außerhalb in keinen Ticks.",
        "Keine Schnittflächen in den zusätzlich geprüften Arm- und Waffenpaaren."])
for n,l in issues.items(): report.append(n+" Ticks "+str(l))
(root/'pruefung.txt').write_text("\n".join(report)+"\n",encoding='utf8')
if issues: raise RuntimeError(dict(issues))
if "--check" in sys.argv: sys.exit(0)
import subprocess
from shutil import which
ff = which('ffmpeg')
img = bpy.data.images.load(str(root/'vorlage/warden_r6.png'))
img.colorspace_settings.name = 'Non-Color'
atlas = (np.array(img.pixels[:]).reshape(128,128,4)[::-1,:,:3]*255).round()
idx = 0
faces = []
for n,v in V.items():
    faces.append(F[n]+idx)
    idx += len(v)
faces = np.concatenate(faces)
uv = np.concatenate(list(U.values()))
yy,xx = np.mgrid[:480,:854]
def background(side):
    # Gedämpftes Streiflicht und zwei Kontaktschatten auf dem Prüfboden
    r = ((xx-427)/520)**2+((yy-210)/340)**2
    lum = 1.1-.43*r
    if side:
        z = (xx-365)/156
        ground = yy>=350
        shadow = ((z-.09)/.51)**2+((yy-423)/10)**2
    else:
        z = 549/np.maximum(yy-240,1)
        x = (xx-427)*z/343
        ground = yy>264
        shadow = ((abs(x)-.26)/.22)**2+((z-2.9)/.44)**2
    lum += ground*(.25-.27*np.exp(-shadow*.21)-.59*np.exp(-shadow))
    return np.clip(lum[:,:,None]*[76,83,98],0,255).astype('uint8')
bg = [background(i) for i in range(2)]
def render(t,W,R,side):
    v = np.concatenate([W[n] for n in V])
    norm = np.concatenate([N[n]@R[n].T for n in V])
    light = .81+.53*np.maximum(0,norm@[-.49,.72,.48])+.32*np.maximum(0,norm@[.68,.42,-.57])
    if side:
        p = v[:,[2,1]]*[156,-156]+[365,423]
        depth = 4-v[:,0]
    else:
        p = project(v)
        depth = 3-v[:,2]
    frame = bg[side].copy()
    # Pixelzentren in den Dreiecksrechtecken, perspektivisch korrekte UV und Z-Puffer
    tri = p[faces]
    lo = np.maximum(0,np.floor(tri.min(1)).astype(int))
    size = np.maximum(0,np.minimum([854,480],np.ceil(tri.max(1)).astype(int))-lo)
    count = size.prod(1)
    j = np.repeat(np.arange(len(tri)),count)
    k = np.arange(len(j))-(count.cumsum()-count)[j]
    x = lo[j,0]+k%size[j,0]
    y = lo[j,1]+k//size[j,0]
    a,b,c = tri.transpose(1,2,0)
    bx,by = b-a
    cx,cy = c-a
    dx,dy = x+.5-a[0,j],y+.5-a[1,j]
    det = bx*cy-by*cx
    inv = np.divide(1.,det,out=np.zeros_like(det),where=abs(det)>1e-10)
    u = (dx*cy[j]-dy*cx[j])*inv[j]
    w = (dy*bx[j]-dx*by[j])*inv[j]
    ok = (u>=0)&(w>=0)&(u+w<=1)&(inv[j]!=0)
    f = faces[j[ok]]
    bary = np.stack([1-u[ok]-w[ok],u[ok],w[ok]],axis=1)
    if side:
        z = (depth[f]*bary).sum(1)
    else:
        bary /= depth[f]
        z = 1/bary.sum(1)
        bary *= z[:,None]
    x,y = x[ok],y[ok]
    buf = np.full((480,854),np.inf)
    np.minimum.at(buf,(y,x),z)
    first = z==buf[y,x]
    x,y,f,bary = x[first],y[first],f[first],bary[first]
    tx,ty = ((uv[f]*bary[:,:,None]).sum(1)*128).astype(int).T%128
    rgb = atlas[ty,tx]*(light[f]*bary).sum(1)[:,None]
    if 0<=t<60:
        eye = (f[:,0]>=sum(len(V[n]) for n in list(V)[:list(V).index('eyes')]))
        start = sum(len(V[n]) for n in list(V)[:list(V).index('eyes')])
        rgb[eye & (f[:,0]<start+len(V['eyes']))] = [255,32,20]
    frame[y,x] = rgb.clip(0,255)
    return frame

def pipe(path,args):
    return subprocess.Popen([ff,'-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgb24',
        '-s','854x480','-r','60','-i','-',*args,str(root/path)],stdin=subprocess.PIPE)
samples = [-12,25,49,57,60,67,91,116,144]
for side,name in enumerate(('spiel','seite')):
    out = pipe('warden_'+name+'.mp4',['-c:v','libx264','-preset','fast','-crf','13','-pix_fmt','yuv420p'])
    for t in (samples if '--test' in sys.argv else range(-24,168)):
        frame = render(t,*pose(t),side)
        out.stdin.write(frame.tobytes())
    out.stdin.close()
    assert out.wait()==0