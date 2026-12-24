"""Bruchklang-Synthese von Astra, übernommen für die Streuungen (#1458).

Herkunft: Astra, design/proben/audio/zerbrechen-astra-1458/bauen.py, Commit b1f6f60a auf dem (nur lokalen) Branch
chore/zerbrechen-klang-astra-1458. Übernommen sind PLAN, die Seeds der Fassung c, loud() und synth() ohne die
Fassung d, ohne Filme und Bilder. Ergänzt ist nur `streu`: Ohne streu entsteht Fassung c bytegleich
(streuen.py prüft das an der Prüfsumme), mit streu eine Streuung. Nur Python-Standardbibliothek.
"""
import math
import random
from array import array

SR = 44100
TICK = SR // 60
# Sekunden, Ziel (lautestes 100-ms-Fenster, dBFS), Bruch (Tick), Körper/Bruchband in Hz, Teile (Tick, Gewicht)
PLAN = {
    "holz-gross": (.98, -14.5, 2, 145, 1650,
                   [(11,.16),(21,.65),(23,.32),(23.8,.58),(26,.29),(29,.66),(33,.13),(39,.11)]),
    "holz-klein": (.67, -17.5, 2, 245, 2700,
                   [(12.7,.45),(16.4,.21),(21.2,.51),(23.6,.18),(29.7,.2),(33,.08)]),
}
SEED_C = {"holz-gross": 146501, "holz-klein": 146011}
RINGE = (11, 33, 39)  # Tick-Nummern der Fassreifen im Original


def loud(x):
    n = SR // 10
    best = total = sum(v*v for v in x[:n])
    for a, b in zip(x, x[n:]):
        total += b*b - a*a
        best = max(best, total)
    return math.sqrt(best/n)


def synth(name, streu=None):
    """streu = None: Fassung c. Sonst dict mit seed, tonhoehe (Faktor), ziel (dBFS) und spitze (linear)."""
    seconds, target, split, body, edge, parts = PLAN[name]
    small = name == "holz-klein"
    seed, spitze = SEED_C[name], .62
    teile = [(tick, tick, weight) for tick, weight in parts]  # (Tick im Original, Einsatz, Gewicht)
    if streu:
        seed, spitze, target = streu["seed"], streu["spitze"], streu["ziel"]
        body, edge = body*streu["tonhoehe"], edge*streu["tonhoehe"]
        v = random.Random(seed*10+7)
        teile = [(tick, tick + v.uniform(-1.4, 1.4), weight*v.uniform(.75, 1.3)) for tick, weight in parts]
    rng = random.Random(seed)
    u = rng.uniform
    x = [0.] * round(seconds*SR)

    def grain(tick, hz, gain, decay, rise=.35, fall=0):
        """Breites Rauschband, zwei Tiefpässe und Gleichanteilfilter. Zeiten in ms."""
        start = round(tick*TICK)
        a = b = base = 0.
        buf = []
        tau = decay*SR/1000
        for i in range(min(len(x)-start, round(7*tau))):
            t = i/tau
            k = 1 - math.exp(-7*hz/(SR*(1+fall*t)))
            a += k*(u(-1, 1)-a)
            b += k*(a-b)
            base += .36*k*(b-base)
            env = min(1, i*1000/(rise*SR))*math.exp(-t)
            buf.append((b-base)*env)
        scale = gain/max(map(abs, buf))
        for i, v in enumerate(buf, start):
            x[i] += scale*v

    # Treffer, kurze Kontaktfläche und nachgebender Körper
    grain(0, body, .84, 48 if small else 75, 1.6, .35)
    grain(0, edge*.72, .54, 15, .25)
    # Bruchfront
    grain(split, edge, .83, 7)
    grain(split, body*1.6, .69, 58, 2, .28)
    span = 8 if small else 16
    for j in range(19):
        lag = span*rng.random()**1.8
        strength = u(.24,.68)*math.exp(-lag/span*1.8)
        f = edge*u(.45,1.3)
        for k in range(1 + rng.randrange(5)):
            grain(split+lag+k*u(.06,.32), f*u(.7,1.6), strength/(1+k*.5), u(1,4), .18)
    # Bodenkontakt, daran hängen Abrieb und kleinere Bruchstücke.
    for original, tick, weight in teile:
        ring = name == "holz-gross" and original in RINGE
        f = 810*(streu["tonhoehe"] if streu else 1) if ring else body*u(1.05,2.4)
        width = u(7,19)
        grain(tick, f, weight*.88, width, u(.4,2), .16)
        grain(tick, f*1.7, weight*.38, width*.6, 1, .4)
        for _ in range(9):
            lag = rng.random()**2*5
            grain(tick+lag, f*u(1.2,4), weight*u(.07,.34)/(1+lag), u(1,5))
    for i in range(round(.12*SR)):
        x[-1-i] *= .5-.5*math.cos(math.pi*i/(.12*SR))
    gain = min(10**(target/20)/loud(x), spitze/max(map(abs,x)))
    return array("h", (round(v*32768*gain) for v in x))
