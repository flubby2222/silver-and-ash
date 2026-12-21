# Erzeugt die Haltungstabellen der Bewegung zwischen zwei Schüssen (Issue #1146).
# Eine Zeile je Tick der Wartezeit (Gewehr 84, Messer 60), Zeile 0 und letzte Zeile sind Nullausschlag (Ruhehaltung).
# Gewehr-Spalten: x, y, z (m), lift, roll, hammer (Grad). Messer-Spalten: x, y, z (m), pitch, yaw, roll, fan (Grad).
# Aufruf: python tabellen.py <Ordner>
import math, os, sys

def smooth(u):
    u = max(0.0, min(1.0, u))
    return u * u * (3 - 2 * u)

def pulse(t, a, b, c, d):
    """0 bis a, hoch bis b, Plateau bis c, runter bis d (je glatt)."""
    if t <= a or t >= d: return 0.0
    if t < b: return smooth((t - a) / (b - a))
    if t <= c: return 1.0
    return 1.0 - smooth((t - c) / (d - c))

def gewehr(n=84):
    rows = []
    for i in range(n + 1):
        t = i
        # 1 Nachfassen: Hand rutscht nach hinten und senkt sich, Laufmündung sinkt (Tick 8..40)
        regrip = pulse(t, 8, 22, 30, 44)
        # 2 Hahn spannen: kurzer Ruck der Hand nach hinten, Hahn kippt (Tick 36..60)
        pull = pulse(t, 38, 46, 48, 58)
        hammer = 30.0 * smooth((t - 40) / 8.0) * (1 - smooth((t - 66) / 14.0))
        x = 0.0
        y = -0.020 * regrip
        z = -0.022 * regrip - 0.016 * pull
        lift = -4.0 * regrip + 2.5 * pull
        roll = 5.0 * regrip - 3.0 * pull
        rows.append((x, y, z, lift, roll, hammer))
    return rows

def messer(n=60):
    rows = []
    for i in range(n + 1):
        t = i
        # Wurf endet bei Tick 40; danach greift die Hand das nächste Messer: Handgelenk dreht, Hand taucht leicht ab, Fächer öffnet kurz
        grab = pulse(t, 14, 30, 38, 52)
        tug = pulse(t, 40, 46, 48, 58)
        x = 0.012 * grab
        y = -0.030 * grab + 0.008 * tug
        z = -0.010 * grab
        pitch = 10.0 * grab - 6.0 * tug
        yaw = -6.0 * grab
        roll = -14.0 * grab + 5.0 * tug
        fan = 3.0 * tug
        rows.append((x, y, z, pitch, yaw, roll, fan))
    return rows

def schreibe(pfad, rows):
    with open(pfad, "w") as f:
        for r in rows:
            f.write(",".join("%.5f" % v for v in r) + "\n")

if __name__ == "__main__":
    ziel = sys.argv[1]
    os.makedirs(ziel, exist_ok=True)
    schreibe(os.path.join(ziel, "gewehr.csv"), gewehr())
    schreibe(os.path.join(ziel, "messer.csv"), messer())
