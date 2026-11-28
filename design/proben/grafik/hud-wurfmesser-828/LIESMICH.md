# Probestück: HUD-Zeichen der Wurfmesser (Issue #828)

**Nichts hiervon liegt im Spiel.** `assets/` und der Spielcode sind unverändert. Die Probe zeigt zwei Fassungen für
`icon_knives`, weil das jetzige Zeichen (Schmalseite des Modells, `tools/hud/hud_wurfmesser.py`) im HUD nur ein Strich
mit Farbpunkten ist.

## Die Fassungen

- **a – ein Messer von der Breitseite, schräg.** Ringknauf, umwickelter Griff, einschneidige Klinge mit Bauch
  (die Form des Messers aus dem Spiel), von links unten nach rechts oben.
- **b – Fächer aus drei Messern.** Das vordere Messer vollständig mit Ring und Griff, dahinter zwei Klingen
  im Winkel von 16 Grad, durch einen dunklen Spalt vom vorderen getrennt.

Beide sind einfarbig hell wie Klinge, Keule, Pistole, Gewehr und Donnerbüchse: dieselbe Zeichenfläche (58 x 36 im
doppelten Atlas), dieselben Farben, derselbe Verlauf, derselbe Schatten wie `icon_club`.

## Empfehlung: a

Das Spiel zeichnet das HUD im Fenster 854 x 480 in halber Größe, das Zeichen hat dort 29 x 18 Bildpunkte. In dieser
Größe ist a auf einen Blick ein Messer und durch die Schräglage vom Schwert (`icon_blade`, waagerecht mit Parierstange)
zu unterscheiden. b trägt die „drei Messer“ aus Hand und Beute, wird in 29 x 18 aber unruhig und kann als Feder
oder Flügel gelesen werden; erst in 1708 x 960 ist es eindeutig.

## Bilder

| Datei | Inhalt |
|---|---|
| `vergleich.png` | je Zeile jetzt / a / b: Spielfoto 854 gewählt, 854 in Ruhe, 1708 gewählt, Spielfoto vierfach |
| `alle-waffen-zeichen.png` | alle Waffen-Zeichen des Spiels und a, b: oben 1708, darunter 854 achtfach |
| `<fassung>-spiel-854x480.png` | ganzes Spielfoto (Szene `hud-knives`) mit dem Zeichen |
| `<fassung>-854-gewaehlt-4fach.png` | Waffenleiste aus dem Spielfoto, vierfach |
| `<fassung>-854-ruhe-4fach.png`, `<fassung>-1708-*.png` | zusammengesetzt, siehe unten |
| `zeichen/icon_knives_<fassung>[_active].png` | die Zeichen selbst, 58 x 36 |

**Echt und zusammengesetzt:** Echte Spielfotos sind nur die Bilder „854 gewählt“. Die Ansichten „in Ruhe“ und „1708“
sind aus dem Spielfoto ohne HUD und den Teilen des Atlas zusammengesetzt (ein Fenster 1708 x 960 passt nicht auf den
Bildschirm dieses Rechners, das Foto wird dann teils schwarz). Die Gegenprobe im Skript vergleicht die
zusammengesetzte Fläche des Zeichens mit dem Spielfoto: 18, 29 und 57 von 522 Bildpunkten weichen ab (jetzt, a, b).

## Erzeugen

```
blender --background --python design/proben/grafik/hud-wurfmesser-828/hud_wurfmesser_probe.py -- <Ordner> zeichen
(Spielfotos, siehe unten)
blender --background --python design/proben/grafik/hud-wurfmesser-828/hud_wurfmesser_probe.py -- <Ordner> blatt
```

`<Ordner>` ist ein Arbeitsordner außerhalb des Repositorys. Blender dient nur als Python mit numpy.

Spielfotos: `zeichen` legt je Fassung eine Kopie des Atlas nach `<Ordner>/atlas-<fassung>/hud_parts_x2.png`. Diese
Kopie kommt **nur im Ausgabeordner des Builds** (`src/SilverAndAsh.Game/bin/Debug/net*/assets/hud/`) an die Stelle des
Atlas, dann
`SilverAndAsh.Game.exe --photo hud-knives --out <leerer Ordner> --window 854x480`; `hud-knives-screen.png` wird zu
`<Ordner>/foto/<fassung>-854.png`, `hud-knives.png` (ohne HUD) zu `<Ordner>/foto/ohne-hud-854.png`. Danach den Atlas
im Ausgabeordner zurücksetzen.

## Schwächen

- Die dunklen Griffbänder werden in halber Größe zu zwei unregelmäßigen Punkten; ohne sie wäre der Griff ruhiger.
- Der dunkle Klingenrücken des Messers fehlt: dunkel auf dunklem Feld verschwände er.
- b ist in 854 x 480 an der Grenze der Lesbarkeit.
- Widerspruch, den die Leitung entscheiden muss: Das Issue verlangt ein einfarbiges Zeichen, die Art Bible sieht
  für Waffen-Zeichen gerenderte Modelle vor (Regel aus #393; Axt, Peitsche und Armbrust sind so gebaut).
- Für das Spiel fehlen noch der einfache Atlas und ein Erzeuger unter `tools/hud/`, der `hud_wurfmesser.py` ablöst.
