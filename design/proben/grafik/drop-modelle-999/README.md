# Drop-Modelle fuer Keule, Jaegeraxt und Peitsche (Probestueck zu #999)

Probestueck ausserhalb des Spiels: nichts unter `assets/`, kein Spielcode. Ausgang sind `club.glb`, `hunters_axe.glb`
und `whip_rest.glb` (Form und Farben, ohne Hand), kraeftiger gebaut und mit mehr Kontrast fuer 5 m. Stil, Maler und
Palette wie die angenommenen Beute-Stuecke (#1000).

| Modell | Dreiecke | Masse x / y / z (m, Datei) | Farben | Massstab im Spiel* |
|---|---|---|---|---|
| `club_drop` | 288 | 0,251 / 0,251 / 0,863 | 16 | 0,94 |
| `axe_drop` | 180 | 0,100 / 0,520 / 0,905 | 18 | 0,77 |
| `whip_drop` | 488 | 0,146 / 0,503 / 0,938 | 16 | 0,76 |

\* Faktor, mit dem `WeaponLoot.Frames` die gelegte Datei auf 0,8 m laengste Seite bringt (`blatt.lege_wie_spiel`).
Alle drei: 64 x 64 Textur, nur Hauptpalette (`textur_pruefen.py` OK), geschlossene Netze (`check_closed.py` 0 offene
Kanten), Griff und Kopf auf einer Achse (`achsen.py` 0 Grad; D3). Dateiachsen wie bei den Waffendateien: Spitze +z,
y oben, breite Seite nach +-x, also ohne `roll` im Spiel; das Spiel legt sie wie die Handdatei (Spitze nach rechts,
35 Grad angehoben).

Regeln der Art Bible: D1 (Waffe bis 1500 Dreiecke, hier unter 500), D2 (64 x 64 reicht, kleiner als die 128 fuer
Waffen), D4 (kein Sockel), D5/D6 (keine Stufenfarben: Holz 3, Eisen 4, Messing 5, Blutrot ausgelassen), D7/D10
(Umriss fuer 5 m), Regel 33 (gebackenes Licht oben, Fussdunkel, Lichtkante, dunkle Saeume, Rand am Axtblatt; nur
Palettenstufen, keine Koernung).

Bilder (`bilder/`): `blatt1_3m_5m.png` (Spielersicht 854 x 480, oben 3 m, unten 5 m, rechts daneben Phiole,
Schluessel, Silber als angenommene Beute zum Groessenvergleich), `ausschnitt_5m_x3.png` (Mitte des 5-m-Bildes, 3-fach
mit Punktfilter), `spiel_854x480_5m.png` (Spielaufloesung, 5 m), `blatt2_nah.png` (je Modell vorn, Seite, hinten,
schraeg oben).

Skripte: `drop_modelle.py` (Modelle, Texturen), `blaetter.py` (Bilder). Neu in `tools/models/blatt.py`: Bausteine fuer
Probeblaetter (Spielersicht, Nahansicht, Lage wie `WeaponLoot`). `vergleich/` hat die drei Beute-Stuecke aus #1000
nur zum Rendern (bis PR #1328 auf main ist).

## Ehrlich: was noch schwach ist

- Aus 5 m sind Keule und Axt eindeutig; die Peitsche liest sich als Seilrolle mit Griff, aber nur, weil Griff und
  Spitze (Messing, Eisenzwinge) sichtbar bleiben. Sie ist die kleinste der drei (Massstab 0,76, weil der Ring die
  Hoehe bestimmt).
- Die Seilflechtung der Peitsche ist grob gewuerfelt; aus der Naehe wirkt sie karierter als geflochten.
- Die Axt hat keinen Haken vorn wie die Handdatei, dafuer ein breiteres Blatt und den Rueckendorn: dafuer
  ist sie aus 5 m besser lesbar, aber nicht mehr dieselbe Axt. Von der Seite (beim Drehen des Beute-Stuecks) ist sie
  nur 0,1 m dick.
- Die Keule hat keine Spitzen oder Nieten; der Umriss ist schlicht.
- Nicht im Spiel gemessen: die Ruhehaltung der Ich-Sicht ist hier nicht betroffen (Drop), die Lage im Spiel
  folgt der Rechnung in `blatt.lege_wie_spiel`, aber ein Einbau steht aus.

Empfehlung: alle drei als Satz uebernehmen; bei Abnahme zuerst die Peitsche nachschaerfen (kleinere Flechtung,
Schwanz laenger).
