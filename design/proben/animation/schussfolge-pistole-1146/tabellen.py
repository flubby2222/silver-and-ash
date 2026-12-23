"""Tabellen der Bewegung zwischen zwei Pistolenschuessen (Issue #1146), eine Zeile je Tick der Wartezeit (42 Ticks = 0,7 s).

Spalten: twist (Grad, Drehung um die Unterarm-Achse, positiv = Oberseite zur Bildmitte), pitch (Grad, Muendung hoch),
pull (m, Zug zur Schulter entlang des Unterarms), y (m, hoch), x (m, rechts), hammer (0 = gespannt, 1 = abgeschlagen).
Zeile 0 ist der Schuss: alle Bewegungen 0, Hahn 1 (der Rueckstoss hat ihn dort ohnehin). Zeile 42 ist die Ruhe: alles 0.

Aufruf: python tabellen.py <Ausgabeordner>
"""
import os
import sys

TICKS = 42


def smooth(u):
    u = min(1.0, max(0.0, u))
    return u * u * (3 - 2 * u)


def pulse(t, a, b, c, d):
    """0 bis a, weich hoch bis b, 1 bis c, weich runter bis d."""
    if t <= a or t >= d:
        return 0.0
    if t < b:
        return smooth((t - a) / (b - a))
    return 1.0 if t <= c else 1.0 - smooth((t - c) / (d - c))


def snap(t, a, b):
    """Zug des Hahns: erst zaeh, dann schnell bis in die Rast (beschleunigt, harter Halt)."""
    u = min(1.0, max(0.0, (t - a) / (b - a)))
    return u ** 2.2


def stoss(t, start, hoch, ende):
    """Kurzer Ruck: in `hoch` Ticks da, bis `ende` wieder weg."""
    if t <= start or t >= ende:
        return 0.0
    if t < start + hoch:
        return smooth((t - start) / hoch)
    return 1.0 - smooth((t - start - hoch) / (ende - start - hoch))


def hahn(t):
    """Zwei Rasten wie beim Steinschloss: Halbhahn bei Tick 20, ganz gespannt bei Tick 28."""
    return 1.0 - 0.5 * snap(t, 16, 20) - 0.5 * snap(t, 24, 28)


def daumen(t):
    """A: Die Hand dreht die Pistole zum Daumen, zieht den Hahn in zwei Rasten und dreht zurueck."""
    hin = pulse(t, 7, 18, 29, 40)
    nach = stoss(t, 34, 4, 42)                       # kleines Ueberschwingen beim Zurueckdrehen
    halb, voll = stoss(t, 19, 2, 24), stoss(t, 27, 2, 33)
    return (13.0 * hin - 1.6 * nach,
            1.5 * halb + 3.0 * voll,
            0.004 * hin + 0.003 * halb + 0.006 * voll,
            -0.001 * hin,
            -0.003 * hin,
            hahn(t))


def still(t):
    """B: Die Hand bleibt, nur der Hahn geht in zwei Rasten zurueck; jede Rast gibt der Hand einen kurzen Ruck."""
    halb, voll = stoss(t, 19, 3, 26), stoss(t, 27, 3, 36)
    return (2.0 * halb - 0.5 * voll,
            1.2 * halb + 2.0 * voll,
            0.004 * halb + 0.007 * voll,
            -0.002 * voll,
            0.0,
            hahn(t))


def main():
    aus = sys.argv[1]
    os.makedirs(aus, exist_ok=True)
    for name, fn in (("a", daumen), ("b", still)):
        with open(os.path.join(aus, f"{name}.csv"), "w", newline="\n") as f:
            for tick in range(TICKS + 1):
                row = fn(tick)
                if tick in (0, TICKS):
                    row = (0.0, 0.0, 0.0, 0.0, 0.0, 1.0 if tick == 0 else 0.0)
                f.write(",".join(f"{v:.5f}" for v in row) + "\n")


if __name__ == "__main__":
    main()
