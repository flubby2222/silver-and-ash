"""Runde 2. Die synthetische A-Spur aus Runde 1 bleibt der gemeinsame Kern."""
from array import array
from math import sin, tau, exp
from pathlib import Path
from random import Random
import wave

D = Path(__file__).resolve().parent
AUDIO = D.parents[4]/'assets/audio'
T, SR = 735, 44100
BEATS = [50,104,158,212,266]
NAMES = ['Common','Rare','Epic','Legendary','Vampiric']


def file(v,n):
    return (D.parent if v=='a' else D)/f'enthuellung-{v}-{n}.wav'


def additions(v):
    rng = Random(1640)
    big = v=='a2'
    buf = [0.] * (330*T)
    events, layers = [], []

    def voice(tick,key,level,decay,attack=.003,bend=0):
        events.append(tick)
        start = round(tick*T)
        hz = 440*2**((key-69)/12)
        phase = rng.random()*tau
        length = min(len(buf)-start,round((attack+7*decay)*SR))
        for i in range(length):
            t = i/SR
            p = phase+tau*hz*(t+bend*.08*(1-exp(-t/.08)))
            env = sin(min(1,t/attack)*tau/4)**2 * exp(-max(0,t-attack)/decay)
            env *= min(1,(length-i)/220)**2
            buf[start+i] += level*env*(sin(p)+.25*sin(2*p)+.11*sin(3*p))

    for j,(lo,hi,root) in enumerate(zip([0]+BEATS,BEATS,[57,60,62,64,69])):
        step = (hi-lo)/8
        for k in range(8):
            t = lo+k*step
            if k >= 6-j or big and k%2:
                voice(t+step*.5,root+[12,19,15,24][k%4],(.018+.003*j)*(1.26 if big else 1),.033)
            if k in (3,7) or big and k in (1,5):
                voice(t,root-12 if k==3 else root-24,.026+.004*j,.072)
            if big and j>=1 and k in (4,6):
                voice(t+step*.25,root+7,.026,.087)
            if big and j>=2 and k>=8-j:
                voice(t+step*.75,root+24,.014,.021)
        voice(hi-13,root+19,(.031+.004*j)*(1.35 if big else 1),.045,.205,-.52)
        if big:
            voice(hi-18,root+7,.032+.003*j,.059,.282,-.35)
        # Zunehmender Körper unter dem kurzen Originalanschlag.
        voice(hi,root-12,[.055,.084,.111,.134,.155][j],.074,.009)
        voice(hi,root+7,(.032+.009*j)*(1.35 if big else 1),.095,.012)
        layers.append(buf[:(hi+24)*T])
    return layers,events


def render(v,n,layer):
    with wave.open(str(file('a',n))) as w:
        core = array('h',w.readframes(w.getnframes()))
    end = BEATS[n-1]*T
    # Zwei Ticks nach der Entscheidung in die unveränderte Schlussfigur überleiten.
    for i in range(end+24*T):
        fade = sin(min(1,max(0,(end+24*T-i)/(22*T)))*tau/4)**2
        core[i] = round(core[i]*(1-.22*fade)+layer[n-1][i]*32768*fade)
    # Feste, weich interpolierte Schlaggewichte, unabhängig vom Signalpegel.
    weights = [.95,.96,1.14,1.12,1.02] if v=='a1' else [.88,.98,.98,1.08,1.14]
    for beat,gain in zip(BEATS[:n],weights):
        for i in range(-2*T,10*T):
            amount = sin(min(1,1+i/(2*T),(10*T-i)/(6*T))*tau/4)**2
            core[beat*T+i] = round(core[beat*T+i]*(1+(gain-1)*amount))
    return core


if __name__ == '__main__':
    for v in ('a1','a2'):
        layer,_ = additions(v)
        for n in range(1,6):
            with wave.open(str(file(v,n)),'wb') as w:
                w.setparams((1,2,SR,0,'NONE',''))
                w.writeframes(render(v,n,layer))
