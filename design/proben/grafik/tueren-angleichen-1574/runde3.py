"""Vier Blaetter der Runde 3 (#1574) und die Ansichten der Probe.

  blender --background --python-exit-code 1 --python runde3.py -- <heute> <A> <B> <Zielordner> [Blatt,...]

heute, A, B: Modellordner mit allen sechs Tueren und den Rahmen _a; in A und B ist door_frame_locked_a der neue Rahmen."""
import os
import sys

import numpy as np

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HIER)
sys.path.insert(0, os.path.abspath(os.path.join(HIER, "..", "..", "..", "..", "tools")))
sys.path.insert(1, os.path.join(HIER, "..", "tueren-1574"))
import bilder as B  # noqa: E402
import comiclook  # noqa: E402
import raumbild as R  # noqa: E402
import blatt  # noqa: E402

HEUTE, MA, MB, ZIEL = (os.path.abspath(p) for p in sys.argv[sys.argv.index("--") + 1:][:4])
NAMEN = {"holz": "Holztür", "haendler": "Händlertür", "beute": "Beuteraumtür", "eisen": "Eisentür", "gitter": "Gittertür", "boss": "Bosstor"}
GRAU, HELL = (175, 170, 178), (235, 235, 235)


def leer(h, b):
    return np.full((h, b, 3), B.FLACH_BG, float)


def ab(name, b):
    R.speichern(os.path.join(ZIEL, name + ".png"), np.clip(b, 0, 255).astype(np.uint8))
    print(name, b.shape, flush=True)


def tx(b, s, x, y, g=22, farbe=HELL, fett=False):
    blatt.text(b, s, x, y, g, farbe, fett)


def vorn(t, ordner, rahmen=None, ppm=192, breit=2.0, hoch=3.5, richtung=(0, 0, 1), mitte=None):
    """rahmen: (Ordner, Datei); ohne Angabe der Rahmen aus der Tabelle."""
    s = R.Szene()
    B.tuer(s, t, B.NEU, ordner, mit_rahmen=rahmen is None)
    if rahmen:
        B.stellen(s, os.path.join(rahmen[0], rahmen[1] + ".glb"))
    return B.ortho(s, breit, hoch, ppm, mitte or (0, hoch / 2, 0), richtung)


def eins():
    b = leer(1560, 6 * 400 + 60)
    tx(b, "Weniger Comic-Look: bisher, A (mild) und B (deutlich). Gleiches Licht, gleicher Maßstab, gleiche Farben", 20, 12, 30, fett=True)
    x = 20
    for t, ausschnitt in (("holz", (-0.62, 1.72, 0.02)), ("eisen", (-0.72, 2.48, -0.08))):
        for o, wort in ((HEUTE, "bisher"), (MA, "A, mild"), (MB, "B, deutlich")):
            w = comiclook.werte(o, t)
            tx(b, "%s, %s" % (NAMEN[t], wort), x, 62, 26, fett=True)
            tx(b, "schwarz %.0f %%, harte Sprünge %.0f %%" % (w[0], w[1]), x, 98, 20, GRAU)
            tx(b, "Zwischentöne %.0f %%, glatt %.0f %%" % (w[2], w[3]), x, 124, 20, GRAU)
            blatt.blit(b, vorn(t, o, (MB, B.N)), x, 160)
            nah = vorn(t, o, (MB, B.N), ppm=64 * 7, breit=0.857, hoch=1.5, mitte=((ausschnitt[0] + ausschnitt[2]) / 2, ausschnitt[1], 0))
            blatt.blit(b, nah, x, 850)
            x += 400
        x += 20
    ab("1-heute-a-b", b)


def zwei():
    p, unten = 150, 5.6
    hoehe = int(unten * p)
    b = leer(2 * hoehe + 210, 5 * (2 * p + 16) + int(3.2 * p) + 40)
    tx(b, "Alle sechs Türen, gleicher Maßstab, gleiches Licht. Oben bisher, unten neu (Stärke B)", 20, 12, 30, fett=True)
    for j, o in enumerate((HEUTE, MB)):
        x, y = 20, 60 + (j + 1) * (hoehe + 60)
        for t in NAMEN:
            boss = t == "boss"
            k = vorn(t, o, ppm=p, breit=3.2 if boss else 2.0, hoch=unten if boss else 3.5)
            blatt.blit(b, k, x, y - k.shape[0])
            tx(b, "%s %s" % (NAMEN[t], ("bisher", "neu")[j]), x, y - k.shape[0] - (32 if not boss else 30), 22, fett=j == 1)
            x += k.shape[1] + 16
        tx(b, "Dieselben Türen aus 5 m im Nebel, Nachbau des Spielbilds" + (" (Eisen und Gitter noch im bisherigen Rahmen)" if j == 0 else ""),
           20, y - hoehe - 4, 20, GRAU)
        for i, t in enumerate(list(NAMEN)[:5]):
            s = B.Szene()
            s.tuerwand([0], -1, 1, vorn=6)
            B.stelle_mitte(s, t, B.NEU, o, 0)
            blatt.blit(b, s.bild((1.0, 1.6, 7.0), (1.0, 1.6, 1.0))[116:356, 427 - 150:427 + 150], 20 + i * (2 * p + 16), y - hoehe + 26)
    ab("2-alle-sechs", b)


def innen(t, grad, auge=(1.5, 1.6, -4.0), ziel=(1.0, 1.7, 1.0), rahmen=B.L, w=430, h=480):
    """Blick aus dem Raum hinter der Tuer (-z) zurueck."""
    s = B.Szene()
    s.tuerwand([0], -1, 1, hinten=5)
    d, _, achse = B.NEU[t]
    B.stellen(s, os.path.join(MB, d + ".glb"), (1, 0, 1), grad, 1.0 if grad else 0.0, achse, ohne=("lock",))
    B.stellen(s, os.path.join(MB, rahmen + ".glb"), (1, 0, 1))
    return s.bild(auge, ziel, w, h)


def drei():
    b = leer(1330, 5 * 400 + 40)
    tx(b, "Eisen- und Gittertür im Steinrahmen der Holztür", 20, 12, 30, fett=True)
    tx(b, "Von vorn (Seite des Spielers): derselbe Rahmen wie bei der Holztür", 20, 56, 24, GRAU)
    for i, (t, o, r, wort) in enumerate((("holz", MB, None, "Holztür (abgenommener Rahmen)"), ("eisen", MB, None, "Eisentür, neu"), ("gitter", MB, None, "Gittertür, neu"),
                                         ("eisen", HEUTE, None, "Eisentür, bisher"), ("gitter", HEUTE, None, "Gittertür, bisher"))):
        x = 20 + i * 400
        tx(b, wort, x, 92, 22, fett=0 < i < 3, farbe=HELL if i < 3 else GRAU)
        blatt.blit(b, vorn(t, o, r, ppm=190), x, 124)
    tx(b, "Von hinten (aus dem Raum dahinter): Der Bogen auf der Raumseite fehlt, die Nische ist offen. Ohne diesen Eingriff stößt das Blatt oben an",
       20, 806, 24, GRAU)
    for i, (t, g, r, wort) in enumerate((("holz", 0, B.N, "Holztür, zum Vergleich"), ("eisen", 0, B.L, "Eisentür, zu"), ("eisen", -80, B.L, "Eisentür, offen"),
                                         ("gitter", 0, B.L, "Gittertür, zu"), ("gitter", -85, B.L, "Gittertür, offen"))):
        x = 20 + i * 400
        tx(b, wort, x, 842, 22, fett=i > 0)
        blatt.blit(b, innen(t, g, rahmen=r, w=384, h=440), x, 874)
    ab("3-rahmen", b)


def vier():
    b = leer(3 * 530 + 90, 4 * 394 + 356)
    tx(b, "Öffnen: zu, ein Drittel, zwei Drittel, ganz offen. Rechts der Schnitt von oben (hell = zu, golden = offen, unten steht der Spieler)", 20, 12, 24, fett=True)
    y = 100
    for t, g, wort in (("eisen", 80, "Eisentür bis 80°, vom Spieler weg: kein Anstoß"), ("gitter", 85, "Gittertür bis 85°, vom Spieler weg: kein Anstoß")):
        tx(b, wort, 20, y - 38, 24, GRAU)
        for i, grad in enumerate((0, -g / 3, -2 * g / 3, -g)):
            s = B.Szene()
            s.tuerwand([0], -1, 1)
            B.stelle_mitte(s, t, B.NEU, MB, grad)
            blatt.blit(b, s.bild((1.35, 1.6, 4.0), (1.0, 1.5, 1.0), 384, 480), 20 + i * 394, y)
        blatt.blit(b, B.plan(MB, t, 3.0 if t == "eisen" else 1.68, g)[:480], 20 + 4 * 394, y)
        y += 530
    tx(b, "Warum der Eingriff nötig ist: Schnitt von oben in 3,2 m Höhe, Eisentür bei 27°, 53° und 80°. Rot = Blatt steckt im Stein", 20, y - 38, 24, GRAU)
    for i, (r, wort) in enumerate(((B.N, "Rahmen der Holztür unverändert: stößt ab 54° an"), (B.L, "hinten offene Nische: frei"))):
        tx(b, wort, 20 + i * 640, y + 4, 22, fett=True)
        blatt.blit(b, schnitt(r)[95:], 20 + i * 640, y + 40)
    ab("4-oeffnen", b[:y + 400])


def schnitt(rahmen, hoehe=3.2, ppm=300):
    """Steinflaeche in dieser Hoehe (grau) und das Blatt der Eisentuer; Ueberdeckung rot. Innen gefuellt ueber die Paritaet."""
    H, W = int(1.45 * ppm), int(2.0 * ppm)

    def fuellen(modelle):
        M = np.zeros((H, W), bool)
        kanten = []
        for p, *_ in modelle:
            d = p[:, 1] - hoehe
            q = [(p[i] + (p[(i + 1) % 3] - p[i]) * d[i] / (d[i] - d[(i + 1) % 3]))[[0, 2]] for i in range(3) if d[i] * d[(i + 1) % 3] < 0]
            if len(q) == 2:
                kanten.append(q)
        X = (np.arange(W) + 0.5) / ppm - 1.0
        for i in range(H):
            z = (i + 0.5) / ppm - 1.35 + 1e-5
            for a, c in kanten:
                if (a[1] > z) != (c[1] > z):
                    M[i] ^= X > a[0] + (c[0] - a[0]) * (z - a[1]) / (c[1] - a[1])
        return M

    def szene(*a, **kw):
        s = R.Szene()
        B.stellen(s, *a, **kw)
        return s.modelle
    stein = np.zeros((H, W), bool)
    import messen
    for T, tri, _ in messen.laden(os.path.join(MB, rahmen + ".glb")).values():
        stein |= fuellen([(p,) for p in tri + T])
    b = np.full((H, W, 3), B.FLACH_BG, np.uint8)
    b[stein] = (112, 96, 104)
    T, tri, _ = messen.laden(os.path.join(MB, "door_locked.glb"))["leaf"]
    for g, farbe in ((-27, (96, 92, 100)), (-53, (140, 132, 134)), (-80, (225, 175, 80))):
        # Baender und Klappe sind eigene Koerper im Blatt: nur die Tafel fuellen, sie hat in dieser Hoehe keine Beschlaege
        m = fuellen([(p,) for p in messen.gedreht(T, tri, g)])
        b[m] = farbe
        b[m & stein] = (235, 70, 50)
    return b


def probe():
    """Vier Ansichten je Tuer und die Spielaufloesung."""
    b = leer(6 * 470 + 60, 4 * 330 + 20)
    tx(b, "Vorn, Seite, hinten, schräg oben", 20, 10, 26, fett=True)
    for j, t in enumerate(NAMEN):
        g = 1.6 if t == "boss" else 1.0
        for i, (r, mr) in enumerate((((0, 0, 1), None), ((1, 0, 0.35), "ohne"), ((0, 0, -1), None), ((0.75, 0.75, 1), "ohne"))):
            s = R.Szene()
            B.tuer(s, t, B.NEU, MB, mit_rahmen=mr is None)
            blatt.blit(b, B.ortho(s, 2.5 * g, 3.6 * g, 128 / g, (0, 1.72 * g, 0), r), 10 + i * 330, 56 + j * 470)
    ab("runde3-vier-ansichten", b)
    b = leer(2 * 480 + 60, 3 * 854 + 40)
    for i, t in enumerate(("holz", "haendler", "beute", "eisen", "gitter")):
        s = B.Szene()
        s.tuerwand([0], -1, 1, vorn=6)
        B.stelle_mitte(s, t, B.NEU, MB, 0)
        blatt.blit(b, s.bild((1.0, 1.6, 6.0), (1.0, 1.6, 1.0)), 10 + (i % 3) * 864, 10 + (i // 3) * 490)
    ab("runde3-spielaufloesung", b)


os.makedirs(ZIEL, exist_ok=True)
WAS = sys.argv[-1].split(",") if len(sys.argv[sys.argv.index("--") + 1:]) > 4 else ["eins", "zwei", "drei", "vier", "probe"]
for name in WAS:
    globals()[name]()
