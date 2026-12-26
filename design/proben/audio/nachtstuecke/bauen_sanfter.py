"""Drei Nachtstücke. python -B bauen.py [1|2|3]"""
from pathlib import Path
import sys, subprocess, re, math, random
from math import sin,pi,exp,tanh,log10
from functools import lru_cache
from array import array
sys.dont_write_bytecode=True
out=Path(__file__).resolve().parent
outdir=out/'sanfter'
outdir.mkdir(exist_ok=True)
for i in [31,38]:sys.path.insert(0,str(out.parent/f'runde{i}'))
import klang_r31 as drums
import klang_r38 as pluck
import musik_klang as K
from synth import svf
S=22050
T=2*pi
names=['01-die-versunkene-kapelle','02-sieben-schluessel','03-jagd-im-ascheregen']
@lru_cache(None)
def voice(kind,n,length):
    f=440*2**((n-69)/12)
    if kind=='kick':x=drums.kick()[::2]
    elif kind=='hat':x=svf(drums.hihat(),6800,.7,'lp')[::2]
    elif kind=='pluck':x=pluck.arp38(n,.49,1680)[::2]
    elif kind=='bell':x=K.bell(n,4,seed=12)[::2]
    elif kind=='tom':x=K.drum(f*1.72,f,.39,seed=n)[::2]
    elif kind in ('pad','sing'):
        a=.76 if kind=='pad' else .105
        y=K.choir_raw(n,length,attack=a,release=a+.36,seed=72)
        y=svf(y,76,.7,'hp')
        x=svf(y,540 if kind=='pad' else 860,1.08,'lp')[::2]
    else:
        x=[]
        for i in range(round(S*length)):
            t=i/S
            p=T*t*f
            if kind=='ash':
                g=sin(pi*min(1,t/.022)/2)**2*min(1,(length-t)/.065)
                v=tanh(1.6*sin(p)+.7*sin(2*p)+.55*sin(3*p+2.6*exp(-6*t)*sin(p))) *g
            elif kind=='key':
                v=(sin(p+.85*exp(-18*t)*sin(2*p))+.19*sin(3*p))*exp(-9*t)
            else:
                v=(sin(p)+.33*sin(2*p)+.17*sin(3*p))*exp(-3*t)*min(1,t/.025)
            x.append(v)
    peak=max(map(abs,x))
    a=.002 if kind in ('kick','hat','tom') else .007
    z=.35 if kind=='bell' else min(.05,len(x)/S*.16)
    return array('f',(v/peak*min(1,i/(S*a),(len(x)-1-i)/(S*z)) for i,v in enumerate(x)))

def hit(t,k,g,n=40,p=0,l=.48):
    x=voice(k,n,l)
    if fn==chapel and k=='key':
        # Den Grundton erhalten, die helle Attacke zurücknehmen.
        g*=10**(-3.8/20)
        x=array('f',(v*sin(pi/2*min(1,i/(.034*S)))**2 for i,v in enumerate(svf(x,1120,.68,'lp'))))
    if fn==hunt and k=='ash':
        g*=10**(-2.8/20)
        x=array('f',(v*sin(pi/2*min(1,i/(.042*S)))**2 for i,v in enumerate(svf(x,450,.72,'lp'))))
    if fn==hunt and k=='bass':g*=10**(-1.6/20)
    j=round(t*beat*S)%N
    for ch,amp in zip(bus,(1-p,1+p)):
        scale=g*amp
        for i,v in enumerate(x,j):ch[i%N]+=v*scale

def cloud(t,chord,g,l):
    for i,n in enumerate(chord):
        hit(t+i*.105,'pad',g*(1 if i==0 else .73),n,[-.32,.46,-.08][i],l)

def chapel():
    # 6/4, two unequal answers to the bell
    chords=[(40,47,55),(36,43,52),(45,52,60),(38,45,54),
            (40,47,55),(43,50,59),(36,43,52),(35,42,51)]
    for b in range(16):
        t=b*6
        r,m,h=chords[b%8]
        cloud(t-.6,(r,m,h),.37,4.35)
        if b in (0,5,8,14):hit(t,'bell',.31,r+12,-.33)
        for u,w in [(0,.69),(2.5,.32),(3,.49),(5,.21)]:
            if b in (6,7,15) and u>0:continue
            hit(t+u,'bass',w,r-12 if r>=40 else r,0,.81)
        if b>=4 and b not in (7,14,15):
            for u in (0,3,4.5):hit(t+u,'tom',.4 if not u else .24,35 if not u else 42,.08)
        if b%4 in (1,2) or b>=11:
            line=[(0,m+12,1.2),(2,h,.63),(3.5,m+12,1.42)] if b%2 else [(0,h,1.82),(3,m,.92),(4.5,r+12,.68)]
            for u,n,l in line:hit(t+u,'sing',.27,n,.19,l)
        if b in (3,7,11,15):
            for i,n in enumerate((r+12,m+12,h+12,m+12)):
                hit(t+3+i*.67,'key',.27,n,.46-i*.28)
def locks():
    chords=[(36,43,51),(36,43,51),(32,39,48),(34,41,50),(36,43,51),(39,46,55),(37,44,53),(31,38,47)]
    for b in range(40):
        t=b*3.5
        r,m,h=chords[b%8]
        if b%8!=1:cloud(t-.46,(r+12,m+12,h),.19,3.83 if b%8==0 else 1.77)
        for i,u in enumerate((0,1.5,2.5)):
            hit(t+u,'bass',[.57,.37,.45][i],r if i!=1 else m,0,.49)
            if b not in range(24,28) and (i!=1 or b>=8):hit(t+u,'kick',[.87,.52,.62][i])
            if i:hit(t+u,'tom',.28,48 if i==1 else 43,.26 if i==1 else -.26)
        for i,n in enumerate([r+24,m+12,h+12,m+12,h,r+24,m+12]):
            if i in (0,3,5) and b<32:continue
            if b in range(16,24) and i in (1,4):continue
            hit(t+i*.5,'key',.38 if i in (2,6) else .23,n,(-1)**i*.51)
        if 8<=b<24 or b>=30:
            for i in (1,3,4,6):hit(t+i*.5-.018,'hat',.105,40,.18)
        if 16<=b<32 and b%2==0:
            for u,n in [(0,h),(.75,m+12),(2,r+24)]:hit(t+u,'sing',.24,n,-.23,.48)
        if b%8==7:
            for i in range(3):hit(t+2.75+i*.25,'tom',.26+i*.07,47-i*3,.3-i*.3)
def hunt():
    chords=[(40,47,55),(40,47,55),(36,43,52),(38,45,54),(40,47,55),(45,52,60),(36,43,52),(35,42,51)]
    for b in range(40):
        r,m,h=chords[b%8]
        t=b*4
        cloud(t-.38,(r,m,h),.19,1.85)
        breakbeat=20<=b<24
        pattern=[0,3,6,10,13] if b%2==0 else [0,6,8,11,14]
        if breakbeat:pattern=[0,10] if b<23 else []
        for j in pattern:hit(t+j/4,'kick',1 if not j else .78)
        for i in range(16):
            if breakbeat and (i%4 or b==23):continue
            hit(t+i/4,'hat',[.145,.058,.095,.07][i%4],40,.22)
        low=r-12 if r>=40 else r
        if not breakbeat:
            for i in [0,6,10]:
                hit(t+i/4+.06,'bass',.47,low,0,.42)
        notes=[r+24,m+12,h+12,m+12,r+24,h,m+12,h+12]
        if b%2:notes=notes[4:]+notes[:4]
        for j,n in enumerate(notes):
            if breakbeat and j not in (1,5):continue
            if 8<=b<16 and j%2==0:continue
            hit(t+j*.5,'pluck',.24 if j%2 else .18,n,.38*(-1)**j)
        if 8<=b<20 or 24<=b<38:
            for j,l in [(0,.58),(6,.38),(10,.56)]:
                hit(t+j/4+.14,'ash',.32 if b>=24 else .22,r,0,l)
        if 20<=b<24:
            hit(t,'sing',.19+.085*(b-20),h,.1,1.85)
            hit(t+.05,'sing',.13+.055*(b-20),m,-.32,1.86)
        if b%8==7 and not breakbeat:
            for i in range(3):hit(t+3+i*.25,'tom',.33,46-i*4,.34-i*.31)

def ff(args,x=None):
    return subprocess.run(['ffmpeg','-hide_banner','-nostats','-y',*map(str,args)],input=x,capture_output=True,check=True)
raw=['-f','f32le','-ar',48000,'-ac',2,'-i','-']
def loud(x):
    return float(re.findall(r'I:\s+(-?[\d.]+) LUFS',ff(raw+['-af','ebur128','-f','null','-'],x).stderr.decode(errors='replace'))[-1])
for idx,(bpm,beats,fn) in enumerate([(80,96,chapel),(105,140,locks),(120,160,hunt)],1):
    if idx==2:continue
    if len(sys.argv)>1 and str(idx) not in sys.argv[1:]:continue
    print(fn.__name__,flush=True)
    beat=60/bpm
    N=round(S*beats*beat)
    bus=[array('f',[0])*N for _ in range(2)]
    fn()
    # Pre-roll gives the room and filters the same history on both sides.
    x=array('f')
    for i in range(-4*S,N+S):
        x.append(bus[0][i%N]);x.append(bus[1][i%N])
    flt='volume=0.16,highpass=f=31,aecho=1:0.91:43|79|127|211|337|521|819:0.16|0.13|0.11|0.09|0.07|0.045|0.025,lowpass=f=8300,aresample=48000,atrim=start_sample=192000:end_sample='+str(192000+round(48000*beats*beat))
    y=ff(['-f','f32le','-ar',S,'-ac',2,'-i','-','-af',flt,'-f','f32le','-'],x.tobytes()).stdout
    dest=outdir/(names[idx-1]+'.ogg')
    ff(raw+['-af',f'volume={-23-loud(y)}dB','-c:a','libvorbis','-q:a',8,dest],y)
    pcm=ff(['-i',dest,'-f','f32le','-']).stdout
    v=array('f',pcm)
    assert len(pcm)==len(y) and max(map(abs,v))<.94
    print(dest.name,len(v)/96000,loud(pcm),20*log10(max(map(abs,v))),max(abs(v[c]-v[c-2]) for c in (0,1)),flush=True)
