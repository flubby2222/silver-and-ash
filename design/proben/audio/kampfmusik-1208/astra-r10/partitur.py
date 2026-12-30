"""Zwei Partituren für Silver & Ash, 120 BPM. Aufruf über a/bauen.py oder b/bauen.py."""
from pathlib import Path
from array import array
from functools import cache
from math import sin,cos,tau,exp,tanh,log10
import subprocess as sp,sys
D=Path(__file__).resolve().parent
R=D.parents[4]
sys.path[:0]=[str(R/'tools/audio'),str(D.parent)]
import farben as F
import musik_klang as K
import ambiente_hp3 as PS
import messung as check
from synth import SR,svf,normalize,n_of,lin
tmp=R/'tmp/astra-zehn-neubau'
tmp.mkdir(exist_ok=True,parents=True)

@cache
def tone(k,n,d):
    f=K.hz(n)
    if k=='choir':
        file=tmp/f'{n}-{d}.raw'
        if not file.exists():
            file.write_bytes(array('f',F.stimme(n,d,1,n,'b')).tobytes())
        x=svf(svf(array('f',file.read_bytes()),150,.7,'hp'),1350,.75,'lp')
    elif k=='pad':
        file=tmp/f'pad-{n}-{d}.raw'
        if not file.exists():
            y=K.choir_raw(n,d,attack=.43,release=.72,seed=72)
            file.write_bytes(array('f',svf(svf(y,76,.7,'hp'),540,1.08,'lp')).tobytes())
        x=array('f',file.read_bytes())
    elif k=='kick': x=F.kick()
    elif k=='deep': x=F.kick3()
    elif k=='hat': x=svf(F.hihat(),6800,.7,'lp')
    elif k=='air': x=F.hat(.018,6000,9500,10,.1)
    elif k=='tom': x=F.tom3(n,24)
    elif k=='pluck': x=F.arp38(n,.49,1680)
    elif k=='sub': x=F.sub(n,.148,1.9,.37)
    elif k=='tick':
        x=[sin(tau*235*i/SR)*sin(tau*.5*i/n_of(d))**2 for i in range(n_of(d))]
    else:
        x=[]
        for i in range(n_of(d)):
            t=i/SR
            p=tau*t*f
            if k=='ash':
                v=tanh(1.6*sin(p)+.7*sin(2*p)+.55*sin(3*p+2.6*exp(-6*t)*sin(p)))
                v*=(1-.87*exp(-t/.09))*min(1,t/.028)
            else:
                v=(sin(p)+.33*sin(2*p)+.17*sin(3*p))*exp(-3.8*t)*min(1,t/.018)
            x.append(v)
        if k=='ash':
            # Nach der Kick öffnet sich die dunkle Stimme wie die Pumpe aus R39.
            fc=[115+605*(1-exp(-i/(.085*SR)))**2*exp(-i/(.36*SR)) for i in range(len(x))]
            x=svf(x,fc,1.58,'lp')
    a=.0018 if k in ('kick','deep','air','hat','tom','tick') else .006
    z=.055 if k in ('ash','low','sub') else min(.025,len(x)/SR*.14)
    return array('f',(v*min(1,i/(a*SR),(len(x)-1-i)/(z*SR)) for i,v in enumerate(normalize(x,1))))

chords={'e':(40,47,55),'a':(45,52,60),'c':(36,43,52),'g':(43,50,59),
        'd':(38,45,54),'b':(35,42,50),'s':(40,47,54),'f':(42,47,50)}
def score(hub,end):
    bars=3 if end else 32
    N=bars*2*SR
    def empty(): return [array('f',[0])*N for _ in range(2)]
    core=empty()
    solo=empty() if hub else core
    def note(j,k,g,n=40,p=0,d=.3):
        at=n_of(2*b+j/8)
        wave=tone(k,n,d)
        for side,y in enumerate(solo if k=='choir' else core):
            v=g*(1+p*(side*2-1))
            for i,a in enumerate(wave,at):
                if end and (i<0 or i>=N): continue
                y[i%N]+=v*a
    for b in range(bars):
        page=b//8
        phrase=b%4
        seq=('eecgaabf' 'cgaecdbb' 'aaeeccff' 'gdaecbse' if hub else
             'escaegbf' 'aedgcaeb' 'ccggaasb' 'eceadfbe')
        r,m,h=chords['e' if end else seq[b]]
        sub=r-12 if r>=40 else r
        for i,n in enumerate((r,m,h)):
            note(-1.6+i*.31 if not end else i*.22,'pad',(.265 if hub else .20)*(1 if i==0 else .72),n,(-.28,.39,-.07)[i],1.84)
        if end and b==2: continue
        if hub:
            # Kurzer Ruf, lange Antwort. Im dritten Abschnitt übernehmen die Felle.
            calls={'e':(59,64,62),'a':(60,64,57),'c':(55,60,64),'g':(59,62,55),
                   'b':(54,59,62),'f':(62,59,54),'d':(57,62,54),'s':(59,66,64)}
            u,v,w=calls['e' if end else seq[b]]
            line=[[(0,u),(5,v),(8,w)],[(2,w),(7,u)],[(0,v),(6,u),(10,w)],[(3,u)]][phrase]
            if end: line=[[(0,59),(5,55),(9,52)],[(0,55),(6,52)]][b]
            elif page==1: line=[(1,v),(4,u)] if b%2 else [(0,u),(7,w)]
            elif page==2 and b<22: line=[]
            elif page==3: line=[(0,w),(6,u)] if phrase%2==0 else [(2,v),(7,w)]
            for j,n in line:
                note(j,'choir',.158 if j<6 else .13,n,.06,.64 if j==line[-1][0] else .3)
            if end and b: continue
            for j in ([0,3,7,10,14],[0,5,8,11],[0,2,6,9,13],[0,3,6,10])[phrase]:
                note(j+.29,'sub',.55 if j in (0,7) else .43,sub+(7 if j in (7,11,13) else 0))
            if end: continue
            ks=[[0,4,7,10,14],[0,3,8,10,13],[0,5,7,11,14],[0,3,6,9]][phrase]
            if page==2: ks=[0,6,10] if phrase!=3 else [0,5]
            if b in (7,23): ks=[0,3,6]
            if page==3: ks=ks+[12] if phrase==3 else [0,2,6,8,11,14]
            for j in ks: note(j,'deep',.99 if not j else .80 if j%2==0 else .65)
            for j in [4,12,15]: note(j,'tick',.27 if j!=15 else .115,d=.028)
            for j in range(16):
                if j%2 and page==2: continue
                note(j,'air',[.092,.055,.15,.07][j%4],p=.14)
            rolls=([2,5,8,9,11,14],[3,6,10,12,13,14,15])[b%2] if page==2 else (
                   [2,7,10,12,13,14,15] if phrase==3 else [3,6,11,14] if page==1 else [2,6,9,12,15])
            for i,j in enumerate(rolls):
                note(j,'tom',(.76 if page==2 else .62)*(.76 if i%2 else 1),[40,47,40,35][i%4],.23*(-1)**i)
        else:
            pulse=([0,2,5,8,11,14],[0,3,6,8,10,13],[0,2,6,9,12],[0,5,8,10])[phrase]
            if page==1: pulse=[0,3,6,9,13] if b%2 else [0,2,7,10,14]
            if page==2: pulse=[0,6,11] if b%2 else [0,3,8,14]
            if b in (7,23) and not end: pulse=[0,3,6]
            if not end:
                for j in pulse: note(j,'kick',.94 if j==0 else .69 if j%2 else .79)
                for j in range(16):
                    if phrase==3 and j>=12: continue
                    note(j,'hat',[.118,.052,.098,.061][j%4],p=.17)
                if phrase==1:
                    for j,n in [(4,47),(12,40),(15,35)]: note(j,'tom',.4,n,.15)
                if phrase==3:
                    for i,j in enumerate([11,12.5,13.5,14,15]):
                        note(j,'tom',.28+.045*i,[47,47,43,40,35][i],.24-.12*i)
            if b==0 or not end:
                for j in pulse:
                    note(j+.34,'low',.48 if j%2 else .56,sub+(7 if j==11 else 0),d=.265)
                for j in ([0,8] if page!=1 else [3,10]):
                    note(j+.18,'ash',.365 if page!=2 else .41,r,d=.72)
            figure=[m+12,h,r+24,m+12,r+12,h,m+12,h+12]
            if phrase%2: figure=figure[::-1]
            steps=[[1,3,4,6,9,10,12,15],[0,3,5,6,8,11,13,14],[2,5,9,14],[0,2,5,7,9,12,14,15]][page]
            if end: steps=[0,3,6,10,13] if not b else [0,5,10]
            for i,j in enumerate(steps):
                if not end and phrase==3 and j>10: continue
                note(j,'pluck',.19 if i%3==0 else .132,figure[i],.33*(-1)**i)
    return core,solo

def ff(*args,pcm=None):
    return sp.check_output(['ffmpeg','-v','error','-y',*map(str,args)],input=pcm)
fmt=['-f','f32le','-ar',SR,'-ac',2,'-i','-']
def room(ch,hub,end):
    length=len(ch[0])
    x=array('f')
    for y in ch:
        y[:]=y[-4*SR:]+y+y[:SR] if not end else array('f',[0])*(4*SR)+y
    x=array('f',[0])*(2*len(ch[0]))
    x[::2],x[1::2]=ch
    fx='volume=0.16,highpass=f=31,aecho=1:0.91:43|79|127|211|337|521|819:0.16|0.13|0.11|0.09|0.07|0.045|0.025,lowpass=f=8300'
    if not hub: fx='aresample=22050,'+fx+',aresample=44100'
    return array('f',ff(*fmt,'-af',fx,'-f','f32le','-',pcm=x.tobytes()))[8*SR:8*SR+2*length]

def render(hub,end):
    core,solo=score(hub,end)
    x=room(core,hub,end)
    if hub:
        y=room(solo,True,end)
        print('PS1',end,flush=True)
        a,b=PS.ps1_loop([list(x[::2]),list(x[1::2])])
        for i in range(len(a)):
            x[2*i]=a[i]+y[2*i]
            x[2*i+1]=b[i]+y[2*i+1]
    # Kleine gemeinsame Schnittfenster an den Taktgrenzen
    for pos in range(0,len(x),4*SR):
        for j in range(-400,119):
            g=.5-.5*cos(tau*.5*max(0,abs(j)-45)/(355 if j<0 else 74))
            for c in range(2): x[pos+2*j+c]*=g
    if end:
        for i in range(2*SR): x[-1-i]*=.5-.5*cos(tau*.5*i/(2*SR))
    return x.tobytes()

def build(folder):
    hub=folder.name=='b'
    def save(name,g=None):
        data=render(hub,g is not None)
        target=folder/(name+'.ogg')
        def write(level):
            ff(*fmt,'-af',f'volume={level}dB','-c:a','libvorbis','-q:a',9,target,pcm=data)
        if g is None:
            write(0)
            g=-23.2-check.messen(target)[2]
        write(g)
        z=array('f',ff('-i',target,'-f','f32le','-'))
        assert len(z)*4==len(data)
        print(name,len(z)//2,check.messen(target),flush=True)
        return z,g
    x,g=save('kampf')
    y,_=save('kampf-auslaufen',g)
    def jump(i,w):
        return round(20*log10(max(1e-10,abs(x[i-2]-w[0]),abs(x[i-1]-w[1]))),2)
    print('Loop',jump(len(x),x),'Ende',20*log10(max(1e-10,max(map(abs,y[-4410:])))))
    print('Schnitte',[jump(i,y) for i in range(4*SR,len(x)+1,4*SR)])
    fx=('[0]asplit[alt][neu];[alt]atrim=end=9.23,afade=t=out:st=8.23:d=1[i];'
        '[1]atrim=end=30,afade=t=in:d=1,adelay=8230:all=1[k];[2]adelay=38230:all=1[e];'
        '[neu]atrim=end=14,afade=t=in:d=4,adelay=40230:all=1[n];'
        '[i][k][e][n]amix=inputs=4:normalize=0,volume=-7.1dB')
    ff('-i',R/'assets/audio/musik-katakomben.ogg','-i',folder/'kampf.ogg','-i',folder/'kampf-auslaufen.ogg',
       '-filter_complex',fx,'-c:a','libvorbis','-q:a',8,folder/'hoerprobe.ogg')


