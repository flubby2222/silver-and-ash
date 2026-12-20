# Beute-Modelle (Issue 1000): Munition, Schlüssel, Silber, Blutphiole

Probestück außerhalb des Spiels.

## Stand nach Runde 2

Urteil des Menschen zu Runde 1: „Schlüssel A und Silber A sind angenommen. Munition und Blutphiole sollten nochmal überarbeitet werden. Bei der Munition reichen einzelne Patronen. Die Phiole sieht unüberarbeitet aus.“

- **Angenommen und unverändert:** `modelle/schluessel_a.glb`, `modelle/silber_a.glb` (Werte siehe Runde 1 unten). Die Varianten `schluessel_b` und `silber_b` bleiben nur als Option im Skript (`beute_modelle.py r1`), ihre Dateien sind aus dem Ordner entfernt. Ebenso die abgelehnte Munition a/b.
- **Neu:** einzelne Patronen (c, d, e) und eine echte Blutphiole (a, b) statt des roten Quaders aus `PickupView`.

### Runde 2: Werte (Spiel-Achsen, Ursprung = Fußmitte, Meter, nach Skalierung; Dreiecke sind echte Dreiecke)

| Modell | Dreiecke | Breite x | Höhe y | Tiefe z | Farben | Schwebehöhe |
|---|---|---|---|---|---|---|
| munition_c (eine große, 28 Grad geneigte Patrone) | 198 | 0,249 | 0,398 | 0,112 | 11 | 0,12 |
| munition_d (drei lose Patronen, überkreuzt liegend) | 210 | 0,385 | 0,293 | 0,385 | 11 | 0,12 |
| munition_e (drei Patronen als Fächer) | 210 | 0,420 | 0,458 | 0,095 | 11 | 0,12 |
| phiole_a (bauchiger Kolben, Korken, Messingkragen, Füllstand) | 168 | 0,216 | 0,352 | 0,216 | 20 | 0,12 |
| phiole_b (schlanke Phiole im Messinggestell) | 240 | 0,135 | 0,357 | 0,135 | 20 | 0,12 |

Alle: geschlossene Netze (`tools/models/check_closed.py`; Hinweis: bei Munition und phiole_b meldet er 12 bis 56 Kanten mit mehr als zwei Flächen, das sind gestapelte Kegelstümpfe mit gemeinsamem Ring, keine offenen Kanten), Texturen 64 x 64, nur Palettenfarben, keine Körnung (`tools/models/textur_pruefen.py`).

### Gewählte Palettenstufen

- Patronenhülse: Messing 1, 2, 3, 4, 6 (nicht die Stufenfarbe Messing 5), dunkle Rille und helle Mündung als eigene Bänder. Geschossspitze: Eisen 2, 3, 5, 6, 7 (hell, silbrig).
- Blut: Blutrot 1, 2, 6, 7 (231,110,85 als Glanz). Die Stufen 3 bis 5 fehlen absichtlich: Blutrot 3/5 ist Stufenfarbe, (175,25,35) die Farbe Vampirisch.
- Glas: Eisen 1, 2, 3, 5 (nicht Eisen 4), Glanzstreifen Eisen 6. Korken: Holz 0, 1, 2, 4, 5 (nicht Holz 3). Metallteile: Messing wie oben.
- Glas wird nur angedeutet: heller Streifen links auf den Flächen, dunkle Kante rechts, Meniskuszeile an der Flüssigkeitsoberkante, dicker dunkler Glasboden.

### Bilder (`bilder/`)

- `r2_blatt_alle.png` (Beschreibung): oben die neuen Varianten groß, daneben Schlüssel A, Silber A und die alte Phiole; darunter Maßstab neben dem Jäger, Spiel aus 5 m und 8 m, 5-m-Ausschnitt dreifach.
- `r2_blatt_alle.png`: das Blatt zum Urteil „Munition D und Phiole a“ (aus der Probe, Skript `bilder_r2.py`, unverändert übernommen).
- Nicht im PR: `r2_blatt_munition.png`, `r2_blatt_phiole.png` und `r2_spiel_*` (Einzelansichten, bleiben auf dem Probe-Branch bzw. im Arbeitsordner; der Einbau-Beleg steht in `einbau/`).
- `blatt_alle.png`: Blatt der Runde 1, Bezug zum Urteil „Schlüssel A und Silber A“ (unverändert aus der Probe übernommen).

### Ehrliche Lesbarkeit aus 5 m

- Phiole a: lesbar als roter Kolben mit hellem Korken (etwa 25 Pixel hoch); die rote Fläche hebt sich klar vom dunklen Boden ab. Phiole b: schmal, wirkt aus 5 m eher als Messinglaterne mit rotem Streifen; Rot nur wenige Pixel breit.
- Munition: alle drei Stücke sind aus 5 m klein (15 bis 25 Pixel). Silberspitzen und Messing sind erkennbar, aber deutlich unauffälliger als die Phiole. e (Fächer) hat die klarste Silhouette (drei Spitzen), c ist eine einzelne Patrone, d liest als Haufen loser Patronen und ist am unruhigsten.
- Aus 8 m sind alle Stücke nur noch farbige Punkte; Phiole (rot) bleibt am sichtbarsten. Das Leuchten aus dem Spiel (D5) muss hier mithelfen.

### Empfehlung

- Phiole: **a**. Größere rote Fläche, klare Kolbenform, Füllstand und Korken sind lesbar. b ist filigraner, aber im Spiel zu schmal.
- Munition: **e** (Fächer). Drei Spitzen ergeben aus 5 m die klarste, unverwechselbare Silhouette; c ist die ruhigere Alternative, falls „eine Patrone“ gewünscht ist.

### Offen

- Munition bleibt aus der Ferne klein; Größe (`SCALE`) lässt sich anheben, falls der Mensch es braucht.
- Zusammen mit dem Schimmern der Stufenfarbe (aus dem Spiel) prüfen, wie Rot der Phiole neben Vampirisch wirkt.

### Skripte

- `beute_modelle.py -- <absoluter Ausgabeordner>` erzeugt die Modelle von Runde 2 (Zusatzargument `r1` für die von Runde 1).
- `bilder.py` (Blätter Runde 1, Hilfsfunktionen) und `bilder_r2.py -- <Ausgabeordner>` (Blätter Runde 2). Aufruf jeweils mit `blender --background --python <Skript> -- <Ordner>`; ein Lauf dauert etwa 5 Minuten.

---

## Runde 1 (Bezug)

Werte der angenommenen Stücke (Spiel-Achsen, Ursprung = Fußmitte, Meter):

| Modell | Dreiecke | Breite x | Höhe y | Tiefe z | Farben | Schwebehöhe |
|---|---|---|---|---|---|---|
| schluessel_a (Messing, Ringgriff) | 184 | 0,167 | 0,386 | 0,059 | 6 | 0,18 |
| silber_a (Münzstapel mit angelehnter Münze) | 180 | 0,346 | 0,258 | 0,281 | 6 | 0 (liegt) |

Maßstab: Silber 1,45- bis 1,5-fach größer als echt (`SCALE`), weil 1 m aus 5 m nur etwa 68 Pixel ergibt.
