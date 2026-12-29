# Axthieb Runde 4 (#1103): zwei Hiebe nach vorn

Empfehlung: **Variante 1, Spalter**. Film: `vergleich.mp4` (Echtzeit einzeln, 4x langsamer einzeln, dann alle drei nebeneinander). Phasen: `blatt-schnell.jpg`, `blatt-geladen.jpg`. Haltungswerte: `skripte/haltungen.json`.

## Woran man den Schlag heute erkennt, und warum Runde 3 schwenkt

Heute ist die Axt sofort schnell, der ganze Arm kommt mit ins Bild, die Schneide führt und bleibt hart stehen; nur geht das alles quer nach rechts am Gegner vorbei. In Runde 3 standen Faust und Arm fast still, der Stiel blieb aufrecht, die Schneide zeigte von der Bewegung weg: Der Kopf wanderte, statt zu schlagen. Runde 4 kippt den Stiel um rund 80 Grad nach vorn und führt den Kopf über den Arm auf den Gegner.

## Phasen (Ticks, 60 je Sekunde; Treffer unverändert bei 8,4 von 33,6)

| Phase | Spalter | Schräghieb | Verlauf |
|---|---|---|---|
| Ausholen | 0–4,2 hoch, Kopf über den oberen Rand | 0–4,0 über die linke Schulter | abgebremst |
| Hieb | 4,2–8,4 von oben nach vorn unten | 4,0–8,4 von links oben nach rechts unten | beschleunigt; der Arm läuft vor, der Stiel kippt nach |
| Treffer-Halt | 7 Bilder bei 8,4 (macht das Spiel) | ebenso | steht |
| Biss | bis 10, federt bis 13,2, steckt bis 16 | zieht bis 12,5 durch, steht bis 15 | abgebremst |
| Losreißen | bis 19,5 | bis 21 | weich |
| Zurück | bis 27, setzt sich bis 33,6 | bis 27,5, setzt sich bis 33,6 | weich |

Kopfweg im Hieb, schnell: Spalter von Bildpunkt (211, 40) nach (417, 303), im Treffer 126 px je Tick, dabei 30 auf 49 cm vom Auge weg. Schräghieb (191, 117) nach (442, 299), 111 px je Tick, 41 auf 48 cm. Aufgeladen 165 und 154 px je Tick. Heute sind es höchstens rund 85 px je Tick, quer.

## Rezept

- Eine Haltung sind zwölf Zahlen: Ort der Faust (`x y z`), Stiel nach vorn kippen (`nick`), zur Seite neigen (`neig`), Schlagebene drehen (`gier`), Drall um den Stiel (`drall`), Ellbogenpunkt (`ex ey ez`), Schrumpfen zum Auge (`k`), Ärmel um die Stulpenachse drehen (`roll`).
- Der Stiel steht 75 Grad zum Unterarm. Damit er nach vorn kippt, knickt das Handgelenk zwischen Stulpe und Handschuh (weich begrenzt bei 50 Grad), der Ellbogen geht nach links außen, und die Schlagebene dreht 35 bis 52 Grad nach rechts. Ohne diese Drehung verdeckt der Ärmel den Kopf.
- `roll` lässt den Arm von der Schulter unten links kommen. Der Ärmel ist im Modell hinter der Stulpe um 66 Grad gebogen; ohne `roll` kommt er waagerecht herein.
- `k` ändert das Bild nicht, nur was vor der Pistole liegt.
- Neu drehen: Probe-Stand in Debug bauen, `foto/AxtSzenen.csproj` bauen, dann `skripte/drehen.sh <Fassung> <hit|quick|charged> <Ordner>` und `skripte/film.sh <Ordner> <Ziel>`. Vorschau ohne Spiel: `skripte/hieb.py`. Prüfung: `skripte/pruefe.py`.

## Geprüft

- `pruefe.py`: beide Hiebe in Vierteltick-Schritten, fünf Ladestufen, dazu das Ausholen beim Halten: 0 Durchstiche durch Pistole und Pistolenarm, kein offenes Ärmelende im Bild, größte Reichweite 0,262 m (Grenze 0,30 m; der Wert ist der der Ruhehaltung). Gegenprobe: in die Pistole geschoben meldet die Prüfung bis zu 935 Durchstiche.
- Ruhehaltung bildgleich mit heute (PSNR 60 dB). `waffenhaltung_pruefen.py`: Regel 1, 3 und 4 bestanden, Regel 2 verletzt (Oberkante y = 115, Grenze 80), Regel 5 verletzt (Achse +6,4 Grad, Grenze -15 bis 0). Das ist die am 10.12. vom Menschen abgenommene Haltung. Die Runden 2 und 3 benutzten eine andere und nannten sie abgenommen; das war falsch.
- Nicht geprüft: Schlag im Laufen, im Springen, Blick nach oben oder unten, Abbruch durch Waffenwechsel, Hieb dicht vor einer Wand.

## Was gewichen ist

- Der Kopf ist beim Ausholen angeschnitten (Spalter) und im Treffer kleiner als heute, weil er vom Auge weg geht.
- Der Arm knickt am Handgelenk, Stulpe und Ärmel stehen während des Hiebs groß im linken Bilddrittel.
- Der Schräghieb verdeckt kurz einen Teil der Pistole, der Spalter fast nichts.
- Faust und Axt bleiben starr verbunden; Ruhehaltung, Dauer und Trefferzeitpunkt sind unverändert.

## Schwächen

- Zwischen Tick 6 und 7 sieht man für ein bis zwei Bilder schräg in die dunkle Stulpe.
- Der Bogen des Ärmels hinter der Stulpe bleibt sichtbar, beim aufgeladenen Schräghieb am stärksten. Ganz gerade wird er nur mit einem geraden Ärmel-Modell.
- Der Schräghieb endet neben dem Gegner statt in ihm und liest sich dadurch halb als Wischen; aufgeladen reicht die Schneide bis an den unteren Bildrand.
- Das Losreißen ist nur ein Zurückheben, kein Ruck.
- Schaden und weißes Aufleuchten des Gegners kommen im Spiel schon bei Schwungbeginn, also rund 8 Ticks bevor die Schneide ankommt. Das gilt auch für heute und nimmt jedem Hieb mit Ausholen Wucht.
