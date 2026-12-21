"""Raster für Kegelwinkel x Kegelspitze einer Nahkampfwaffe (Trefferregel wie MeleeStrike.Hits, ohne Wände).
Je Zelle: Schaden/s gegen N Ghule im 90°-Sektor bis 6 m und bis 3 m, ob ein Ghul dicht am Fuß (Test-Lage) getroffen wird,
und ob etwas HINTER dem Spieler (z < 0) getroffen wird, das mit der heutigen Spitze nicht getroffen wird.
Aufruf: python tools/peitschen-raster.py [--winkel 26,30,...] [--spitze 0.6,1,...] [--schaden 45 --abkling 0.7 --reichweite 6]"""
import argparse, math, random

EYE, RADIUS, HEIGHT = 1.6, 0.4, 1.0
PLAYER_R = 0.35   # BodySizes.Player.Radius: nur für die Fuß-Lage

def trifft(reichweite, winkel, hinter, x, z):
    dy = min(EYE, HEIGHT) - EYE
    if math.sqrt(x * x + dy * dy + z * z) - RADIUS > reichweite:
        return False
    l = math.sqrt(x * x + dy * dy + (z + hinter) ** 2)
    return not (l > 0.0001 and (z + hinter) / l < math.cos(math.radians(winkel / 2)))

def rate(a, winkel, hinter, rmax, n=5, versuche=60000):
    rnd = random.Random(1)
    t = 0
    for _ in range(versuche):
        ang = math.radians(rnd.uniform(-45, 45))
        d = rmax * math.sqrt(rnd.random())
        t += trifft(a.reichweite, winkel, hinter, d * math.sin(ang), d * math.cos(ang))
    return t / versuche * n * a.schaden / a.abkling

def hinten(a, winkel, hinter):
    """Rasterpunkte mit z<0 (neben/hinter dem Spieler), die getroffen werden, bei der heutigen Spitze 0,6 aber nicht."""
    n = 0
    for xi in range(-60, 61):
        for zi in range(-30, 0):
            x, z = xi / 10, zi / 10
            if trifft(a.reichweite, winkel, hinter, x, z) and not trifft(a.reichweite, 50, 0.6, x, z):
                n += 1
    return n

def main():
    p = argparse.ArgumentParser()
    p.add_argument("--winkel", default="26,30,34,38,42,44,48,50")
    p.add_argument("--spitze", default="0.6,0.8,1.0,1.2,1.4,1.6,1.8,2.0")
    p.add_argument("--schaden", type=float, default=45)
    p.add_argument("--abkling", type=float, default=0.7)
    p.add_argument("--reichweite", type=float, default=6)
    a = p.parse_args()
    print("winkel spitze | 6m  3m | fuss | hinten-neu")
    for w in map(float, a.winkel.split(",")):
        for s in map(float, a.spitze.split(",")):
            fuss = trifft(a.reichweite, w, s, 0.0, PLAYER_R + RADIUS + 0.01)
            print(f"{w:5.0f} {s:5.1f} | {rate(a, w, s, 6):3.0f} {rate(a, w, s, 3):3.0f} | {'ja ' if fuss else 'NEIN'} | {hinten(a, w, s)}")

main()
