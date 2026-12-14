"""Proxy: Basis (L) + trockener Shaker nach Muster, Pegel angeglichen an den Stem von c (HP-4k-RMS). Misst Knistern je s (L)."""
import sys, math, pickle, random, array
from concurrent.futures import ProcessPoolExecutor
RO='D:/Game/.claude/worktrees/agent-a8b98e880070f2bd6/design/proben/audio/soundtrack-beat-907/'
for q in ('runde49','runde47','runde46','runde45','runde44'): sys.path.insert(0,RO+q)
sys.path.insert(0,'D:/Game/.claude/worktrees/agent-a8b98e880070f2bd6/tools/audio')
import klick_r47 as KL, klang_r49 as K
from synth import SR, n_of, svf, white
TMP='C:/Users/flubb/AppData/Local/Temp/claude/8a186033b8f54103/e74fc0eb-927f-4bb0-a86e-2f0ca92aa8fb/scratchpad/r50-x/t49/'

def shaker(fc,q,att_ms,tau_ms,len_ms,seed=4961):
    n=n_of(len_ms/1000); rng=random.Random(seed)
    r=svf(white(n,rng),fc,q,'bp'); a=max(1,int(att_ms/1000*SR)); out=[]
    for i in range(n):
        e=(0.5-0.5*math.cos(math.pi*i/a)) if i<a else 1.0
        out.append(r[i]*e*math.exp(-max(0,i-a)/(tau_ms/1000*SR)))
    k=int(0.008*SR)
    for i in range(min(k,n)): out[n-1-i]*=i/k
    p=max(abs(v) for v in out); return [v*0.9/p for v in out]

def pattern():
    ev=[]
    for k in range(32):
        for s in range(16):
            if s==14 and k%4==3: continue
            ev.append((k*2.0+s*0.125, 1.0 if s%4==2 else (0.55 if s%2==0 else 0.35)))
    return ev

def hp_rms(x):
    h=KL.hochpass(x,kreis=False); return math.sqrt(sum(v*v for v in h)/len(h))

def job(arg):
    name,params,gain,basisL=arg
    n=len(basisL)
    if params is None:
        x=list(basisL)
    else:
        snd=shaker(*params); x=list(basisL)
        for t,g in pattern():
            i0=int(round(t*SR))
            for i,a in enumerate(snd):
                if i0+i<n: x[i0+i]+=a*g*gain
                else: x[(i0+i)%n]+=a*g*gain
    r=KL.messen([x])[0]
    kn=[s for s in r['knisterstellen'] if s[2]>=-75]
    return name,len(kn)/64.0,r['max_zahl'],gain

if __name__=='__main__':
    sd=pickle.loads(open(TMP+'stems49-c.pkl','rb').read())
    basis=[list(c) for c in sd['basis']]
    stem=list(sd['stem'][0])
    # Ziel: HP-RMS des Shaker-Anteils im echten Stem ~ (alles >4k ist fast nur Shaker/open) 
    target=hp_rms(stem)
    print('Ziel HP-RMS Stem',target,flush=True)
    base=(None,)
    old=(7500,0.9,3,20,120)
    # Gain fuer old
    sn=shaker(*old); x=[0.0]*n_of(64.0)
    for t,g in pattern():
        i0=int(round(t*SR))
        for i,a in enumerate(sn):
            if i0+i<len(x): x[i0+i]+=a*g
    g_old=target/hp_rms(x)
    print('gain old',g_old,flush=True)
    cands={'old':old}
    for s in sys.argv[1:]:
        cands[s]=tuple(float(v) for v in s.split(','))
    jobs=[]
    for nm,pr in cands.items():
        snd=shaker(*pr); y=[0.0]*n_of(64.0)
        for t,g in pattern():
            i0=int(round(t*SR))
            for i,a in enumerate(snd):
                if i0+i<len(y): y[i0+i]+=a*g
        jobs.append((nm,pr,target/hp_rms(y),basis[0]))
    jobs.append(('nur-basis',None,0,basis[0]))
    with ProcessPoolExecutor(max_workers=8) as ex:
        for r in ex.map(job,jobs): print(r,flush=True)
