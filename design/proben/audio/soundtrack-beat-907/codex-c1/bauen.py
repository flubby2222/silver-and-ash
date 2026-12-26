"""Nachtwache. Aufruf im Repository mit python -B."""
import sys, subprocess, re
from pathlib import Path
from array import array
from math import sin, pi, log10
from functools import lru_cache
sys.dont_write_bytecode=True
out=Path(__file__).resolve().parent
for r in (31,38):
    sys.path.insert(0,str(out.parent/f'runde{r}'))
import klang_r31 as kit
import klang_r38 as strings
from musik_klang import choir_raw
from synth import svf, SR as sr
base=Path('assets/audio/musik-katakomben.ogg')
N=64*sr
bar=2*sr
stereo=array('f',[0])*(2*N)

@lru_cache(None)
def sound(kind,n):
    if kind=='kick':
        x=kit.kick()
    elif kind=='hat':
        # Weicher Luftstoß ohne die metallischen Rechteckschwingungen
        import random
        rng=random.Random(1201+n)
        noise=[rng.uniform(-1,1) for _ in range(round(.116*sr))]
        air=svf(svf(noise,3200,.65,'hp'),5600,.65,'lp')
        x=[v*sin(pi/2*min(1,i/(.009*sr)))*(1-i/len(air))**3 for i,v in enumerate(air)]
    elif kind=='chor':
        x=choir_raw(n,1.04,attack=.73,release=.66,seed=907)
        x=svf(svf(x,95,.707,'hp'),580,.72,'lp')
    else:
        x=strings.arp38(n,.48,1080)
        x=[v*(min(1,i/(.014*sr))*(1-.35*min(1,i/(.14*sr)))) for i,v in enumerate(x)]
    peak=max(map(abs,x))
    return array('f',(v/peak*min(1,i/100,(len(x)-1-i)/360) for i,v in enumerate(x)))

def put(k,kind,vol,pan=0,n=52):
    w=sound(kind,n)
    taps=[(0,1,pan)]
    if kind in ('chor','zupf'):
        taps += [(.029,.31,-.9),(.048,.29,.9),(.096,.19,.63),(.153,.15,-.72),(.237,.09,.38)]
    for lag,g,p in taps:
        pos=round((k/8+lag)*sr)
        for c,h in enumerate((1-p,1+p)):
            j=(b*bar+pos)*2+c
            scale=g*h*vol
            for i in range(min(len(w),bar-pos)):
                stereo[j+i*2]+=w[i]*scale

for b in range(32):
    section,t=divmod(b,8)
    root,third,fifth=[(52,55,59),(48,52,55),(45,48,52),(50,54,57)][section]
    # Sechzehntel ab 0, Position und Anschlagstaerke
    kicks = (
        [(0,1.25),(6,1.14),(10,1.02),(13,.84)],
        [(0,1.25),(6,1.14),(8,.90),(11,1.04)],
    )
    for k,g in kicks[b%2]:
        put(k,'kick',g)
    for k in range(1,16):
        if k%2==0 or (t in (2,3,6,7) and k in (5,7,13)):
            put(k,'hat',[.08,.085,.20,.12][k%4],.36 if k%4==2 else -.35,52+k%4)
    motif=[(2,root),(5,root),(6,fifth),(10,third),(13,root)]
    if t%2:
        motif=[(2,root),(5,third),(9,fifth),(10,third),(14,root)]
    if t in (3,7):
        motif=[(2,root),(3,root),(6,third),(9,fifth),(11,third),(12,root)]
    if section==2 and t<4:
        motif=[(6,fifth),(10,third)]
    if section==3 and t%2==0:
        motif=[(3,root),(6,root),(7,third),(10,fifth),(11,third),(14,root)]
    for k,n in motif:
        put(k,'zupf',.19 if k%2==0 else .127, .68 if k<8 else -.68,n)
    for k in ([3,6,7,11,14] if t%2==0 else [3,6,10,11,14]):
        put(k,'zupf',.25, .16 if k<8 else -.16,root-12)
    if t in (3,7):
        put(.25,'chor',.145,-.63,fifth)
        put(.25,'chor',.12,.63,root)
    # Eine weiche Landung vor jedem möglichen Ausschaltpunkt
    for i in range(round(.09*sr)):
        for c in (0,1):
            stereo[2*((b+1)*bar-1-i)+c]*=sin(pi/2*i/(.09*sr))**2

def ff(args, data=None):
    return subprocess.run(['ffmpeg','-hide_banner','-nostats','-y',*map(str,args)],
        input=data,capture_output=True,check=True,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))

def read(path):
    return array('f',ff(['-i',path,'-ar',sr,'-ac',2,'-f','f32le','-']).stdout)

raw = ['-f','f32le','-ar',sr,'-ac',2,'-i','-']
def loud(x):
    log = ff(raw+['-af','ebur128','-f','null','-'],x.tobytes()).stderr.decode(errors='replace')
    return float(re.findall(r'I:\s+(-?[\d.]+) LUFS',log)[-1])

def save(name,x,gain):
    path = out/(name+'.ogg')
    ff(raw+['-af',f'volume={gain}dB','-c:a','libvorbis','-q:a',8,path],x.tobytes())
    return read(path)

def check(label,x):
    peak = max(map(abs,x))
    seam = max(abs(x[c]-x[c-2]) for c in range(2))
    print(label,len(x)/(2*sr),'s',loud(x),'LUFS',round(20*log10(peak),3),'dBFS', 'Naht',round(seam,6))
    if label!='Basis':
        assert seam < .005
        # Isolierte Ausreißer auf beiden Kanälen, auch über die Naht.
        for c in range(2):
            y = x[c::2]
            y.extend(y[:2])
            print('Impulsspitzen',sum(abs(a-2*b+d)>.09 for a,b,d in zip(y,y[1:],y[2:])))
    assert len(x)==2*N and peak<.89

bed = read(base)
check('Basis',bed)
solo = save('kampf-codex',stereo,loud(bed)-5-loud(stereo))
check('Solo',solo)
mix = array('f',(a+b for a,b in zip(bed,solo)))
gain = -23-loud(mix)
print('Mixgain',gain,'dB')
check('Mix',save('kampf-codex-mit-basis',mix,gain))

times=[max(range(j,j+sr//10),key=lambda i:abs(solo[2*i])) for j in range(0,N,bar)]
print('Takt',bar/sr,'BPM',240*sr*31/(times[-1]-times[0]))
print('Viertel-Kicks',sum(k%4==0 for pat in kicks for k,g in pat)*16)
print('Schnitt',max(abs(solo[j+i]) for j in range(0,2*N,2*bar) for i in range(-2,2)))
a,b=solo[::16],solo[1::16]
print('Seite',10*log10(sum((m-n)**2 for m,n in zip(a,b))/sum((m+n)**2 for m,n in zip(a,b))))
for kind in ['kick','hat','zupf','chor']:
    save('klang-'+kind,array('f',(v for v in sound(kind,52) for _ in range(2)))+array('f',[0])*sr,-6)
