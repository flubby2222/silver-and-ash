"""Krypta, 120 BPM. Python 3.12, ffmpeg."""
import sys, subprocess
from array import array
from pathlib import Path
from math import sin, cos, exp, tau, log10
sys.dont_write_bytecode=True
D=Path(__file__).resolve().parent
ROOT=D.parents[4]
TMP=ROOT/'tmp'/'astra-gruft'
TMP.mkdir(parents=True,exist_ok=True)
sys.path[:0]=[str(ROOT/'tools/audio'),str(D.parent)]
import musik_erzeugen as M
import musik_klang as K
import ambiente_hp3 as A
import klangfarbe as test
from synth import SR, n_of, zeros, reverb, hp1, normalize, lin, add_wrapped, write_wav

def cache(name,fn):
    path=TMP/(name+'.pcm')
    if not path.exists():
        print('Synthese',name,flush=True)
        path.write_bytes(array('d',fn()).tobytes())
    return list(array('d',path.read_bytes()))

def voices(end):
    length=6 if end else 64
    def raw():
        buf=zeros(n_of(length))
        # Acht viertaktige Felder mit unterschiedlichen Akkordumkehrungen
        for b,c in enumerate([0] if end else [0,1,2,0,1,3,2,0]):
            for h,m in enumerate(M.KATA_CHORDS[c][2]):
                dur=4.35 if end else 7.7
                add_wrapped(buf,K.choir_raw(m,dur,.9,.16 if end else .52,1.32,1208+4*b+h),n_of(8*b),1)
        return buf
    key='ende' if end else 'bogen'
    def vowel():
        x=cache(key+'-roh',raw)
        s=M.PIECES['katakomben']
        return M.choir_post(x[-4*SR:]+x,s['formant'],s['low'],4)
    return cache(key+'-vokal',vowel)

from functools import lru_cache

def taper(x,d):
    for i in range(n_of(d)):
        x[-1-i]*=.5-.5*cos(tau*.5*i/n_of(d))
    return x

@lru_cache(None)
def hit(kind,key):
    if kind=='puls':
        return taper(K.drum(135 if key else 109,61.7 if key else 43,.39,seed=50+key),.09)
    if kind=='glocke':
        return taper(cache('bronze'+str(key),lambda:K.bell(key,7,seed=32)),1)
    out=[]
    for i in range(n_of(.135 if kind=='stein' else .225)):
        t=i/SR
        if kind=='stein':
            v=sum(g*sin(tau*f*t*(1+.013*key))*exp(-d*t) for f,g,d in
                  [(290,.38,47),(556,.58,50),(759,.49,62),(865,.41,65),(985,.34,65),(1120,.32,78),(1265,.29,84),(1432,.2,95),(1700,.12,117)])
            # Kleine, unregelmäßig verteilte Bruchflächen am selben Stein
            v+=.146*exp(-35*t)*sum(sin(tau*(890+31*h+9*sin(h*2.7+key))*t+h*h) for h in range(46))
            v*=min(1,t/.0025)**2
        else:
            p=tau*t*K.hz(key)
            v=(sin(p)+.52*sin(2*p)+.31*sin(4*p)+.14*sin(7*p)+.07*sin(10*p))*exp(-6*t)*min(1,t/.012)
        out.append(v)
    return normalize(taper(out,.035),1)

def stems(end):
    v=voices(end)
    choir=normalize(hp1(v[-SR:]+v,20)[SR:],1)
    n=len(choir)
    stone,heart,bass,bell=[zeros(n) for _ in range(4)]
    def put(buf,j,kind,key,g):
        add_wrapped(buf,hit(kind,key),n_of(2*b+j/8),g)
    patterns=((0,3,6,10,12,15),(0,2,5,8,11,14),(0,3,6,9,12,14),(0,2,4,7,10,13,15),
              (0,3,5,8,10,14),(0,2,6,8,11,13,15),(0,3,6,8,10,12,15),(0,2,5,7,9,12,14))
    for b in range(3 if end else 32):
        block=b//4
        accents=patterns[(block+(0,1,0,3)[b%4])%8]
        root=[40,40,45,40,36,35,45,40][block]
        if not end:
            if b in [0,12,24]: put(bell,0,'glocke',45 if b==24 else 40,1)
            for j in (0,4,8,12):
                put(heart,j,'puls',0,1 if j%8==0 else .76)
            for j in ((3,11) if block in (0,1,6) else (2,7,10,15) if block in (2,3,7) else (6,14)):
                put(heart,j,'puls',1,.66 if j in accents else .47)
            for j in range(16):
                strength=1 if j in (4,12) else .74 if j in accents else .19 if j%2 else .38
                if block in (2,3):
                    strength=.96 if j in accents else .36 if j%2 else .21
                elif block in (4,5):
                    strength=1 if j in (0,6,12) else .65 if j in accents else .08
                elif block==7 and b%2:
                    strength=.93 if j in accents else .5
                put(stone,j,'stein',(b+j)%3,strength)
        if b==0 or not end:
            for j in accents:
                if j<15 and (block not in (4,5) or j%2==0): put(bass,j,'bass',root if j<10 or b%2==0 else [47,48,40,47,40,42,40,47][block],.96 if j%4 else .73)
        # Rhythmische Vokaloeffnung, im dritten Auslauftakt nur der lange Vokal
        marks={n_of(j/8) for j in accents}
        last=0
        for i in range(2*SR):
            if i in marks: last=i
            t=(i-last)/SR
            pulse=(1-exp(-t*95))*exp(-13*t)
            ix=b*2*SR+i
            choir[ix]*=(.63 if end and b==2 else .44+1.35*pulse if block in (2,3) or end else .74+.30*pulse if block in (4,5) else .59+.64*pulse)
    return [(choir,1.38 if end else 2.03,1,0),(normalize(bell,1),.29,1,-.25),(heart,.68,.28,0),
            (bass,.31,.49,0),(stone,.264,.7,.11)]



def mix(end):
    tracks=stems(end)
    n=len(tracks[0][0])
    full=[]
    for ch in range(2):
        dry,send=zeros(n),zeros(n)
        for k,(x,g,s,p) in enumerate(tracks):
            delay=n_of(.013) if ch and k==0 else 0
            src=x[-delay:]+x[:-delay] if delay else x
            level=g*M.pan([1],p)[ch][0]
            for i,v in enumerate(src):
                dry[i]+=v*level
                send[i]+=v*level*s*K.SEND
        print('Hall',end,ch)
        wet=reverb(send,tail=M.TAIL,**dict(K.REVERB,seed=K.REVERB['seed']+ch))
        wet=wet[:n] if end else M.fold(wet,n)
        y=[u+K.WET*v for u,v in zip(dry,wet)]
        pad=min(8*SR,n)
        y=hp1(y[-pad:]+y,20)[pad:]
        if end: taper(y,.94)
        # Kurze weiche Nulldurchgänge für den direkten Wechsel ohne Crossfade
        for j in range(0,n,2*SR):
            for i in range(-390,200):
                y[j+i]*=.5-.5*cos(tau*.5*max(0,abs(i)-80)/(310 if i<0 else 120))
        full.append(y)
    return full

def ff(*args):
    return subprocess.check_output(['ffmpeg','-v','error','-y',*args])

def encode(name,channels,g=1):
    path=D/(name+'.ogg')
    wav=TMP/(D.name+name+'.wav')
    write_wav(wav,channels)
    def export():
        ff('-i',wav,'-af',f'volume={g}','-c:a','libvorbis','-q:a','10',path)
    export()
    if name=='kampf':
        g*=lin(-23.15-test.messen(path)[2])
        export()
    data=array('f',ff('-i',path,'-f','f32le','-'))
    assert len(data)==2*len(channels[0])
    print(name,len(data)//2,len(data)/(2*SR),test.messen(path))
    return g,data

def build():
    loop=mix(False)
    ref=lin(K.PEAK_DB)/max(max(map(abs,c)) for c in loop)
    def console(x):
        print('PS1')
        return A.ps1_loop([[v*ref for v in c] for c in x])
    g,x=encode('kampf',console(loop))
    _,y=encode('kampf-auslaufen',console(mix(True)),g)
    def diff(j,z):
        return 20*log10(max(1e-10,*(abs(x[j-2+i]-z[i]) for i in (0,1))))
    print('Naht',diff(len(x),x),'Ausstiege',[round(diff(j,y),1) for j in range(4*SR,len(x)+1,4*SR)])
    idle=ROOT/'assets/audio/musik-katakomben.ogg'
    fx=('[0]asplit=2[a][b];[a]atrim=end=9.23,afade=t=out:st=8.23:d=1[i];'
        '[1]atrim=end=30,afade=t=in:d=1,adelay=8230:all=1[k];'
        '[2]adelay=38230:all=1[t];[b]atrim=end=14,afade=t=in:d=4,adelay=40230:all=1[r];'
        '[i][k][t][r]amix=inputs=4:normalize=0,volume=-7.1dB')
    ff('-i',idle,'-i',D/'kampf.ogg','-i',D/'kampf-auslaufen.ogg','-filter_complex',fx,
       '-c:a','libvorbis','-q:a','7',D/'hoerprobe.ogg')
    subprocess.run([sys.executable,'-B','-X','utf8',test.__file__,D/'kampf.ogg'],check=True)

if __name__=='__main__': build()

