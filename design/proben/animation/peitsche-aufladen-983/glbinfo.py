import json,struct,sys
def load(p):
    b=open(p,'rb').read()
    l=struct.unpack('<I',b[12:16])[0]
    j=json.loads(b[20:20+l])
    return j,b
for f in ['whip_rest','whip_strike']:
    j,b=load(f'assets/models/{f}.glb')
    print(f,len(j['nodes']),'nodes')
    for n in j['nodes'][:6]+j['nodes'][-2:]:
        print({k:v for k,v in n.items() if k!='extras'})
    print(j['scenes'])
import math
for f in ['whip_rest','whip_strike']:
    j,b=load(f'assets/models/{f}.glb')
    print(f)
    nodes=j['nodes']
    for i in [0,1,2,7,14]:
        m=j['meshes'][nodes[i]['mesh']]
        acc=j['accessors'][m['primitives'][0]['attributes']['POSITION']]
        print(nodes[i]['name'],'min',[round(x,3) for x in acc['min']],'max',[round(x,3) for x in acc['max']])
    ps=[n.get('translation',[0,0,0]) for n in nodes]
    print([round(math.dist(ps[i],ps[i+1]),3) for i in range(1,14)])
print('---angles')
j,b=load('assets/models/whip_rest.glb')
ps=[n.get('translation',[0,0,0]) for n in j['nodes']][1:]
d=[[ps[i+1][k]-ps[i][k] for k in range(3)] for i in range(13)]
def ang(a,b):
    la=math.sqrt(sum(x*x for x in a));lb=math.sqrt(sum(x*x for x in b))
    return math.degrees(math.acos(max(-1,min(1,sum(x*y for x,y in zip(a,b))/la/lb))))
print([round(ang([0,0,1],d[0]),1)]+[round(ang(d[i],d[i+1]),1) for i in range(12)])
for i,p in enumerate(ps): print(i+1,[round(x,3) for x in p])
