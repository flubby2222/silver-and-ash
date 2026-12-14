import sys, collections
sys.path[:0]=['D:/Game/.claude/worktrees/agent-a8b98e880070f2bd6/design/proben/audio/soundtrack-beat-907/runde49','D:/Game/.claude/worktrees/agent-a8b98e880070f2bd6/design/proben/audio/soundtrack-beat-907/runde47']
import klick_r47 as KL, klang_r49 as K
f=sys.argv[1]; v=sys.argv[2]
ev=K.ereignisse(v)
st=KL.lade(f)
cnt=collections.Counter(); dt=[]
for c in st:
    hp=KL.hochpass(c); kn=KL.stellen(hp,7.0)
    for t,z,p in kn:
        if p<-75: continue
        best=min(ev,key=lambda e:abs(t-e[0]-0.0)) if False else None
        prev=[e for e in ev if e[0]<=t+0.002]
        e=prev[-1] if prev else ev[-1]
        # all events within -2..+40ms
        near=[x for x in ev if -0.002<=t-x[0]<=0.040]
        cnt[tuple(sorted(set(x[1] for x in near)))]+=1
        dt.append(round((t-near[-1][0])*1000,1) if near else None)
    print('kanal',len(kn),'hoerbar',sum(1 for s in kn if s[2]>=-75))
print(cnt); print(sorted(x for x in dt if x is not None)[:60])
