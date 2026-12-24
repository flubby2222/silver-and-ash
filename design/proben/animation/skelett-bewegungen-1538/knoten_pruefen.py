"""Passen die Haltungen auf das Modell mit 27 Knoten (#1537)? Die Netze je Knoten mit den Matrizen der Probe bewegen.

  git show origin/feat/skelett-knoten-1537:assets/models/crossbow_skeleton_rest.glb > <neu.glb>
  python knoten_pruefen.py <repo> <neu.glb>            Netzvergleich, Schurz, Lappen, Schulterstueck
  python knoten_pruefen.py <repo> <neu.glb> --pivot    dazu die Messung mit den Rumpf-Drehpunkten von #1537
"""
import json, os, struct, sys, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig, bewegung, messung
NEU_PIVOT = '--pivot' in sys.argv

def lade(pfad):
    d = open(pfad, 'rb').read(); jl = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20+jl]); puf = d[28+jl:]
    def zug(i):
        a = j['accessors'][i]; bv = j['bufferViews'][a['bufferView']]
        start = bv.get('byteOffset',0)+a.get('byteOffset',0); n = {'SCALAR':1,'VEC2':2,'VEC3':3}[a['type']]
        typ = {5126:np.float32,5123:np.uint16,5125:np.uint32,5121:np.uint8}[a['componentType']]
        br = bv.get('byteStride', n*np.dtype(typ).itemsize)
        return np.array([np.frombuffer(puf, typ, n, start+k*br) for k in range(a['count'])])
    eltern = {c: p for p, k in enumerate(j['nodes']) for c in k.get('children', [])}
    out = {}
    for i, k in enumerate(j['nodes']):
        assert not ({'rotation','scale','matrix'} & set(k)), k['name']
        t = np.zeros(3); q = i
        while q is not None:
            t += j['nodes'][q].get('translation',[0,0,0]); q = eltern.get(q)
        if 'mesh' in k:
            es, ts, n0 = [], [], 0
            for p in j['meshes'][k['mesh']]['primitives']:
                e = zug(p['attributes']['POSITION']).astype(float)+t; es.append(e)
                ts.append(zug(p['indices']).astype(int).reshape(-1,3)+n0); n0 += len(e)
            out[k['name']] = (np.vstack(es), np.vstack(ts))
    return out

if NEU_PIVOT:
    rig.P_BECKEN = np.array([0,0.955,0.0]); rig.P_BRUST = np.array([0,0.985,-0.030])
    rig.P_KOPF = np.array([0,1.7022,0.0477]); rig.P_KIEFER = np.array([0,1.7169,0.0708])
g = rig.Gerippe(sys.argv[1])
neu = lade(sys.argv[2])
matrix_von = lambda n: {'hals':'brust','sehne_r':'armbrust','sehne_l':'armbrust','bolzenspitze':'bolzen'}.get(n, n)

# Gleiche Teile? Groesster Abstand jeder neuen Ecke zur naechsten Ecke desselben Knochens im alten Netz.
if not NEU_PIVOT:
    for n,(e,t) in neu.items():
        alt = messung.punkte_von(g, matrix_von(n)) if matrix_von(n) in messung.STARR else None
        if n.startswith('sehne'): alt = g.teile['sehne'][0]      # die Sehnenmitte zaehlt mit
        if alt is None: continue
        ab = np.sqrt(((e[:,None,:]-alt[None])**2).sum(2)).min(1)
        if ab.max() > 0.004: print(f'  Netz {n}: {int((ab>0.004).sum())} von {len(e)} Ecken weichen ab, hoechstens {ab.max()*1000:.0f} mm')

def proben(n):
    e,t = neu[n]; d = e[t]
    return np.unique(np.round(np.vstack([d.reshape(-1,3), d.mean(1), (d+np.roll(d,1,axis=1)).reshape(-1,3)/2]),4),axis=0)
PAARE = [('schurz','oberschenkel_l'),('schurz','oberschenkel_r'),('lappen_l','oberschenkel_l'),('lappen_r','oberschenkel_r'),
         ('oberarm_r','schulterstueck'),('unterarm_r','schulterstueck')]
P = {a: proben(a) for a,_ in PAARE}
T = {b: neu[b][0][neu[b][1]] for _,b in PAARE}
def tiefe(M, a, b):
    p = messung.tragen(M[rig.NR[a]], P[a]); tri = messung.tragen(M[rig.NR[b]], T[b].reshape(-1,3)).reshape(-1,3,3)
    lo,hi = tri.reshape(-1,3).min(0), tri.reshape(-1,3).max(0)
    p = p[((p>lo)&(p<hi)).all(1)]
    if not len(p): return 0.0
    p = p[messung.innen(p, tri)]
    return messung.abstand(p, tri).max()*1000 if len(p) else 0.0
M0,_ = g.stelle(rig.ruhe_haltung(), {s:(rig.KNOECHEL[s],0.0,0.0) for s in 'lr'})
print('Ruhe:', ' '.join(f'{a}>{b} {tiefe(M0,a,b):.0f}' for a,b in PAARE))
if not NEU_PIVOT:
    schlimm = {pa:(0.0,'',0) for pa in PAARE}
    for name, sz in bewegung.SZENEN.items():
        s = sz(g)
        for t in range(0, len(s.ticks), 3):
            M = s.ticks[t][0]
            for a,b in PAARE:
                d = tiefe(M,a,b)
                if d > schlimm[(a,b)][0]: schlimm[(a,b)] = (d,name,t)
    for (a,b),(d,n,t) in schlimm.items(): print(f'  {a} in {b}: hoechstens {d:.0f} mm ({n} T{t})')
else:
    k = messung.Koerper(g)
    for name, sz in bewegung.SZENEN.items():
        s = sz(g); werte,summe = messung.messe(g,k,s, jeder=4); messung.zeile(name, werte, summe, s.marken)
