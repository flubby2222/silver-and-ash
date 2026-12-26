"""Lichte Hoehe unter Decken-Bausteinen: tiefster Punkt je Abstand zur Achse durch den Ursprung (etwa der Saeule).

Aufruf: python tools/models/lichte_hoehe.py <Hoehe des Ursprungs in m> <modell.glb> [weitere ...]
Beispiel (Gorms Keule reicht bis 4,97 m, Issue #1585): python tools/models/lichte_hoehe.py 4.25 .../gewoelbe_16_8.glb
"""
import json
import math
import struct
import sys


def tris(f):
    b=open(f,'rb').read();n=struct.unpack('<I',b[12:16])[0];j=json.loads(b[20:20+n]);o=20+n+8
    a,v=j['accessors'],j['bufferViews'];out=[]
    for m in j['meshes']:
        for p in m['primitives']:
            q=a[p['attributes']['POSITION']];s=o+v[q['bufferView']].get('byteOffset',0)+q.get('byteOffset',0)
            P=[struct.unpack_from('<3f',b,s+12*i) for i in range(q['count'])]
            q=a[p['indices']];s=o+v[q['bufferView']].get('byteOffset',0)+q.get('byteOffset',0);c={5123:('H',2),5125:('I',4)}[q['componentType']]
            I=[struct.unpack_from('<'+c[0],b,s+c[1]*i)[0] for i in range(q['count'])]
            out+=[(P[I[i]],P[I[i+1]],P[I[i+2]]) for i in range(0,len(I),3)]
    return out
hoehe, tief = float(sys.argv[1]), {}
for datei in sys.argv[2:]:
    for t in tris(datei):
        for i in range(13):
            for k in range(13 - i):
                u, w = i / 12, k / 12
                p = [t[0][c] * (1 - u - w) + t[1][c] * u + t[2][c] * w for c in range(3)]
                d = round(math.hypot(p[0], p[2]) * 4) / 4
                tief[d] = min(tief.get(d, 1e9), p[1] + hoehe)
for d in sorted(tief):
    print("%5.2f m neben der Achse: %.2f m" % (d, tief[d]))
