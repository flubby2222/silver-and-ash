"""Aus dem Repo mit Python 3.12 starten."""
from pathlib import Path
import audioop as a, subprocess as sp, re, random
from math import sin, cos, exp, tau, log10, tanh
from functools import cache
from array import array

D = Path(__file__).resolve().parent
S = 48000
B = S*8  # bytes per second
step = B//8
rnd = random.Random(1208)
db = lambda v: 20*log10(max(v,1e-10))
gain = lambda x,g: a.mul(x,4,g)
add = lambda x,y: a.add(x,y,4)

def ff(args,data=None):
    return sp.run(['ffmpeg','-hide_banner','-nostats','-y',*args],input=data,
                  capture_output=True,check=True)

raw = '-f s32le -ar 48000 -ac 2 -i -'.split()
def decode(path):
    return ff(['-i',path,'-ar','48000','-ac','2','-f','s32le','-']).stdout

def loud(x):
    r = ff(raw+['-af','ebur128=framelog=verbose','-f','null','-'],x)
    return float(re.findall(rb'I:\s+(-?[.0-9]+) LUFS',r.stderr)[-1])

def save(name,x,g):
    path = D/(name+'.ogg')
    ff(raw+['-af',f'volume={g}','-c:a','libvorbis','-q:a','8',path],x)
    y = decode(path)
    assert len(y)==len(x)
    print(name,len(y)//8,len(y)/B,loud(y),db(a.max(y,4)/2**31))
    return y

@cache
def voice(k,n=0):
    dur,attack = dict(K=(.32,.002),R=(.17,.0018),H=(.08,.004),
                      P=(.16,.004),L=(.117,.004),C=(2.32,.28))[k]
    f=440*2**((n-69)/12)
    out=array('i')
    z=0
    for i in range(round(S*dur)):
        t=i/S
        p=tau*t*f
        if k=='K':
            u=tau*(49*t+2.35*(1-exp(-62*t)))
            v=1.32*tanh(1.7*sin(u)+.24*sin(3*u))*exp(-13*t)+.46*sin(14500*t)*exp(-175*t)
        elif k=='R':
            v=.24*(sin(11100*t)*exp(-108*t)+sin(1630*t)*exp(-42*t)+.64*sin(5470*t)*exp(-60*t)+rnd.uniform(-1,1)*exp(-63*t))
        elif k=='H':
            r=rnd.uniform(-1,1)
            v=(r-z)*exp(-62*t)
            z=r
        elif k=='L':
            v=.85*tanh(1.4*sin(p)+.52*sin(2*p)+.34*sin(3*p)+.22*sin(5*p)+.33*sin(8*p)+.22*sin(12*p)+.17*sin(16*p))*exp(-4*t)
        elif k=='P':
            v=.29*sum(sin(h*p+.24*sin(p*2))*h**(-.75) for h in range(1,18))*exp(-17*t)
        else:
            v=.079*(.69-.22*cos(tau*2*t)-.12*cos(tau*.5*t))*(sin(p)+.53*sin(2*p)+.28*sin(3*p)+.22*sin(4*p)+.24*sin(6*p)+.14*sin(7*p))
        env=sin(1.570796*min(1,t/attack,(dur-t)/(.55 if k=='C' else .026)))**2
        out.append(int(2**27*v*env))
    return out.tobytes()

def render(bars,exit=False):
    size=bars*2*B
    buf=bytearray(size+B)
    def play(j,k,n=0,g=1,pan=0):
        pos=(16*b+j)*step
        x=a.tostereo(voice(k,n),4,g*(1-pan),g*(1+pan))
        end=min(len(buf),pos+len(x))
        buf[pos:end]=add(buf[pos:end],x[:end-pos])
    chords={'e':(40,52,59,67),'c':(36,52,60,67),'a':(45,52,60,69),
            'd':(38,54,62,69),'b':(35,54,59,62),'g':(43,55,59,67)}
    for b in range(bars):
        root,*notes=chords['e' if exit else 'eeceacebecgdaabecceegdbbeacecabe'[b]]
        for i,n in enumerate(notes):
            play(0,'C',n,(2.1 if exit else 1.05+.31*(b%4)),(i-1)*.48)
        if exit and b==2: continue
        accents=[[0,3,6,10,13],[0,2,5,9,12],[0,3,7,10,14],[0,2,6,9,11,14]][b%4]
        if not exit:
            for j in range(16):
                if j%4==0: play(j,'K',g=1 if j%8==0 else .86)
                if j%8==4: play(j,'R',pan=.1)
                play(j,'H',j%5,[.075,.064,.125,.09][j%4],.24*(-1)**j)
        if not exit or b==0:
            for j in ([1,2,3,6,7,9,11,13,14] if b%8<4 else [1,3,5,6,9,10,11,14,15]):
                play(j,'L',root+(12 if j in (7,11) and b%2 else 0),.94 if j in accents else .79)
        for i,j in enumerate(accents):
            q=[1,0,0,2,1,0] if b//8%2==0 else [0,1,2,1,2,0]
            play(j,'P',notes[q[i]],(.65 if j else .57)*(.92 if exit else 1),.29*(-1)**i)
            if i in (0,2): play(j,'P',52,.37,-.2)
    x=bytes(buf[:size])
    if not exit: x=add(x[:B],buf[size:])+x[B:]
    y=x
    for ms,g in [(29,.14),(47,.11),(81,.075),(113,.052),(167,.04),(259,.028),(357,.019)]:
        m=ms*B//1000
        echo=a.tostereo(a.tomono(x,4,.5,.5),4,g*.5,g*1.5) if ms%3 else gain(x,g)
        y=add(y,(bytes(m) if exit else echo[-m:])+echo[:-m])
    data=array('i',y)
    for end in range(2*S,len(data)//2+1,2*S):
        width=S if exit and end==bars*2*S else 288
        for i in range(width):
            for c in (0,1):
                h=2*(end-i-1)+c
                data[h]=int(data[h]*sin(1.570796*i/width)**2)
                if end<bars*2*S or not exit:
                    h=2*((end+i)%(bars*2*S))+c
                    data[h]=int(data[h]*min(1,i/96))
    return data.tobytes()

x=render(32)
scale=10**((-23.2-loud(x))/20)
loop=save('kampf',x,scale)
tail=save('kampf-auslaufen',render(3,True),scale)
def jump(left,right):
    return db(max(abs(a.getsample(left,4,i)-a.getsample(right,4,i)) for i in range(2))/2**31)
print('loop',jump(loop[-8:],loop),'exits',max(jump(loop[j-8:j],tail) for j in range(2*B,len(loop)+1,2*B)))
print('end',db(a.max(tail[-B//20:],4)/2**31))
print('BPM',60*S/(step*4//8))
levels=[db(a.rms(loop[i:i+B//100],4)/2**31) for i in range(0,len(loop),B//100)]
print('P95-P05',sorted(levels)[6080]-sorted(levels)[320])
idle=decode(D.parents[4]/'assets/audio/musik-katakomben.ogg')
def fade(x,up):
    return ff(raw+['-af',f'afade=t={up}:d={len(x)/B}','-f','s32le','-'],x).stdout
s=823*B//100
demo=idle[:s]+add(fade(idle[s:s+B],'out'),fade(loop[:B],'in'))+loop[B:30*B]
demo+=tail[:2*B]+add(tail[2*B:],fade(idle[:4*B],'in'))+idle[4*B:14*B]
save('hoerprobe',demo,10**(-7.1/20))

r=ff(raw+['-af','aspectralstats=win_size=2048:overlap=0.5,ametadata=print:key=lavfi.aspectralstats.1.centroid','-f','null','-'],loop)
centroids=[float(v) for v in re.findall(rb'centroid=([.0-9]+)',r.stderr)]
if centroids: print('centroid L',sum(centroids)/len(centroids))
hits=[]
for i in range(3,len(levels)):
    if levels[i]-min(levels[i-3:i])>=6 and (not hits or i-hits[-1]>=7):
        hits.append(i)
print('attacks/s',len(hits)/64)
for j in [4,15,23,31,32]:
    print(j,jump(loop[j*2*B-8:j*2*B],tail))

