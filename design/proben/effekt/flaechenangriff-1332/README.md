# Flächenangriff des Gruftwächters (Issue #1332), Effekt-Probe

Drei Varianten des Bereichsangriffs: Laternenstab auf den Boden, nach der Ankündigung geht ein Lichtring nach außen. Spieler im Umkreis nehmen Schaden, andere Gegner werden geheilt (er selbst nicht). Alles entsteht per Skript: `python flaechenangriff.py` (Blender-Python mit NumPy, Laufzeit etwa 4 Minuten). Das Modell `modell/warden_r6.glb` ist der angenommene Wächter (nur Größenvorlage, ruhende Haltung; die Stampf-Bewegung gehört dem Animationsdesigner).

Gemeinsam: Umkreis 4 m, Ankündigung 72 Ticks (1,2 s), Ring läuft in 24 Ticks (0,4 s, 10 m/s) nach außen, Gesamtdauer 150 Ticks. Verbündeter im Ring bei 2,8 m (rechts), einer bei 6,0 m außerhalb (links, bleibt unberührt). Das Heilzeichen startet, wenn der Ring ihn erreicht (Tick 89), und dauert 54 Ticks (0,9 s). Farben: Messing der Laterne für Schaden, bleiches Salbeigrün bis Weiß (Haut/Knochen-Rampe) für Heilen. Kein Rot.

| | A Lichtring flach | B Fläche und Welle | C Speichenrad |
|---|---|---|---|
| Ankündigung | gestrichelte Linie am Rand, läuft im Uhrzeigersinn | Boden füllt sich von innen mit Raster | acht Speichen und Außenring |
| Auslösung | flaches Band auf dem Boden | 0,55 m hohe Lichtwand | 16 senkrechte Lichtlanzen wandern nach außen |
| Heilzeichen | 3 steigende Funken, Bodenring | 4 Funken in Wendel, Bodentönung | 2 steigende Kreuze |
| Mittlere Bodenhelligkeit im Kreis (Ruhe 57) | Ankündigung +9 %, Auslösung +49 % | +51 %, +109 % | +29 %, +51 % |
| Heilteil, Seitenlänge bei 7 m | 4 px | 4 px | 15 px |
| Wächter-Beine verdeckt (Bildzeilen, 40 über den Füßen, Tick 80) | 13 | 41 | 0 |

Messwerte vollständig in `messwerte.txt`. Der Wächter ist bei 5 m 193 px hoch (854x480).

## Dateien
`blatt_A/B/C.png`: Spielersicht 5 m, 9 Standbilder plus 2-fach-Nahsicht auf den Verbündeten. `clip_A/B/C.gif`: ein Durchlauf, alle 3 Ticks ein Bild. `innensicht_A/B/C.png`: Spieler 2,5 m vom Wächter, also mitten im Ring (Schadenslesung).

## Ehrliche Mängel
- Aus 5 m erreicht der Ring den Spieler nie; die Schadenslesung zeigt nur die Innensicht.
- B ist als Welle am deutlichsten, aber massiv und grell (+109 % Helligkeit), das Gegenteil von „subtiler“. Die Wand verdeckt Beine und Stab.
- A passt am besten zu „subtiler, ohne Glühen“, das Heilzeichen (4 px) ist aber schwach und in der Totalen kaum zu sehen. B hat dasselbe Problem (die Wendel wirkt wie ein Strich).
- C hat das lesbarste Heilzeichen (Kreuz, 15 px), aber die Lanzen sind klobig und der Ring als Fläche fehlt: man liest Speichen, keinen Kreis.
- Alle drei Verbündeten sind graue Kastenfiguren, keine echten Ghul-Modelle; die Heilfarbe gegen Haut-Grün ist daher nur grob geprüft.
- Wächter statisch, Licht der Laterne wird nur heller, nicht geworfen.

---

# Runde 2: Partikel (D, E, F)

Urteil des Menschen zu Runde 1, wörtlich: „Eine mischung aus A und C, aber ohne streifen auf dem boden.  Mit partikeln“.
**Auslegung der Leitung (kein Urteil):** Die acht Speichen aus C entfallen. Vom Kreis aus A bleibt die lesbare Grenze, von C bleiben die aufsteigenden Lichtlanzen und das Heilkreuz. Neu sind Partikel. Die drei Varianten unterscheiden sich nur darin, wo die Partikel sitzen. Zeiten, Szene, Wächter, Verbündete und Heilkreuz sind aus Runde 1 unverändert (Umkreis 4 m, Ankündigung 72 Ticks, Ring 24 Ticks). Skript: `python flaechenangriff_r2.py` (lädt `flaechenangriff.py` als Modul, Laufzeit etwa 5 Minuten).

| | D Partikel auf der Kreislinie | E Partikel an der Ringfront | F Partikel im Umkreis |
|---|---|---|---|
| Ankündigung | **nur Funken**, 64 Stellen am Rand, steigen 0,9 m auf, keine Linie | dünne gestrichelte Linie (6 cm) im Uhrzeigersinn, keine Partikel | **nur Bodenpunkte**, 32 am Rand, flackern reihum, keine Linie |
| Auslösung | 20 Lanzen wandern nach außen, die Randfunken schießen hoch | 20 Lanzen, dünne Frontlinie (6 cm), 48 Funken lösen sich von der Front | 20 Lanzen, danach fallen 56 Funken im ganzen Kreis |
| Heilzeichen | Kreuz | Kreuz | Kreuz und 10 Heilfunken, die vom Boden zum Verbündeten ziehen |
| Bodenhelligkeit im Kreis (Ruhe 56,6) | Ankündigung +5 %, Auslösung +18 % | +7 %, +26 % | +5 %, +18 % |
| Partikel gleichzeitig (höchstens) | 64 | 48 | 66 |
| Größter Partikel | 7 px (Kappe), in 4 bis 6 m Tiefe 7 px | 7 px, in 4 bis 6 m 5 px | 7 px, in 4 bis 6 m 7 px |
| Kleinster Partikel | 3 px | 3 px | 3 px |

Aus 5 m (Höhe des Wächters, 193 px) ist ein Partikel von 0,10 m rund 7 px breit, 0,06 m rund 4 px. Nahe Partikel (vorn, ab 1 m Abstand) sind auf 7 px gekappt, sonst wären sie 25 px groß. Die Lanzen sind schlanker als in C (5 cm statt 7 cm breit, höchstens 1 m hoch, nahe Lanzen nach Abstand gekappt) und sparen, solange der Ring unter 2,6 m ist, einen Kegel von ±0,55 rad zur Kamera aus; so bleiben Beine und Körper des Wächters frei (Tick 80, geänderte Bildzeilen über den Füßen: D 0, F 0, E 10 durch die Frontlinie und Funken). Messwerte: `messwerte_r2.txt`.

## Dateien
`blatt_D/E/F.png`: Spielersicht 5 m, 9 Standbilder und Nahsicht auf den Verbündeten. `clip_D/E/F.gif`: ein Durchlauf, alle 3 Ticks ein Bild. `innensicht_D/E/F.png`: **neu**, der Wächter steht seitlich 3,72 m vom Spieler, der Ring erreicht den Spieler bei Tick 94 (Mangel aus Runde 1 behoben); Bilder bei Tick 66, 82, 90, 94, 100, 112.

## Ehrliche Mängel
- **D:** Die Ankündigung ohne Linie liest sich als gestrichelte Punktreihe, nicht als Kreis. Die Funken sind klein (4 bis 7 px) und dunkel; der vordere Halbkreis liegt aus 5 m unterhalb des Bildes, nur der hintere Bogen ist zu sehen. Das Hochschießen am Ende ist kaum auffällig.
- **E:** Als einzige Variante mit Linie liest sich der Gefahrenbereich sicher. Ob die dünne Linie vom Menschen noch als „Streifen“ gemeint war, ist offen. Die Frontlinie ist 6 cm breit und gerastert, aber im Spieler-Nahbild als zusammenhängendes Band zu erkennen.
- **F:** Die Bodenpunkte sind die schwächste Ankündigung (am Rand 4 bis 5 px, keine Verbindung). Der Funkenregen ist hübsch, deckt aber gelegentlich den Verbündeten (kleine Teilchen vor der Figur). Die Heilfunken sind klein; der Zug zum Verbündeten ist im Clip, kaum im Standbild zu lesen.
- Die Lanzen bleiben der klobigste Teil, auch dünn (in der Innensicht bis 150 px hoch). Alle Verbündeten sind weiterhin graue Kastenfiguren, der Wächter steht statisch, und das Licht der Laterne wird nur heller, nicht geworfen.
- Die Kegelaussparung der Lanzen ist ein Eingriff gegen die Verdeckung: Im Spiel würde der Ring dort vorn kurz sichtbar „fehlen“.
- Die Partikelzahlen (48 bis 66 gleichzeitig) sind für „wenige, grobe Teilchen“ an der oberen Grenze; weniger Teilchen lesen sich aus 5 m nicht mehr als Kreis.

---

# Runde 3: zurueck zur Lichtwelle (G, H, I)

Urteil des Menschen zu Runde 2, woertlich: „Vllt. doch eher, wie das erste B, aber mit den genannten effekten. Der kreis zur markierung ist ok.“
**Auslegung der Leitung (kein Urteil):** Ausloesung wieder die nach aussen laufende Lichtwand aus B (0,55 m); „die genannten Effekte“ sind die Partikel, keine Streifen oder Speichen am Boden; die gestrichelte Kreislinie aus E bleibt als Ankuendigung. Gemildert werden die Maengel von B (zu grell, Wand verdeckt Beine und Stab, Heilzeichen kaum lesbar). Skript: `python flaechenangriff_r3.py` (laedt Runde 2 und 1 als Module, ca. 6 Minuten). Rahmenwerte unveraendert (Umkreis 4 m, Ankuendigung 72 Ticks, Welle 24 Ticks, Lampe wie D/E/F, Heilzeichen in allen dreien das Kreuz).

| | G nah an B | H G plus Bodentoenung und Funkenregen | I niedrige, durchscheinende Welle |
|---|---|---|---|
| Ankuendigung | gestrichelte Kreislinie (6 cm) | wie G, dazu Punktraster fuellt den Kreis von innen (jeder 4. Bildpunkt, keine Randlinie) | wie G |
| Welle | Lichtwand 0,55 m, 0,30 m dick, nur ueber dem Waechter im Schachbrett durchscheinend | wie G | 0,30 m hoch, 0,22 m dick, ueberall im Schachbrett |
| Partikel | 36 Funken loesen sich von der Front | G plus 40 Funken fallen im Kreis nach der Welle | G plus 10 Heilfunken zum Verbuendeten |
| Heilzeichen | Kreuz | Kreuz | Kreuz und Heilfunken |
| Bodenhelligkeit im Kreis (Ruhe 56,6) | Ankuendigung +7 %, Ausloesung +78 % | +27 %, +78 % | +7 %, +31 % |
| Waechter-Silhouette veraendert (10717 px) | Spitze 6 % (Tick 78), Tick 80: 5 % | 6 %, 5 % | 2 % (Tick 75), Tick 80: 1 % |
| Partikel gleichzeitig (hoechstens) | 36 | 65 | 43 |
| Partikelgroesse (Tiefe 4 bis 6 m) | 3 bis 5 px | 3 bis 6 px | 3 bis 5 px |

Zum Vergleich B aus Runde 1: +109 % Helligkeit, 41 geaenderte Bildzeilen ueber den Fuessen bei Tick 80. Die Zeilenzahl bleibt in G/H wegen der Wand selbst gleich (41); sie misst die Wand, nicht die Verdeckung. Aussagekraeftiger ist der Anteil der Silhouette (ohne Laterne), der sich gegenueber Tick 0 aendert: 5 bis 6 % statt der vollen Wandflaeche. Heilkreuz: 24 px bei 7 m. Messwerte: `messwerte_r3.txt`.

## Dateien
`blatt_G/H/I.png` (Spielersicht 5 m), `clip_G/H/I.gif` (ein Durchlauf, alle 3 Ticks ein Bild), `innensicht_G/H/I.png` (Waechter 3,72 m vom Spieler, Welle erreicht ihn bei Tick 94).

## Ehrliche Maengel
- **Noch zu hell:** G und H liegen mit +78 % immer noch deutlich ueber D/E/F (+18 bis 26 %). Die Wand selbst ist eine massive Messingflaeche; sie ist weniger grell als B (+109 %), aber nicht „subtil“. Nur I (+31 %) kommt in die Naehe.
- **Durchscheinen nur ueber dem Waechter (G/H):** Das Schachbrett ueber der Silhouette ist ein Kunstgriff; in der Naehsicht sind die Beine lesbar, aber die Wand zeigt dort ein Muster, das die Wand „loechrig“ wirken laesst.
- **H:** Die Bodentoenung fuellt in der Innensicht den halben Blickbereich orange (Tick 66). Sie ist dezent im Spielerblick von 5 m, aufdringlich nah dran. Funkenregen plus Frontfunken ergeben bis zu 65 Partikel, an der oberen Grenze von „wenige, grobe Teilchen“.
- **I:** Die Welle ist so niedrig und durchscheinend, dass sie aus 5 m schwach wirkt; ob sie als Schadenswelle gelesen wird, muss der Mensch im Clip beurteilen. Die Heilfunken sind klein (3 bis 5 px).
- Alle Verbuendeten sind weiterhin graue Kastenfiguren, der Waechter steht statisch.
