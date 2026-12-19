# Probestück: Treffer-Aufblitzen (Issue #1020)

Wie blitzt eine getroffene Figur kurz auf? Drei Verläufe neben dem **Ist-Stand**, der schon im Spiel ist (Zeile IST). Nur Probe außerhalb des Spiels, kein Einbau.

Neu erzeugen (Repository-Wurzel, Blenders Python mit NumPy, rund 4 Minuten):

    "<Blender-Ordner>\5.3\python\bin\python.exe" design/proben/effekte/treffer-aufblitzen-1020/treffer_aufblitzen.py

## Ausgangslage im Spiel

Der Shader (`assets/shaders/level.fs`) kennt `flash` (rgb = Farbe, a = Menge): `mix(Textur, Blitzfarbe, a) * Vertexhelligkeit`. Heute: Farbe (255, 250, 235), Menge linear 1 auf 0 in 0,15 s (9 Ticks; Gorm 0,12 s), Kopftreffer Blutrot (230, 40, 50) über 0,35 s (21 Ticks). Der Code steht vierfach in `GhoulViews`, `BatViews`, `GormView`/`ModelGormView`, `DummyViews`. Die Probe zeigt nur, was sich an Farbe, Stärke, Dauer und Verlauf ändern kann; Figur, Pose, Licht, Entfernung bleiben gleich.

## Aufbau

Halle aus der Gorm-Brüllprobe, 854 x 480, 70 Grad, Laterne, Nebel, 15-Bit-Körnung. Figuren aus den echten Modellen (`ghoul.glb` bei 3,6 m, `crossbow_skeleton_rest.glb` bei 5 m, `gorm.glb` bei 9 m), in Ruhepose (die Reaktionsbewegung gehört der Animation, Issue #1022). Ein kleiner Dreiecks-Rasterer im Skript zeichnet sie mit Tiefenpuffer, Texturen ohne Filter und Vertexhelligkeit; das Blitzen nutzt die Spiel-Formel. Nicht gespiegelt (Spiel ist linkshändig); für die Probe ohne Belang. Alle Stufen sind **harte Zeitstufen je Tick** (ein Tick = 1/60 s), kein weiches Überblenden.

## Varianten (Werte zum Nachbauen)

| | Farbe | Stärke je Tick (ab 0) | Dauer | Kopftreffer |
|---|---|---|---|---|
| IST | (255, 250, 235) | 1 - t/9, linear | 9 Ticks (0,15 s) | rot (230, 40, 50), 1 - t/21, 21 Ticks |
| **A Knack** | Eisen 7 (198, 205, 210) | 1,0 / 1,0 / 0,6 / 0,3 | 4 Ticks (0,067 s) | gleiche Stufen je 2 Ticks, rot (230, 40, 50): 8 Ticks (0,13 s) |
| **B Leiser Schlag** | Haut/Knochen 7 (216, 210, 192) | 0,7 x3 / 0,5 x2 / 0,3 x2 / 0,15 x3 | 10 Ticks (0,17 s) | je 2 Ticks, rot: 20 Ticks |
| **C Weiß, dann Glut** | Eisen 7 für 2 Ticks voll, dann Messing 5 (214, 170, 64) | 1,0 / 1,0 / 0,4 x2 / 0,3 x2 / 0,2 x2 / 0,1 x2 | 10 Ticks (0,17 s) | je 2 Ticks, rot: 20 Ticks |

Der Kopftreffer-Streifen steht nur für C (`aufblitzen-C-kopftreffer-streifen.png`); die Verdopplung gilt für A und B gleich.

## Messwerte (aus den gerenderten, gekörnten Bildern; Mittel der Figurenfläche)

Silhouette bei Spielentfernung: Ghul 120 x 81 Bildpunkte (3486 Pixel Fläche), Skelett 133 x 87 (2621), Gorm 135 x 120 (8752). Helligkeit (Luma 0..255) ruhig: Ghul 86,4, Skelett 93,6, Gorm 40,0.

| Spitze gegenüber ruhig | Ghul | Skelett | Gorm | Ticks mit Stärke >= 0,5 | Ticks deutlich sichtbar (> +25 % Helligkeit) Ghul/Skelett/Gorm |
|---|---|---|---|---|---|
| IST | x2,09 | x1,68 | x2,62 | 5 | 7 / 6 / 8 |
| A | x1,70 | x1,37 | x2,15 | 3 | 3 / 2 / 4 |
| B | x1,53 | x1,29 | x1,85 | 5 | 5 / 3 / 7 |
| C | x1,70 | x1,37 | x2,15 | 2 | 2 / 2 / 4 |

Die Spitze ist bei A und C niedriger als beim Ist-Stand, weil Eisen 7 dunkler als Warmweiß ist; der Blitz ist aber noch klar lesbar (Figur gegen Umgebung am Spitzenwert: Ghul 2,78 statt 1,64 ruhig). Alle Einzelwerte je Tick stehen in `messwerte.json`.

## Dateien

- `aufblitzen-vergleich.png`: alle Zeilen (IST, A, B, C) bei allen drei Figuren, Ticks 0, 1, 3, 6.
- `aufblitzen-vergleich-ghul.png`, `-skelett.png`, `-gorm.png`: je Figur 2-fach, Ticks 0, 1, 2, 3, 5, 8.
- `aufblitzen-IST|A|B|C-streifen.png`: Bildstreifen je Variante (Ticks 0, 1, 2, 3, 4, 6, 9, 12, Stärke-Balken darunter); `aufblitzen-C-kopftreffer-streifen.png` zeigt die rote Verlängerung.
- `aufblitzen-kurven.png`: Stärke über Ticks, normal und Kopftreffer.
- `aufblitzen-<Variante>-echtzeit.gif` (je unter 300 KB): eine Szene, Treffer nacheinander auf Ghul, Skelett, Gorm und ein Kopftreffer auf den Ghul, 150 Ticks Schleife. Die GIF-Zeit läuft in Schritten von 2 Hundertstel (Browser nehmen nichts unter 2), die Ticks sind 1,67 Hundertstel: etwa 0,83-fache Geschwindigkeit. `-langsam.gif` läuft mit 6 Hundertstel je Tick zum genauen Ansehen.

## Empfehlung: A (Knack)

Säule 2 (Jeder Treffer hat Gewicht) verlangt einen harten, lesbaren Stoß, den man hundertmal sieht, ohne dass er stört: A ist am kürzesten (4 Ticks, 3 davon deutlich sichtbar) und bleibt in Eisen 7 aus der Hauptpalette, also grau-weiß und kalt, wie der Mensch es zum Brüllen gewünscht hat. Rot bleibt dem Kopftreffer, wie in der Art Bible (Zeile 119). B ist die zurückhaltende Alternative, wenn A zu hektisch wirkt. C bringt die Messingfarbe ein und fällt im Ton am stärksten aus dem Grau-Weiß; es ist die mutigste, vermutlich zu bunt.

## Einbau später (für die Code-Sitzung)

- Auslöser sind die vorhandenen Ereignisse `GhoulHit`, `GormHit`, `BatHit`, `DummyHit` (Art `Strike`); kein neues Core-Ereignis nötig. Ereignisse tragen `Damage`; die Views prüfen heute nur die Art. **Neu: nur bei `Damage > 0` blitzen** (Kriterium des Issues), derzeit würde ein Treffer ohne Schaden blitzen.
- Mitspielerfähig: Das Blitzen hängt an der getroffenen Figur über deren Id im Ereignis, kein Bildschirm-Effekt, keine Annahme von genau einem Spieler.
- Statt vier kopierter Kurven eine gemeinsame Tabelle (Farbe und Stärke je Tick); Stufen je Tick statt linear. Shader (`flash`) bleibt unverändert.
- Das Skelett hat im Spiel noch kein Treffer-Ereignis und keinen Blitz (nur Schaumodell); der Krypta-Wächter ist nicht geprüft.

## Grenzen

Ruhepose statt Reaktionsbewegung. Der Rasterer ist nahe am Spiel, aber nicht das Spiel; Farbton und Helligkeit stimmen in der Größenordnung, nicht auf den Punkt. Die Bewegung beurteilt der Mensch am GIF.
