#!/usr/bin/env python3
"""Prüft die Platzierung einer Waffe in der Ich-Sicht an Spielfotos (Regeln: docs/design/art-bible.md,
Abschnitt "Waffen in der Ich-Sicht: Richtlinien für die Platzierung", Issue #1067).

Nur Standardbibliothek (PNG lesen über tools/png_schlank.py). Gemessen wird am Bild, nicht an der
Projektion wie in den Core-Tests (AxeInFistTests, FirstPersonReachTests); Abweichungen stehen im
Art-Bible-Abschnitt.

Fotos entstehen mit den Szenen rest-* (Core/Photos/WeaponRestScenes.cs):
    dotnet run --project src/SilverAndAsh.Game -- --photo rest-axe --out <neuer leerer Ordner>

Die Waffe wird aus dem Bild herausgeschnitten: Pixel, die sich weder vom Foto der Szene rest-world
(nur Welt, keine Hände) noch vom Referenzfoto unterscheiden, gehören nicht zur Waffe. Das Referenzfoto zeigt
dieselbe Hand in derselben Lage ohne die Waffe (Szenen rest-sleeve-*, Nahkampfwaffen; Issue #1077): Es hängt
von keiner anderen Waffe ab, ändert sich also nur, wenn sich Ärmel oder Lage dieser einen Waffe ändern.
Bei den Fernwaffen ist das Referenzfoto noch das einer anderen Waffe (siehe Tabelle ALLE).

Einzelnes Foto:
    python tools/waffenhaltung_pruefen.py --welt A/rest-world.png --foto B/rest-axe.png --referenz C/rest-sleeve-axe.png
Alle neun Waffen aus einem Ordner mit den Fotos der rest-*-Szenen:
    python tools/waffenhaltung_pruefen.py --ordner D

Ausgabe je Regel: Messwert, Grenze, bestanden, VERLETZT oder "nicht belegt - Urteil offen" oder "gilt nicht (Festlegung der Leitung nach Urteil 2026-12-09)" (Regel 4 bei der Klasse mittig). Jede Waffe hat eine
Halteklasse (Tabelle ALLE, bei Einzelfotos --klasse); eine Regel gilt nur für die Klassen in BELEGT, also dort,
wo ein Urteil des Menschen vorliegt. Für andere Klassen steht der Messwert da, zählt aber nicht als Verletzung.
Exit-Code 1 bei jeder Verletzung, 2 bei falscher Bedienung (auch fehlende, defekte oder nicht 854 x 480 große Bilder). Klassen und Geltung sind vorläufig bis zum Urteil
des Menschen im Spieltest.
"""
import argparse
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import png_schlank  # noqa: E402

TOLERANZ = 6  # größter Kanalunterschied, bis zu dem zwei Pixel als gleich gelten
BILD_BREITE, BILD_HOEHE = 854, 480  # Größe der Fotos (--photo ohne -screen); darauf beziehen sich die Pixel-Grenzen

# Halteklassen (vorläufig bis zum Urteil des Menschen im Spieltest), benannt nach den Fotos der Ruhehaltung:
#   aufrecht: Nahkampfwaffe links, Stiel steht aufrecht in der Faust (Jägeraxt); nur hier liegen Urteile des Menschen vor
#   schraeg:  Nahkampfwaffe links, schräg nach oben zur Bildmitte geführt (Silberklinge, Keule, Peitsche)
#   seitlich: Fernwaffe rechts, waagerecht an der rechten Seite geführt (Pistole, Gewehr, Donnerbüchse, Wurfmesser)
#   mittig:   Fernwaffe rechts, quer vor dem Körper angelegt und über die Bildmitte reichend (Pflockarmbrust)
KLASSEN = ("aufrecht", "schraeg", "seitlich", "mittig")

# Regel -> Klassen, für die ein Urteil des Menschen vorliegt. Für alle anderen Klassen steht die Regel auf
# "nicht belegt - Urteil offen": Der Messwert wird ausgegeben, zählt aber nicht als Verletzung.
BELEGT = {1: ("aufrecht",), 2: ("aufrecht",), 3: ("aufrecht",), 4: ("aufrecht",), 5: ("aufrecht",)}

# Regel -> Klassen, für die die Regel nicht gilt. Das ist eine Festlegung der Leitung, abgeleitet aus dem Urteil des
# Menschen vom 2026-12-09 (die quer über der Bildmitte angelegte Armbrust: "Passt so"); der Mensch hat nur diese
# Waffe beurteilt, nicht die Klasse. Der Messwert steht da, zählt nie als Verletzung.
GILT_NICHT = {4: ("mittig",)}

# Name, Szene, Referenzszene, Halteklasse. Linke Hand = Nahkampfwaffe, rechte Hand = Fernkampfwaffe.
# Referenz = Foto derselben Hand in derselben Lage ohne die Waffe (Nahkampf: rest-sleeve-*, Issue #1077). Bei den
# Fernwaffen ist es noch das Foto einer anderen Waffe in derselben Hand; eine Fernwaffe misst sich dadurch an
# einem Foto, das sich mit jener Waffe ändern kann.
ALLE = [
    ("SilverBlade", "rest-blade-pistol", "rest-sleeve-blade", "schraeg"),
    ("Club", "rest-club", "rest-sleeve-club", "schraeg"),
    ("HuntersAxe", "rest-axe", "rest-sleeve-axe", "aufrecht"),
    ("Whip", "rest-whip", "rest-sleeve-whip", "schraeg"),
    ("Pistol", "rest-blade-pistol", "rest-rifle", "seitlich"),
    ("Rifle", "rest-rifle", "rest-blade-pistol", "seitlich"),
    ("Blunderbuss", "rest-blunderbuss", "rest-blade-pistol", "seitlich"),
    ("StakeCrossbow", "rest-crossbow", "rest-blade-pistol", "mittig"),
    ("ThrowingKnives", "rest-knives", "rest-blade-pistol", "seitlich"),
]


# Waffe -> eigene Grenzen, wo der Mensch eine Ruhehaltung abgenommen hat, die die allgemeine Grenze verletzt. Sie gelten
# nur für den genannten Namen (--ordner oder --name), alle anderen Waffen messen sich weiter an den allgemeinen Grenzen.
#   Jagdaxt mit Faust (#1064, abgenommen; ins Spiel mit #1541): Oberkante gemessen bei y=115, Achse +6,4 Grad. Die Grenzen
#   liegen knapp dahinter, damit eine spätere Änderung weiter auffällt.
ABGENOMMEN = {
    "HuntersAxe": {"max_oben": 125.0, "achse_bis": 10.0},
}


class BildFehler(Exception):
    """Ein Foto ist unbrauchbar (kein PNG, defekt oder falsche Größe); das ist ein Bedienfehler, Exit 2."""


def lade(pfad):
    """Liest ein PNG als (Breite, Höhe, flache Liste von (r, g, b)). Die Pixel-Grenzen der Regeln gelten für 854 x 480."""
    try:
        with open(pfad, "rb") as f:
            b, h, ft, roh, pal = png_schlank.lesen(f.read())
        px = png_schlank.als_rgba(b, h, ft, roh, pal)
    except Exception as e:  # kein PNG, abgeschnitten oder nicht lesbar: nie ein Traceback
        raise BildFehler(f"{pfad}: kein lesbares PNG ({type(e).__name__})") from e
    if (b, h) != (BILD_BREITE, BILD_HOEHE):
        raise BildFehler(f"{pfad}: Bild ist {b} x {h}, erwartet {BILD_BREITE} x {BILD_HOEHE} "
                         "(Foto ohne -screen und ohne HUD, siehe docs/foto-skript.md)")
    return b, h, [(p[0], p[1], p[2]) for p in px]


def gleich(a, b):
    return abs(a[0] - b[0]) <= TOLERANZ and abs(a[1] - b[1]) <= TOLERANZ and abs(a[2] - b[2]) <= TOLERANZ


def waffenpixel(welt, foto, referenz):
    """Indizes der Pixel, die weder der Welt noch dem Referenzfoto gleichen."""
    return [i for i, p in enumerate(foto) if not gleich(p, welt[i]) and not gleich(p, referenz[i])]


def messen(breite, hoehe, pixel):
    """Rohmesswerte der Waffenpixel. Das Fadenkreuz liegt in der Bildmitte."""
    if not pixel:
        return None
    mx, my = breite / 2, hoehe / 2
    xs = [i % breite for i in pixel]
    ys = [i // breite for i in pixel]
    abstand = min(math.hypot(x + 0.5 - mx, y + 0.5 - my) for x, y in zip(xs, ys))
    spalte = min(abs(x + 0.5 - mx) for x in xs)
    oben = min(ys)
    unten = max(ys)
    oberkante = sum(1 for y in ys if y == 0)  # Breite, mit der die Waffe am oberen Bildrand abgeschnitten ist
    unterste = [(x, y) for x, y in zip(xs, ys) if y >= unten - 9]
    oberste = [(x, y) for x, y in zip(xs, ys) if y <= oben + 9]
    bx = sum(p[0] for p in unterste) / len(unterste)
    by = sum(p[1] for p in unterste) / len(unterste)
    tx = sum(p[0] for p in oberste) / len(oberste)
    ty = sum(p[1] for p in oberste) / len(oberste)
    # Achse vom unteren zum oberen Ende, Winkel zur Senkrechten; positiv = Spitze neigt sich nach rechts.
    achse = math.degrees(math.atan2(tx - bx, by - ty))
    return {"abstand": abstand, "spalte": spalte, "oben": oben, "oberkante": oberkante, "achse": achse,
            "flaeche": 100.0 * len(pixel) / (breite * hoehe)}


def grenzen(name, g):
    """Die allgemeinen Grenzen, für eine Waffe mit abgenommener Haltung (ABGENOMMEN) mit deren eigenen."""
    eigene = ABGENOMMEN.get(name)
    return argparse.Namespace(**{**vars(g), **eigene}) if eigene else g


def regeln(m, g):
    """Liste (Nummer, Name, Messwert-Text, Grenze-Text, bestanden)."""
    return [
        (1, "nicht zum Fadenkreuz geneigt", f"{m['abstand']:.1f} px Abstand zur Mitte",
         f">= {g.min_fadenkreuz:g} px", m["abstand"] >= g.min_fadenkreuz),
        (2, "wie in der Faust gehalten (Stiel aufrecht)", f"Oberkante bei y={m['oben']}",
         f"y <= {g.max_oben:g}", m["oben"] <= g.max_oben),
        (3, "weit genug vorn (Oberkante nicht abgeschnitten)", f"{m['oberkante']} px am oberen Bildrand",
         f"<= {g.max_oberkante:g} px", m["oberkante"] <= g.max_oberkante),
        (4, "Bildmitte frei", f"{m['spalte']:.1f} px Abstand zur Mittelspalte",
         f">= {g.min_mitte:g} px", m["spalte"] >= g.min_mitte),
        (5, "Stiel in Linie zur Hand", f"Achse {m['achse']:+.1f} Grad",
         f"{g.achse_von:g} bis {g.achse_bis:g} Grad", g.achse_von <= m["achse"] <= g.achse_bis),
    ]


def pruefe(name, welt, foto, referenz, g):
    try:
        b, h, w = lade(welt)
        _, _, f = lade(foto)
        _, _, r = lade(referenz)
    except BildFehler as e:
        print(f"{name}: {e}", file=sys.stderr)
        return None
    m = messen(b, h, waffenpixel(w, f, r))
    if m is None:
        print(f"{name}: keine Waffenpixel gefunden (gleiches Foto wie Welt oder Referenz?)", file=sys.stderr)
        return None
    return m


def urteil(nr, klasse, ok):
    """'bestanden', 'VERLETZT' oder 'nicht belegt - Urteil offen' (Regel ohne Urteil des Menschen für die Klasse)."""
    if klasse in GILT_NICHT.get(nr, ()):
        return "gilt nicht (Festlegung der Leitung nach Urteil 2026-12-09)"
    if klasse not in BELEGT[nr]:
        return "nicht belegt - Urteil offen"
    return "bestanden" if ok else "VERLETZT"


def drucke(name, klasse, m, g):
    verletzt = 0
    print(f"{name} (Klasse {klasse}, Waffenfläche {m['flaeche']:.1f} % des Bildes)")
    for nr, text, wert, grenze, ok in regeln(m, grenzen(name, g)):
        ergebnis = urteil(nr, klasse, ok)
        if ergebnis == "VERLETZT":
            verletzt += 1
        print(f"  Regel {nr}  {text:50} {wert:38} Grenze {grenze:18} {ergebnis}")
    print("  Regel 6  Waffe ragt nicht in Wände: nicht am Bild messbar (Core-Test FirstPersonReachTests)")
    return verletzt


def main(argv=None):
    for strom in (sys.stdout, sys.stderr):
        if hasattr(strom, "reconfigure"):
            strom.reconfigure(encoding="utf-8")
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--ordner", help="Ordner mit den Fotos aller rest-*-Szenen (flach, *.png)")
    p.add_argument("--welt", help="Foto der Szene rest-world")
    p.add_argument("--foto", help="Foto der Waffe")
    p.add_argument("--referenz", help="Foto derselben Hand in derselben Lage ohne die Waffe (Szene rest-sleeve-*)")
    p.add_argument("--name", default="Waffe")
    p.add_argument("--klasse", choices=KLASSEN, default="aufrecht",
                   help="Halteklasse der Waffe beim Einzelfoto (Standard aufrecht); mit --ordner steht sie in der Tabelle ALLE")
    p.add_argument("--min-fadenkreuz", type=float, default=12.0, help="Regel 1: kleinster Abstand zur Mitte in px")
    p.add_argument("--max-oben", type=float, default=80.0, help="Regel 2: größte y der Waffen-Oberkante in px")
    p.add_argument("--max-oberkante", type=float, default=120.0, help="Regel 3: größte Breite am oberen Rand in px")
    p.add_argument("--min-mitte", type=float, default=15.0, help="Regel 4: kleinster Abstand zur Mittelspalte in px "
                   "(vorläufig, Festlegung der Leitung: Urteile tragen nur 0,5 px = E2 abgelehnt bis 15,5 px = F1 gelobt)")
    p.add_argument("--achse-von", type=float, default=-15.0, help="Regel 5: kleinste Achsneigung in Grad")
    p.add_argument("--achse-bis", type=float, default=0.0, help="Regel 5: größte Achsneigung in Grad")
    g = p.parse_args(argv)

    aufgaben = []
    if g.ordner:
        welt = os.path.join(g.ordner, "rest-world.png")
        for name, szene, ref, klasse in ALLE:
            aufgaben.append((name, klasse, welt, os.path.join(g.ordner, szene + ".png"),
                             os.path.join(g.ordner, ref + ".png")))
    elif g.welt and g.foto and g.referenz:
        aufgaben.append((g.name, g.klasse, g.welt, g.foto, g.referenz))
    else:
        p.print_usage(sys.stderr)
        print("Entweder --ordner oder alle drei von --welt, --foto, --referenz angeben.", file=sys.stderr)
        return 2

    verletzt = 0
    for name, klasse, welt, foto, ref in aufgaben:
        for pfad in (welt, foto, ref):
            if not os.path.isfile(pfad):
                print(f"Datei fehlt: {pfad}", file=sys.stderr)
                return 2
        m = pruefe(name, welt, foto, ref, g)
        if m is None:
            return 2
        verletzt += drucke(name, klasse, m, g)
    print(f"{verletzt} Verletzung(en)")
    return 1 if verletzt else 0


if __name__ == "__main__":
    sys.exit(main())
