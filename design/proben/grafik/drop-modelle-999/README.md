# Drop-Modelle fuer Keule, Jaegeraxt und Peitsche (Probestueck zu #999)

> **Stand auf `main`:** Hier liegen die Skripte beider Runden und die Bilder, auf die sich die Urteile beziehen. Das angenommene
> Ergebnis sind `assets/models/club_drop.glb`, `axe_drop.glb` und `whip_drop.glb` (= `whip_drop_b.glb`, Byte für Byte);
> gebaut werden sie mit `tools/models/drop_waffen.py`. Die Zwischen-Modelle (`modelle/`, `runde2/modelle/`, `vergleich/`)
> liegen nur auf dem Branch `chore/drop-modelle-runde2-999`.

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

# Runde 2 (Ordner `runde2/`)

Urteil des Menschen zu Runde 1: „Peitsche nachbessern“. Neu sind die Peitsche in zwei Lagen (A und B) und die Axt nach
der angenommenen Jagdaxt A mit Haken (#1448, Commit a885a415). Die Keule ist unverändert (`modelle/club_drop.glb`).

Was an der Peitsche aus Runde 1 außer dem Geflecht schwach war: zwei saubere, voneinander getrennte Ringe statt einer
Schnur, die aus dem Griff kommt; überall gleich dick; ein kurzer Dorn statt einer Spitze; goldgelb wie Hanfseil statt
dunkles Leder; Messingknauf und Eisenzwinge, die es an der Spielpeitsche nicht gibt; sie steht wie eine Scheibe, ohne
Gewicht.

| Modell | Dreiecke | Textur | Farben | Maße x / y / z (m, Datei) | Maßstab im Spiel |
|---|---|---|---|---|---|
| `axe_drop` | 488 | 64 x 64 | 12 | 0,119 / 0,533 / 0,826 | 0,97 |
| `whip_drop_a` | 884 | 128 x 128 | 11 | 0,588 / 0,515 / 0,637 | 1,26 |
| `whip_drop_b` | 1084 | 128 x 128 | 11 | 0,538 / 0,524 / 0,541 | 1,48 |

- **Peitsche A:** flach ausgebreitete, lockere Schlaufen, der Griff liegt schräg obenauf, die Spitze läuft nach vorn aus.
- **Peitsche B:** der Griff steht steiler, eine Schlaufe hängt über ihm, der Umriss ist höher und größer.
- **Beide:** eine durchgehende Schnur (A 2,99 m, B 3,44 m), Radius von 40 mm am Griff auf 12,5 mm vor der Spitze,
  Silberspitze, Silberzwinge und dunkles Leder wie `whip_rest.glb`. Die Lage ist gerechnet (`fallen`: Punktkette mit
  Dicke, Gewicht, Reibung); Schlaufen dringen höchstens 0,5 mm ineinander. Das Geflecht sind zwei Bahnen, deren Stränge
  unter 45 Grad gegeneinander laufen.
- **Axt:** Aufbau der Jagdaxt A (Bartblatt, Haken, Federn am Stiel, Lederwicklung, Kreuzmarke). Kräftiger für 5 m:
  Stiel und Stärke 38 %, Kopf 10 %, Haken 12 % größer.

**Prüfungen:** `textur_pruefen.py` OK (nur Hauptpalette), `check_closed.py` 0 offene Kanten, `achsen.py` Axt Stiel und
Griff 0 Grad (bei den Peitschen nicht sinnvoll, die Schnur hat keine Achse), `dreiecke_zaehlen.py` wie in der Tabelle,
zweiter Lauf gleich (`glb_vergleichen.py`).

**Abweichungen, die man kennen muss**

- Die Peitschen liegen über dem Ziel von 600 Dreiecken (Grenze 1500): Rund 3 m gebogene Schnur bekommen sonst Knicke.
- 128 x 128 statt 64 x 64 nur bei der Peitsche: Jedes Stück Schnur hat eigene Texel, sonst ließen sich weder das
  Geflecht noch die Schatten unter den aufliegenden Schlaufen einbacken.
- Holz 3 und Eisen 4 sind benutzt (Runde 1 ließ sie aus): Seit #1305 sind das nur noch Kistenfarben, Jagdaxt A und
  Spielpeitsche haben sie auch.
- `blatt.lege_wie_spiel` ist berichtigt: Das Spiel misst die Länge vor dem Anheben und an den echten Ecken. Die Maßstäbe
  in der Tabelle von Runde 1 sind nach der alten Rechnung und zu klein.

**Bilder:** `runde2/spiel.png` (Spielersicht 854 x 480 aus 3 m und 5 m, dazu ein Ausschnitt), `runde2/nah.png` (Peitsche
Runde 1, A, B; Axt Runde 1, neu, Vorlage; schräg oben und von der Seite).
**Skripte:** `runde2/drop_modelle_r2.py` (Modelle), `runde2/blaetter_r2.py` (Bilder).

**Empfehlung: Peitsche A.** Sie liegt locker und schwer am Boden, und Griff, Rolle und Spitze bleiben getrennt lesbar.
Beute dreht sich im Spiel; aus 5 m in acht Drehungen gerendert, zeigt A in den meisten Richtungen den Griff, während er
bei B oft hinter dem Bogen der Schnur verschwindet und das Stück dann wie ein aufgerichteter Haken aussieht.

**Ehrlich: was noch schwach ist**

- Aus 5 m sieht man das Geflecht nur noch als Streifen; die Peitsche erkennt man dort an Griff, Zwinge und Spitze. Ohne
  sichtbaren Griff (A genau von hinten) liest sie sich als Seil.
- A ist flacher und wirkt aus 5 m kleiner als B. Der Griff schwebt schräg über der Rolle, statt ganz aufzuliegen.
- B: Die Schlaufe verdeckt den Griff, und die Schnur steigt frei auf, bevor sie fällt.
- Wo sich die Schnur eng biegt, sieht man von Nahem Kanten und verzogene Texel.
- Die Axt ist von der Schmalseite weiterhin dünn; dem Holzende fehlt der Eisenkeil der Vorlage.
- Nicht im Spiel geprüft: Schimmer, Drehung und Raumlicht. Für den Einbau braucht `WeaponLoot` noch die Einträge.
