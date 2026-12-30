"""Klang der Mix-Fassung: die heutige Spielspur mit dem ansteigenden Balgzug von A, nichts von A3.

python -B design/proben/animation/truhe-astra-1801/runde-3-mix/bauen.py
"""
import sys
sys.dont_write_bytecode = True
import importlib.util
from math import sin, tau, sqrt, log10, tanh
from pathlib import Path
from random import Random

D = Path(__file__).resolve().parent
_spec = importlib.util.spec_from_file_location('bauen_r2', D.parent/'runde-2/bauen.py')
r2 = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(r2)
read, array, wave, AUDIO, T, SR, NAMES, NOTES = r2.read, r2.array, r2.wave, r2.AUDIO, r2.T, r2.SR, r2.NAMES, r2.NOTES


def track(n):
    return D/f'mix-{NAMES[n].lower()}.wav'


def breaths(n):
    """(Tick des Schlags, Atem in Ticks, Stärke 1 bis 5) je Schlag; dieselben Zahlen wie in ChestRevealView."""
    return [(50+54*j, 29 if j == n-1 else 14+3*j, 5 if j == n-1 else j+1) for j in range(n)]


def render(n):
    source = read(AUDIO/f'kiste-enthuellung-{n}-{NAMES[n].lower()}.wav')
    out = [x/32768 for x in source]
    rng = Random(1801)
    for (beat, span, level), hz in zip(breaths(n), NOTES):
        length = span*T
        strength = 1.3*(.66 + .1*level)
        wind = 0
        for i in range(length):
            u = i/length
            wind += .085*(rng.uniform(-1, 1) - wind)
            # Wie in Runde 1: die Tonhöhe steigt von 0,72 auf 1,0 des Schlagtons.
            p = tau*hz*(length/SR)*(.72*u + .14*u*u)
            env = u**1.3 * min(1, (length-i)/(.8*T))
            a = beat*T - length + i
            out[a] = out[a]*(1-.85*env) + strength*env*(.13*sin(p)+.068*sin(2*p)+.19*wind)
    power = sum(x*x for x in source)
    gain = sqrt(power/sum(x*x for x in out))

    def soft(x):
        return x if abs(x) < 26000 else (1 if x > 0 else -1)*(26000+6000*tanh((abs(x)-26000)/6000))

    pcm = array('h', (round(soft(x*gain)) for x in out))
    db = 10*log10(sum(x*x for x in pcm)/power)
    assert abs(db) <= 1
    assert max(map(abs, pcm)) < 32767
    print(n, NAMES[n], round(db, 3), 'dB RMS, Spitze', max(map(abs, pcm)), '(heute', max(map(abs, source)), ')')
    with wave.open(str(track(n)), 'wb') as w:
        w.setparams((1, 2, SR, 0, 'NONE', ''))
        w.writeframes(pcm)


if __name__ == '__main__':
    for n in NAMES:
        render(n)
