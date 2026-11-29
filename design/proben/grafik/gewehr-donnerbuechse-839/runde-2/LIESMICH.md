# Runde 2: neue Griffe für Gewehr b und Donnerbüchse a (Issue #839)

Urteil zu Runde 1: Gewehr b „Dornbüchse“ und Donnerbüchse a „Glockenmaul“ gehen weiter, der Griff ist bei beiden zu
groß. Lauf, Schloss, Kolben und Gesamtlänge sind unverändert; `griffe.py` lädt `../entwuerfe.py` und tauscht nur
Griff und Abzugsbügel aus. Nichts davon ist im Spiel.

## Fassungen

Maße im Spiel (Dateimaß, das Modell ist mit 1,8 eingebacken). Länge = entlang der Griffachse, Tiefe = wie weit der
Griff unter die Schaftunterkante reicht, Winkel = Griffachse zum Lauf.

| Fassung | Länge | Tiefe | Winkel | Dicke | Breite | Höhe der Waffe (Gewehr / Donnerb.) | Dreiecke | Griff-Anteil der Seitenfläche |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Runde 1 Pistolengriff | 165 mm | 150 mm | 62° | 43–59 mm | 36–47 mm | 217 / 238 mm | 614 / 540 | 21 % / 20 % |
| g1 Kurzgriff (Empfehlung) | 111 mm | 94 mm | 52° | 34–39 mm | 32–37 mm | 164 / 184 mm | 598 / 524 | 10 % / 9 % |
| g2 Schaftgriff | 37 mm (Stufe) | 35 mm | 47° | Teil des Schafts | 34–37 mm | 120 / 140 mm | 622 / 548 | 4 % / 4 % |
| g3 Kolbenhals | kein Griff | 0 | 13° / 15° (Kolbenhals) | Kolbenhals 35 mm | 36 / 38 mm | 120 / 140 mm | 570 / 496 | 0 % |

- **g1 Kurzgriff:** derselbe Pistolengriff, ein Drittel kürzer, schlanker und flacher angestellt. Bügel wie Runde 1.
- **g2 Schaftgriff:** kein eigener Griff mehr, nur eine Stufe unter dem Kolbenhals mit kleiner Kappe. Die Stufe läuft
  nach hinten im Kolben aus; die Unterkante des Kolbenhalses ist dadurch auf etwa 50 mm Länge tiefer als in Runde 1.
- **g3 Kolbenhals:** gar kein Griff, die Hand fasst den Kolbenhals wie bei einer Muskete. Der Bügel läuft hinten als
  Zunge mit Fingersporn am Schaft aus.

Bei g2 und g3 ist der hintere Anschluss des Abzugsbügels neu (er endete in Runde 1 am Griff). Alle sechs Modelle sind
geschlossen (Regel 21) und spiegelgleich, Textur und Knoten wie Runde 1.

## Erzeugen

    blender --background --python design/proben/grafik/gewehr-donnerbuechse-839/runde-2/griffe.py
    blender --background --python design/proben/grafik/gewehr-donnerbuechse-839/runde-2/blatt2.py -- <fotos>

`griffe.py` schreibt die sechs Modelle und `masse.json` (Skriptmaß in Metern), `blatt2.py` die Bilder und
`messwerte.json` (Pixelzählungen).

## Bilder

`vergleichsblatt-runde-2.png` (je Waffe Runde 1 und die drei Fassungen: Seite, Griff nah, in der Hand, HUD),
`hud-drehlagen-runde-2.png`, `hud-dreh-runde-2.gif` (32 x 24, vierfach), unter `ansichten/` je Fassung Seite, vorn,
hinten, schräg oben, unten, Griff nah und Ich-Sicht 854 x 480 sowie `massstab-bestand-runde-2.png` (Regel 29).

## Offen

- In der Ich-Sicht (Haltung `LONG_HOLD` aus Runde 1) sieht man von keinem der Griffe etwas; die vier Fassungen
  unterscheiden sich dort um höchstens 4,5 % der Waffenpixel. Der Unterschied zeigt sich im HUD, als Beute und im
  Inventar.
- Die Stulpe reicht nur 23 mm über den Ursprung. Bei g1 steckt der Griff in der Faust wie heute. Bei g2 liegt die
  Stufe knapp in der Stulpe, bei g3 bleiben etwa 5 mm Luft zwischen Faust und Schaft: g2 und g3 brauchen eine
  angehobene Hand oder eine eigene Hand für lange Waffen (Code, nicht Teil der Probe).
- Das HUD passt jede Waffe in das Feld ein: Mit kleinerem Griff wird die ganze Waffe größer gezeichnet (Gewehr 48,5
  auf 52,6 Pixel je Meter bei g1, Donnerbüchse 49,4 auf 53,8).
