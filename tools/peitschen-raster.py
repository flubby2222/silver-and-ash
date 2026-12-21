"""Raster und Prüfungen für den Nahkampf-Kegel (Trefferregel wie MeleeStrike.Hits, ohne Wände).
Regel: Ein Körper, der GANZ hinter der Blickebene durch die Augen liegt (Dot(zumKörper, vorwärts) < -Körperradius), wird nie getroffen.

Aufruf:
  python tools/peitschen-raster.py                      Raster Winkel x Spitze der Peitsche (Schaden/s gegen 5 Ghule, Fuß-Test)
  python tools/peitschen-raster.py --pruefen            alte gegen neue Regel für alle Waffen aus balance.json, alle Körper, mehrere Blickneigungen
  python tools/peitschen-raster.py --winkel 26 --spitze 2 --pruefen   dasselbe mit anderen Peitschenwerten
Optionen: --winkel/--spitze (Listen), --schaden/--abkling/--reichweite (Peitsche), --raster 0.05 (Schrittweite der Abtastung)."""
import argparse, json, math, random, re
from pathlib import Path

EYE = 1.6
PLAYER_R = 0.35            # BodySizes.Player.Radius
# Körper der Gegner: Name, Radius, Höhe, Höhen des Fußpunkts über dem Boden
KOERPER = [("Ghul", 0.4, 1.0, [0.0]), ("Starker Ghul", 0.52, 1.3, [0.0]), ("Gruftwächter", 0.3, 1.8, [0.0]),
           ("Gorm", 0.9, 3.2, [0.0]), ("Fledermaus", 0.35, 0.4, [0.6, 1.4, 2.2])]
NEIGUNGEN = [0, 20, -20, 45, -45, 70, -70]   # Grad, positiv = nach oben

def waffen():
    text = (Path(__file__).resolve().parent.parent / "assets" / "balance.json").read_text(encoding="utf-8")
    daten = json.loads(re.sub(r"//[^\n]*", "", text))
    return {n: daten[k] for n, k in [("Klinge", "blade"), ("Keule", "club"), ("Axt", "huntersAxe"), ("Peitsche", "whip")]}

def trifft(reichweite, winkel, hinter, x, z, r, h, y0, neigung=0.0, regel=True, augen=EYE):
    """Körper an (x, z) vor dem Spieler (Blick +z, geneigt um `neigung` Grad)."""
    ay = min(max(augen, y0), y0 + h)
    p = math.radians(neigung)
    f = (0.0, math.sin(p), math.cos(p))
    zu = (x, ay - augen, z)
    dist = math.sqrt(sum(c * c for c in zu))
    if dist - r > reichweite:
        return False
    if regel and sum(a * b for a, b in zip(zu, f)) < -r:
        return False
    von = [zu[i] + f[i] * hinter for i in range(3)]
    l = math.sqrt(sum(c * c for c in von))
    return not (l > 0.0001 and sum(a * b for a, b in zip(von, f)) / l < math.cos(math.radians(winkel / 2)))

def rate(schaden, abkling, reichweite, winkel, hinter, rmax, n=5, versuche=60000):
    rnd = random.Random(1)
    t = 0
    for _ in range(versuche):
        ang = math.radians(rnd.uniform(-45, 45))
        d = rmax * math.sqrt(rnd.random())
        t += trifft(reichweite, winkel, hinter, d * math.sin(ang), d * math.cos(ang), 0.4, 1.0, 0.0)
    return t / versuche * n * schaden / abkling

def raster(a):
    print("Peitsche: winkel spitze | 6m  3m | fuss")
    for w in map(float, a.winkel.split(",")):
        for s in map(float, a.spitze.split(",")):
            fuss = trifft(a.reichweite, w, s, 0.0, PLAYER_R + 0.4 + 0.01, 0.4, 1.0, 0.0)
            print(f"{w:5.0f} {s:5.1f} | {rate(a.schaden, a.abkling, a.reichweite, w, s, 6):3.0f} {rate(a.schaden, a.abkling, a.reichweite, w, s, 3):3.0f} | {'ja ' if fuss else 'NEIN'}")

def punkte(schritt, weite=8.0):
    n = int(weite / schritt)
    return [(xi * schritt, zi * schritt) for xi in range(-n, n + 1) for zi in range(-n, n + 1)]

def pruefen(a):
    """Je Waffe, Körper, Neigung: Treffer alt (ohne Regel) / neu (mit Regel) auf einem Raster; Unterschiede nur an
    erreichbaren Lagen (Körper und Spieler überschneiden sich nicht: waagerechter Abstand >= Spielerradius + Körperradius)."""
    ws = waffen()
    ws["Peitsche"] = dict(ws["Peitsche"], angle=float(a.winkel.split(",")[0]), coneStartBehind=float(a.spitze.split(",")[0]))
    if a.alt:
        ws["Peitsche (50/0,6)"] = dict(ws["Peitsche"], angle=50, coneStartBehind=0.6)
    pts = punkte(a.raster)
    print(f"Abtastung {a.raster} m, +-8 m; Neigungen {NEIGUNGEN}; Körper {[k[0] for k in KOERPER]}")
    print("Waffe | Treffer alt | Unterschiede (alt, neu) gesamt | davon erreichbar | neu getroffen waagerecht hinten (z<0, erreichbar)")
    for name, w in ws.items():
        alt = unt = unt_err = hint = 0
        for _, r, h, ys in KOERPER:
            for y0 in ys:
                for neig in NEIGUNGEN:
                    for x, z in pts:
                        args = (w["range"], w["angle"], w["coneStartBehind"], x, z, r, h, y0, neig)
                        o = trifft(*args, regel=False)
                        if not o:
                            continue
                        alt += 1
                        n = trifft(*args, regel=True)
                        err = math.hypot(x, z) >= PLAYER_R + r
                        if not n:
                            unt += 1
                            unt_err += err
                        elif z < 0 and err:
                            hint += 1
        print(f"{name} | {alt} | {unt} | {unt_err} | {hint}")

def main():
    p = argparse.ArgumentParser()
    p.add_argument("--winkel", default="26,30,34,38,42,44,48,50")
    p.add_argument("--spitze", default="0.6,0.8,1.0,1.2,1.4,1.6,1.8,2.0")
    p.add_argument("--schaden", type=float, default=45)
    p.add_argument("--abkling", type=float, default=0.7)
    p.add_argument("--reichweite", type=float, default=6)
    p.add_argument("--raster", type=float, default=0.05)
    p.add_argument("--pruefen", action="store_true")
    p.add_argument("--alt", action="store_true", help="mit --pruefen: zusätzlich die alte Peitsche 50/0,6 zeigen")
    a = p.parse_args()
    pruefen(a) if a.pruefen else raster(a)

main()
