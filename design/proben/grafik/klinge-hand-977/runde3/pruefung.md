# Probestück #977, Runde 3: Degen-Griff mit dem Arm des Spiels

Erzeugt mit `blender --background --python probe.py -- film` (Haltungsrechnung in `pose.py`, Laden und Rendern in `szene.py`).

## Was sich gegenüber Runde 2 geändert hat
- **Originalteile.** `arm_cuff` und `arm_forearm` aus `blade_hand.glb` sind in Form, Größe und Textur unverändert; sie werden nur starr verschoben und gedreht (Dreiecke 576 inkl. Hand und 96). Klinge und Griff aus `blade_whole.glb` unverändert.
- **Handachse = Unterarmachse.** Manschettenachse und Hand liegen in einer Linie mit dem Unterarm (Spielführung `ForearmTurn` zur Schulter). Der Knick der Manschette ist weg, die Hand sitzt mittig im Mund.
- **Keine Verschiebung nach hinten.** Das Modell sitzt in der Spielhaltung (kein Versatz von 19 cm); der Arm-Rest liegt außerhalb des Bildes (0 Eckpunkte des Arm-Endes im Bild in allen 170 Zeilen).
- **Handgelenk neutral.** Achsenlage der Hand (64 Grad zur Griffachse, in der Ebene zur Schulter) per Suche so gewählt, dass der Stoß das Gelenk am wenigsten beugt. Gemessen über alle 170 Zeilen: seitlich höchstens 11,9 Grad, Beugung höchstens 10,1 Grad (Ruhe: 5,3 / 9,0).
- **Degen-Griff.** Vier Finger von unten um die Wicklung, Daumen gestreckt oben längs zur Parierstange (linke Hand, Daumen auf der Klingenseite).
- **Stoß A3** (`degen.csv`): gleicher Zeitverlauf, Kipp/Gier werden mit dem Stoßfortschritt verschoben, dazu Hand 10 cm höher und 4 cm weniger vor, damit die Spitze bei Tick 8 bei (427, 265) landet (25 px unter dem Fadenkreuz) und das Handgelenk nicht über 15 Grad kommt. Ohne diese Anpassung lag die Spitze bei 311 px und das Gelenk bei 19 Grad.

## Noch nicht gut
- Die Klinge ist im Spiel klein (30 cm): im Ruhebild nur etwa 130 px lang, Hand etwa halb so breit wie die Axtfaust. Größer geht nur mit einer anderen Ruhelage der Waffe (näher an der Kamera), nicht per Modell.
- Bei Tick 8 zeigt die Klinge fast zur Kamera und ist stark verkürzt; der Knauf füllt das Bild. Das ist die Folge eines Stoßes auf das Fadenkreuz, kein Modellfehler; ob das gefällt, ist Stilfrage.
- Die Handschuh-Rampe liegt im freien Atlasfeld (u 0..64, v 0..48); Farbzahl 39 gesamt (Art Bible prüfen). Fingerbild bei 854 x 480 nur grob lesbar.
- Spitze liegt weiter unten als „am Fadenkreuz“ (Wunsch: höchstens leicht darunter); bei kleinerer Verschiebung steigt der Gelenkwinkel.
