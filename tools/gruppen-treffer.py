"""Gruppenmessung der Nahkampfwaffen: erwartete Treffer und Schaden je Sekunde bei N Ghulen,
zufällig verteilt in einem Sektor vor dem Spieler. Trefferregel wie MeleeStrike.Hits (ohne Wände, ohne Heranziehen).
Aufruf: python tools/gruppen-treffer.py [--n 5] [--reichweite 6] [--sektor 90] [--versuche 200000] [--peitsche 30,34,38]
Waffenwerte unten in WAFFEN (aus assets/balance.json; Peitsche mit altem Stand 50/0,6, mit Winkel 30 und mit dem neuen Stand 26/2,0).
Seit PR 1364 gilt in MeleeStrike.Hits zusätzlich: nichts hinter der Blickebene durch die Augen; der Sektor liegt vor dem Spieler, die Regel ändert hier nichts."""
import argparse, math, random

EYE, RADIUS, HEIGHT = 1.6, 0.4, 1.0   # BodySizes.Player.EyeHeight, Ghoul.Radius, Ghoul.Height
# Name: (Schaden, Abklingzeit, Reichweite, Winkel, Kegelspitze hinter den Augen)
WAFFEN = {
    "Klinge": (40, 0.4, 2.5, 60, 0.6),
    "Keule": (50, 0.55, 2.0, 90, 0.6),
    "Axt": (80, 0.8, 2.5, 150, 0.6),
    "Peitsche 50": (45, 0.7, 6.0, 50, 0.6),
    "Peitsche 30": (45, 0.7, 6.0, 30, 0.6),   # bricht den Fuß-Test (WhipTests), nur zum Vergleich
    "Peitsche 26/2,0": (45, 0.7, 6.0, 26, 2.0),   # Stand von PR 1364 (#1044): in balance.json
}

def trifft(waffe, x, z):
    _, _, reichweite, winkel, hinter = waffe
    ay = min(max(EYE, 0.0), HEIGHT)
    dx, dy, dz = x, ay - EYE, z
    dist = math.sqrt(dx * dx + dy * dy + dz * dz)
    if dist - RADIUS > reichweite:
        return False
    laenge = math.sqrt(dx * dx + dy * dy + (dz + hinter) ** 2)
    return not (laenge > 0.0001 and (dz + hinter) / laenge < math.cos(math.radians(winkel / 2)))

def main():
    p = argparse.ArgumentParser()
    p.add_argument("--n", type=int, default=5)
    p.add_argument("--reichweite", type=float, default=6.0)
    p.add_argument("--sektor", type=float, default=90.0)
    p.add_argument("--versuche", type=int, default=200000)
    p.add_argument("--peitsche", default="", help="zusätzliche Peitschen-Winkel in Grad (Spitze 2,0), mit Komma")
    a = p.parse_args()
    for winkel in filter(None, a.peitsche.split(",")):
        WAFFEN[f"Peitsche {winkel}/2,0"] = (45, 0.7, 6.0, float(winkel), 2.0)
    random.seed(1)
    for name, w in WAFFEN.items():
        treffer = 0
        for _ in range(a.versuche):
            ang = math.radians(random.uniform(-a.sektor / 2, a.sektor / 2))
            d = a.reichweite * math.sqrt(random.random())   # gleichmäßig nach Fläche
            if trifft(w, d * math.sin(ang), d * math.cos(ang)):
                treffer += 1
        je_schlag = treffer / a.versuche * a.n
        print(f"{name:12} {je_schlag:5.2f} Treffer je Schlag, {je_schlag * w[0] / w[1]:6.0f} Schaden/s (n={a.n}, bis {a.reichweite} m)")

main()
