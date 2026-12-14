"""Boeiger Wind als nahtlose Schleife: eine gemeinsame Zeitreihe von Staerke-Faktoren fuer Funkenflug und Mantel (Issue #937, Runde 9s).

Die Kurve ist periodisch ueber die Schleifendauer T und hat den Mittelwert 1: Die Funken legen deshalb je Schleife denselben Weg zurueck
wie bei gleichmaessigem Wind (die Schleife bleibt nahtlos), fliegen in Boeen aber schneller und in Flauten langsamer. Der Mantel bekommt
dieselbe Reihe als `reihe` in tools/models/mantel_lib.szenario_eigen (Windstaerke = Grundstaerke * Faktor).

Parameter:
  schwankung  Schwankungsbreite um 1 (0 = gleichmaessig; 0,7 = Faktor etwa 0,3 .. 1,7)
  boeen       mittlere Boeen-Frequenz in Hz (ganzzahlig viele Boeen je Schleife werden daraus gerundet)
  seed        Zufall der Phasen und Gewichte (gleicher Seed = gleiche Kurve)
  boe_form    Schaerfe der Boeen: > 1 macht Boeen kurz und spitz, Flauten lang (Haut-Form), 1 = reine Sinusmischung
  min_faktor  kleinster Faktor (der Wind schlaeft nie ganz ein)

Runde 9t (Urteil des Menschen: "unterschiedlich steile Sinuskurven mit unterschiedlich hohen Spitzen", Richtung nicht immer gleich):
  art="boegen" baut die Staerke als Summe weicher Sinusboegen (je Bogen eigene Anstiegs- und Abfallzeit, eigene Spitzenhoehe) ueber einer
  langsamen Grundwelle; alles periodisch ueber T, ohne Plateaus. richtung() liefert dazu eine langsame periodische Schwankung der Richtung
  (gier = waagerecht, nick = senkrecht, in Grad). wind(T, n, **p) gibt beides zusammen; PARAMETER ist die Tabelle aller Schalter, die
  funkenflug.py und mantel_wind.py gleich verstehen (--wind-art, --boegen, --bogen-dauer, ...). diagramm() zeichnet die Kurve.

Nur numpy (laeuft in Blender-Python). Aufruf zum Ansehen:
  blender -b --python tools/steam/windkurve.py -- [--dauer 12] [--schwankung 0.7] [--boeen 0.25] [--seed 3] [--boe-form 1.6]
"""
import math
import random

import numpy as np

STANDARD = dict(schwankung=0.0, boeen=0.25, seed=3, boe_form=1.6, min_faktor=0.2)


def faktoren(T, n, schwankung=0.0, boeen=0.25, seed=3, boe_form=1.6, min_faktor=0.2):
    """n Faktoren gleichmaessig ueber [0, T) (periodisch), Mittelwert genau 1."""
    if schwankung <= 0:
        return np.ones(n)
    t = np.arange(n) / float(n)                                   # Anteil der Schleife
    rng = random.Random(int(seed))
    k0 = max(1, int(round(boeen * T)))                            # Boeen je Schleife
    g = np.zeros(n)
    for k in range(1, 2 * k0 + 3):
        w = math.exp(-((k - k0) / max(1.0, 0.6 * k0)) ** 2) * (0.6 + 0.8 * rng.random())
        g += w * np.sin(2 * math.pi * k * t + rng.uniform(0, 2 * math.pi))
    g = (g - g.min()) / max(1e-9, g.max() - g.min())             # 0 .. 1
    g = g ** boe_form                                             # spitze Boeen, lange Flauten
    g = 2 * (g - g.mean()) / max(1e-9, g.max() - g.min())        # um 0, Spannweite 2
    f = np.maximum(min_faktor, 1.0 + schwankung * g)
    return f / f.mean()


def zeitverzug(f):
    """Zurueckgelegter Weg als Anteil der Schleife fuer einen Faktor-Verlauf f (n Werte ueber [0, 1)): u(t) mit u(0)=0, u(1)=1.
    Gibt eine Funktion t_rel -> u zurueck (linear zwischen den Stuetzstellen, trapezfoermig integriert)."""
    n = len(f)
    ff = np.append(f, f[0])
    s = np.concatenate([[0.0], np.cumsum(0.5 * (ff[1:] + ff[:-1]))])
    s /= s[-1]
    xs = np.arange(n + 1) / float(n)
    return lambda tr: float(np.interp(tr % 1.0, xs, s)) + math.floor(tr)


def zeitverzug_offen(g):
    """Integral einer periodischen Reihe g mit Mittel 0 (n Werte ueber [0, 1)) als Funktion t_rel -> Wert; G(0) = G(1) = 0 (nahtlos)."""
    n = len(g)
    gg = np.append(g, g[0])
    s = np.concatenate([[0.0], np.cumsum(0.5 * (gg[1:] + gg[:-1]))]) / float(n)
    s -= np.arange(n + 1) / float(n) * s[-1]          # Rest des Mittels (Trapez) abziehen
    xs = np.arange(n + 1) / float(n)
    return lambda tr: float(np.interp(tr % 1.0, xs, s))


def faktor_bei(f, tr):
    """Faktor zur Zeit tr (Anteil der Schleife), periodisch linear."""
    n = len(f)
    x = (tr % 1.0) * n
    i = int(math.floor(x)) % n
    return float(f[i] * (1 - (x - math.floor(x))) + f[(i + 1) % n] * (x - math.floor(x)))


def aus_argumenten(a, T, n):
    """Faktoren aus einem Argument-Dict mit Schluesseln boe_schwankung, boe_hz, boe_seed, boe_form (fehlende = STANDARD)."""
    return faktoren(T, n, schwankung=float(a.get("boe_schwankung") or 0.0), boeen=float(a.get("boe_hz") or STANDARD["boeen"]),
                    seed=int(a.get("boe_seed") if a.get("boe_seed") is not None else STANDARD["seed"]),
                    boe_form=float(a.get("boe_form") or STANDARD["boe_form"]))



# --- Runde 9t: Sinusboegen und Richtung -----------------------------------------------------------------------------------
# Name -> (Typ, Vorgabe). Typ "paar" = zwei Zahlen "a,b". Dieselben Namen gelten als Schalter (--bogen-dauer) in funkenflug.py und
# mantel_wind.py; boe_* sind die Schalter der harmonischen Kurve aus Runde 9s (art="harmonisch").
PARAMETER = {
    "wind_art": (str, "harmonisch"),      # harmonisch (9s) oder boegen (9t)
    "boegen": (int, 5),                   # Boeen je Schleife
    "bogen_dauer": ("paar", (1.4, 4.6)),  # kuerzeste und laengste Boe (s): kurze Boeen haben steile Flanken
    "bogen_hoehe": ("paar", (0.35, 1.7)), # niedrigste und hoechste Spitze (ueber dem Grund, vor dem Normieren auf Mittel 1)
    "bogen_schief": (float, 0.3),         # Unterschied Anstieg/Abfall: 0 = symmetrisch, 0,3 = Anstieg 20 .. 80 % der Dauer
    "bogen_grund": (float, 0.45),         # Grundwind zwischen den Boeen (vor dem Normieren)
    "wellen": (float, 0.25),              # langsame Grundwelle (Perioden T und T/2), damit Flauten nicht flach liegen
    "gier_grad": (float, 0.0),            # waagerechte Richtungsschwankung (+- Grad; > 0 = Wind kommt etwas mehr auf die Kamera zu)
    "nick_grad": (float, 0.0),            # senkrechte Richtungsschwankung (+- Grad; > 0 = Wind steigt)
    "richtung_seed": (int, 11),
    "boe_schwankung": (float, 0.0), "boe_hz": (float, 0.25), "boe_seed": (int, 5), "boe_form": (float, 1.6),
}


def _wahl(rng, lo, hi, n):
    """n Werte gleichmaessig zwischen lo und hi, leicht verwackelt und gemischt (so sind sicher hohe und niedrige, lange und kurze dabei)."""
    if n == 1:
        return [0.5 * (lo + hi)]
    st = (hi - lo) / (n - 1)
    v = [lo + i * st + rng.uniform(-0.25, 0.25) * st for i in range(n)]
    v = [min(hi, max(lo, x)) for x in v]
    rng.shuffle(v)
    return v


def boegen(T, n, boegen=5, bogen_dauer=(1.4, 4.6), bogen_hoehe=(0.35, 1.7), bogen_schief=0.3, bogen_grund=0.45, wellen=0.25, seed=5,
           min_faktor=0.15, mit_teilen=False, flanke_min=0.45):
    """Staerke-Faktoren (n Werte ueber [0, T), Mittel 1) als Summe weicher Sinusboegen. Ein Bogen steigt mit einer halben Kosinuswelle
    in r Sekunden auf seine Spitze h und faellt in f Sekunden wieder ab (r + f = Dauer); Anfang und Ende sind waagerecht, die Summe ist
    also ueberall glatt. Abstaende periodisch gerechnet: die Schleife ist nahtlos (auch in der Steigung)."""
    rng = random.Random(int(seed))
    t = np.arange(n) * T / float(n)
    dauer = _wahl(rng, bogen_dauer[0], bogen_dauer[1], boegen)
    hoehe = _wahl(rng, bogen_hoehe[0], bogen_hoehe[1], boegen)
    start = rng.uniform(0, T)
    teile = []
    roh = np.full(n, float(bogen_grund))
    p1, p2 = rng.uniform(0, 2 * math.pi), rng.uniform(0, 2 * math.pi)
    roh += wellen * (0.65 * np.sin(2 * math.pi * t / T + p1) + 0.35 * np.sin(4 * math.pi * t / T + p2))
    for i in range(boegen):
        c = (start + T * (i + rng.uniform(-0.22, 0.22)) / boegen) % T          # Spitze
        q = 0.5 + rng.uniform(-bogen_schief, bogen_schief)                     # Anteil Anstieg
        r = min(dauer[i] - flanke_min, max(flanke_min, dauer[i] * q))
        f = dauer[i] - r
        d = (t - c + T / 2) % T - T / 2                                        # periodischer Abstand zur Spitze
        b = np.where((d >= -r) & (d <= 0), 0.5 * (1 + np.cos(math.pi * d / r)), 0.0)
        b = np.where((d > 0) & (d <= f), 0.5 * (1 + np.cos(math.pi * d / f)), b)
        roh += hoehe[i] * b
        teile.append(dict(spitze_s=round(c, 2), anstieg_s=round(r, 2), abfall_s=round(f, 2), hoehe=round(hoehe[i], 2)))
    fak = np.maximum(min_faktor, roh)
    fak = fak / fak.mean()
    return (fak, sorted(teile, key=lambda x: x["spitze_s"])) if mit_teilen else fak


def richtung(T, n, gier_grad=0.0, nick_grad=0.0, seed=11):
    """Langsame periodische Richtungsschwankung: (gier, nick) in Grad je Wert, Perioden T, T/2, T/3 mit eigenen Phasen und Gewichten,
    auf +-gier_grad bzw. +-nick_grad normiert."""
    rng = random.Random(int(seed))
    t = np.arange(n) / float(n)
    out = []
    for amp in (gier_grad, nick_grad):
        g = np.zeros(n)
        for k, w in ((1, 1.0), (2, 0.55), (3, 0.3)):
            g += w * (0.7 + 0.6 * rng.random()) * np.sin(2 * math.pi * k * t + rng.uniform(0, 2 * math.pi))
        out.append(amp * g / max(1e-9, np.abs(g).max()))
    return out[0], out[1]


def parameter(d):
    """Vollstaendiges Parameter-Dict aus d (fehlende Schluessel = Vorgabe; Texte werden nach PARAMETER umgewandelt)."""
    p = {}
    for k, (typ, vor) in PARAMETER.items():
        v = d.get(k)
        if v is None:
            p[k] = vor
        elif typ == "paar":
            p[k] = tuple(float(x) for x in v.split(",")) if isinstance(v, str) else tuple(v)
        else:
            p[k] = typ(v)
    return p


def wind(T, n, d):
    """Staerke-Faktoren und Richtung je Wert (n Werte ueber [0, T)) aus einem Parameter-Dict: dict(f, gier, nick, teile)."""
    p = parameter(d)
    teile = []
    if p["wind_art"] == "boegen":
        f, teile = boegen(T, n, p["boegen"], p["bogen_dauer"], p["bogen_hoehe"], p["bogen_schief"], p["bogen_grund"], p["wellen"],
                          p["boe_seed"], mit_teilen=True)
    else:
        f = faktoren(T, n, p["boe_schwankung"], p["boe_hz"], p["boe_seed"], p["boe_form"])
    gier, nick = richtung(T, n, p["gier_grad"], p["nick_grad"], p["richtung_seed"])
    return dict(f=f, gier=gier, nick=nick, teile=teile, param=p)


def aktiv(d):
    p = parameter(d)
    return p["wind_art"] == "boegen" or p["boe_schwankung"] > 0 or p["gier_grad"] > 0 or p["nick_grad"] > 0


def argparse_schalter(ap):
    """Alle PARAMETER als --schalter an einen argparse-Parser haengen (Vorgabe None = Tabellenwert)."""
    for k in PARAMETER:
        ap.add_argument("--" + k.replace("_", "-"), default=None)


# --- Diagramm (nur numpy) -------------------------------------------------------------------------------------------------
_ZIFFERN = {"0": "111101101101111", "1": "010110010010111", "2": "111001111100111", "3": "111001111001111", "4": "101101111001001",
            "5": "111100111001111", "6": "111100111101111", "7": "111001001001001", "8": "111101111101111", "9": "111101111001111",
            ".": "000000000000010", "s": "000011100001110", "x": "000101010101000", "-": "000000111000000", "+": "000010111010000"}


def _text(img, x, y, txt, farbe, g=3):
    for ch in txt:
        m = _ZIFFERN.get(ch)
        if m:
            for k, bit in enumerate(m):
                if bit == "1":
                    yy, xx = y + (k // 3) * g, x + (k % 3) * g
                    if xx + g > 0 and yy + g > 0:
                        img[max(0, yy):yy + g, max(0, xx):xx + g] = farbe
        x += 4 * g


def _linie(img, xs, ys, farbe, dicke):
    """Polylinie (Punkte in Bildpunkten) mit runden Enden, durch dichte Abtastung."""
    H, W = img.shape[:2]
    for i in range(len(xs) - 1):
        L = max(1, int(math.hypot(xs[i + 1] - xs[i], ys[i + 1] - ys[i]) * 2))
        for s in np.linspace(0, 1, L, endpoint=False):
            x, y = xs[i] + s * (xs[i + 1] - xs[i]), ys[i] + s * (ys[i + 1] - ys[i])
            x0, x1, y0, y1 = int(x - dicke), int(x + dicke) + 1, int(y - dicke), int(y + dicke) + 1
            if x1 > 0 and y1 > 0:
                img[max(0, y0):min(H, y1), max(0, x0):min(W, x1)] = farbe


def diagramm(w, T, breite, hoehe, x_von_t=None, marken=(), f_max=None):
    """Bild (hoehe, breite, 3; 0..255) der Windkurve: Staerke-Faktor (orange, dick; Linien bei 0, 1 und 2), Richtung gier (blaugrau) und
    nick (gruen) duenn um die Mitte (+-20 Grad = halbe Hoehe), senkrechte Striche bei den Zeitpunkten marken (s) mit Beschriftung.
    x_von_t: Bildpunkt fuer eine Zeit (Vorgabe: 0 .. T ueber die ganze Breite); die Kurve wird periodisch gezeichnet."""
    img = np.full((hoehe, breite, 3), 22.0, np.float32)
    if x_von_t is None:
        x_von_t = lambda t: t / T * (breite - 1)
    rand_o, rand_u = 14, 26
    hh = hoehe - rand_o - rand_u
    f = w["f"]
    fm = f_max or max(2.2, float(f.max()) * 1.08)
    y_f = lambda v: rand_o + hh * (1 - v / fm)
    for v, c in ((0, 70), (1, 95), (2, 70)):
        if v <= fm:
            img[int(y_f(v)), :] = (c, c, c)
            _text(img, 4, int(y_f(v)) - 17 if v else int(y_f(v)) - 17, "%dx" % v, (150, 150, 150), 3)
    # Zeitbereich der Breite (periodisch)
    ts = np.linspace(-T, 2 * T, 3 * len(f) * 4)
    xs = np.array([x_von_t(t) for t in ts])
    sel = (xs >= -5) & (xs <= breite + 5)
    ts, xs = ts[sel], xs[sel]
    n = len(f)
    def bei(arr, t):
        x = (t / T % 1.0) * n
        i = int(x) % n
        return arr[i] * (1 - (x - int(x))) + arr[(i + 1) % n] * (x - int(x))
    for t in marken:
        x = int(round(x_von_t(t)))
        if 0 <= x < breite:
            img[rand_o:hoehe - rand_u + 4, max(0, x - 1):x + 1] = (120, 30, 30)
            _text(img, max(2, min(breite - 30, x - 10)), hoehe - rand_u + 8, ("%g" % t) + "s", (190, 190, 190), 3)
    mitte = rand_o + hh / 2
    for arr, farbe in ((w["nick"], (90, 170, 110)), (w["gier"], (120, 140, 190))):
        if np.abs(arr).max() > 0:
            _linie(img, xs, [mitte - bei(arr, t) / 20.0 * hh / 2 for t in ts], farbe, 1)
    _linie(img, xs, [y_f(bei(f, t)) for t in ts], (255, 140, 50), 2)
    return img


def png_schreiben(pfad, img):
    """img (h, w, 3) 0..255 als PNG (nur zlib)."""
    import struct
    import zlib
    a8 = np.clip(np.rint(img), 0, 255).astype(np.uint8)
    h, w, _ = a8.shape
    roh = b"".join(b"\x00" + a8[y].tobytes() for y in range(h))
    def chunk(t, d):
        c = struct.pack(">I", len(d)) + t + d
        return c + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)
    with open(pfad, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) + chunk(b"IDAT", zlib.compress(roh, 6))
                 + chunk(b"IEND", b""))


if __name__ == "__main__":
    # Ansehen:  python tools/steam/windkurve.py --wind-art boegen --gier-grad 15 [--dauer 12] [--png kurve.png --breite 1600 --hoehe 360]
    # (ohne --wind-art: harmonische Kurve von 9s mit --boe-schwankung usw.)
    import json
    import sys
    arg = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else sys.argv[1:]
    o = {}
    for i in range(0, len(arg), 2):
        o[arg[i].lstrip("-").replace("-", "_")] = arg[i + 1]
    T = float(o.pop("dauer", 12))
    png, br, ho = o.pop("png", None), int(o.pop("breite", 1600)), int(o.pop("hoehe", 360))
    w = wind(T, int(T * 20), o)
    f = w["f"]
    print("WINDKURVE min %.2f max %.2f mittel %.3f  gier +-%.1f  nick +-%.1f" % (f.min(), f.max(), f.mean(), np.abs(w["gier"]).max(),
          np.abs(w["nick"]).max()))
    for b in w["teile"]:
        print("WINDKURVE Bogen", json.dumps(b))
    for i in range(0, len(f), 10):
        print("WINDKURVE %5.1f s  %4.2f  gier %+5.1f  nick %+5.1f  %s" % (i / 20.0, f[i], w["gier"][i], w["nick"][i], "#" * int(round(f[i] * 20))))
    if png:
        png_schreiben(png, diagramm(w, T, br, ho, marken=range(int(T))))
        print("WINDKURVE PNG", png)
