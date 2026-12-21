import sys,os,numpy as np
sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),"vorlage"))
import glb
R=os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)),"..","..","..",".."))
for f in ("blade","blade_hand"):
    g,b=glb.lade(R+"/assets/models/%s.glb"%f); e=glb.knoten_ecken(g,b)
    for n,v in e.items():
        v=np.array(v)/1.8
        print("P",f,n,len(v),v.min(0).round(3),v.max(0).round(3))
        if n in("sword","arm_cuff"):
            for z in np.arange(np.floor(v[:,2].min()*50)/50,v[:,2].max(),0.02):
                s=v[(v[:,2]>=z)&(v[:,2]<z+0.02)]
                if len(s): print("  z %.3f x[%.3f,%.3f] y[%.3f,%.3f]"%(z,s[:,0].min(),s[:,0].max(),s[:,1].min(),s[:,1].max()))
    print("nodes",[(n.get("name"),n.get("translation"),n.get("matrix")) for n in g["nodes"]])
