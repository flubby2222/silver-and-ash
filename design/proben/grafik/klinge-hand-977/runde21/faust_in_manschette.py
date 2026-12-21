import json,struct,sys
def read(path):
    b=open(path,'rb').read()
    jl=struct.unpack_from('<I',b,12)[0]
    j=json.loads(b[20:20+jl]); data=b[20+jl+8:]
    out={}
    for n in j['nodes']:
        if 'mesh' not in n: continue
        p=j['meshes'][n['mesh']]['primitives'][0]
        def acc(i):
            a=j['accessors'][i]; v=j['bufferViews'][a['bufferView']]
            return a,v.get('byteOffset',0)+a.get('byteOffset',0)
        a,o=acc(p['attributes']['POSITION'])
        piv=n.get('translation',[0,0,0])
        pts=[tuple(struct.unpack_from('<3f',data,o+12*i)) for i in range(a['count'])]
        a,o=acc(p['indices'])
        fmt='<I' if a['componentType']==5125 else '<H'; sz=4 if fmt=='<I' else 2
        idx=[struct.unpack_from(fmt,data,o+sz*i)[0] for i in range(a['count'])]
        out[n['name']]=(piv,pts,idx)
    return out
def tris(part,addpiv=True):
    piv,pts,idx=part
    P=[tuple(pts[i][k]+piv[k] for k in range(3)) for i in range(len(pts))]
    return [(P[idx[i]],P[idx[i+1]],P[idx[i+2]]) for i in range(0,len(idx),3)]
def sub(a,b): return (a[0]-b[0],a[1]-b[1],a[2]-b[2])
def cross(a,b): return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def dot(a,b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
def hit(o,d,t):
    ab=sub(t[1],t[0]);ac=sub(t[2],t[0]);p=cross(d,ac);det=dot(ab,p)
    if abs(det)<1e-12: return None
    to=sub(o,t[0]);u=dot(to,p)/det
    if u<0 or u>1: return None
    q=cross(to,ab);v=dot(d,q)/det
    if v<0 or u+v>1: return None
    return dot(ac,q)/det
D=[(0.31,0.17,0.93),(0.93,0.31,0.17),(-0.17,0.93,0.31),(-0.6,-0.5,0.62),(0.2,-0.95,-0.2)]
D=[(0.31,0.17,0.93),(0.93,0.31,0.17),(-0.17,0.93,0.31),(-0.6,-0.5,0.62),(0.2,-0.95,-0.2)]
def inside(pt,mesh):
    return sum(1 for d in D if sum(1 for t in mesh if (h:=hit(pt,d,t)) is not None and h>0)%2==1)>2

# Runde 21 (Issue #977, Befund MeleeHandleInCuffTests): Der Handgelenk-Ansatz der Faust (Teil 'sword' von blade_fist.glb)
# reichte bis 4 cm hinter die Muendung der Manschette und stand seitlich aus ihr heraus. Jeder Eckpunkt hinter der Muendung,
# der nicht in der Manschette liegt, wird bei gleichem z zur Achse der Manschette hin gezogen, bis er darin liegt. Das Bild
# aendert sich nicht: Der Ansatz liegt hinter dem Handschuh, im Aermel.
# Aufruf: python -I faust_in_manschette.py <ordner mit blade_fist.glb und blade_fist_hand.glb> [K, Standard 0.4] [K, Standard 0.5]
d=sys.argv[1]
K=float(sys.argv[2]) if len(sys.argv)>2 else 0.4
w=read(d+'/blade_fist.glb'); h=read(d+'/blade_fist_hand.glb')
cuff=tris(h['arm_cuff'])
cz=[c[2] for t in cuff for c in t]; front=max(cz); mouth=min(z for z in cz if z>front-0.01)
cx=sum(c[0] for t in cuff for c in t)/(3*len(cuff)); cy=sum(c[1] for t in cuff for c in t)/(3*len(cuff))
piv,pts,_=w['sword']
b=open(d+'/blade_fist.glb','rb').read()
jl=struct.unpack_from('<I',b,12)[0]; j=json.loads(b[20:20+jl]); off=20+jl+8
node=[n for n in j['nodes'] if n.get('name')=='sword'][0]
p=j['meshes'][node['mesh']]['primitives'][0]
a=j['accessors'][p['attributes']['POSITION']]; v=j['bufferViews'][a['bufferView']]
o=off+v.get('byteOffset',0)+a.get('byteOffset',0)
buf=bytearray(b); moved=0
for i,(x,y,z) in enumerate(pts):
    P=(x+piv[0],y+piv[1],z+piv[2])
    if P[2]>=mouth: continue
    # Erst bei gleichem z zur Achse hin; liegt die Achse dort (an der Muendung) noch nicht in der Manschette,
    # wird der Punkt zusaetzlich in Schritten von 5 mm nach hinten (in die Manschette hinein) gesetzt.
    done=P if inside(P,cuff) else None
    for back in range(0,12 if done is None else 0):
        zz=P[2]-0.005*back
        if not inside((cx,cy,zz),cuff): continue
        lo,hi=0.0,1.0
        for _ in range(14):
            m=(lo+hi)/2
            if inside((P[0]+(cx-P[0])*m,P[1]+(cy-P[1])*m,zz),cuff): hi=m
            else: lo=m
        done=(P[0]+(cx-P[0])*hi,P[1]+(cy-P[1])*hi,zz); break
    assert done is not None,(i,P)
    Q=done
    # Abstand zur Achse: Beim Hochwinkeln der Faust (BladeThrust.Tilted) dreht sich der Ansatz um die Muendung; damit er
    # dabei nicht durch die Manschette bricht, rueckt jeder Punkt hinter der Muendung um den Rand K naeher an die Achse.
    Q=(cx+(Q[0]-cx)*K,cy+(Q[1]-cy)*K,Q[2])
    struct.pack_into('<3f',buf,o+12*i,Q[0]-piv[0],Q[1]-piv[1],Q[2]-piv[2]); moved+=1
open(d+'/blade_fist.glb','wb').write(bytes(buf))
print('verschoben:',moved,'Muendung z',round(mouth,4))
