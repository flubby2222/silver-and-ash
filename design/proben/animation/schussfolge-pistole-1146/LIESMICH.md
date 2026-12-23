# Bewegung zwischen zwei Pistolenschüssen (Issue #1146), Probe

Nur Probe, nichts im Spielcode. Dauer = `pistol.cooldown` (0,7 s = 42 Ticks), Ende in der Ruhehaltung.

## Kurzauftrag

1. Steinschlosspistole des Jägers; zwischen zwei Schüssen wird der abgeschlagene Hahn neu gespannt.
2. Ich-Sicht, rechts unten, in Gewölben und Krypten.
3. Vom Büchsenmacher der Jäger gebaut, vom Jäger am häufigsten benutzt.
4. Gebraucht und gepflegt.
5. Ruhig und geübt, nie hektisch.
6. Bewegung (hier). Rückstoß und Mündungsfeuer gibt es; ein Hahn-Klick in zwei Rasten wäre Sache des Audiodesigns.

Vorbilder wurden keine angesehen, nur allgemeines Wissen zum Steinschloss (Halbhahn, ganz gespannt). Kneif-Test (Bild auf 1/8 und zurück): Die Pistole bleibt lesbar, die Stellung des Hahns kaum (dunkel vor dunklem Grund).

## Zwei Fassungen (Empfehlung: A)

Beide spannen den Hahn in zwei Rasten (Halbhahn Tick 16-20, ganz gespannt Tick 24-28, Zug erst zäh, dann schnell). Bis Tick 16 bleibt er abgeschlagen. Gespannt ist er vor dem Puffer (etwa ab Tick 34).

**A, Daumenspann** (`schussfolge-pistole-a.mp4`, `streifen-a.png`): Die Hand dreht die Pistole zum Daumen und zurück.
- Tick 7-18 Drehung um die Unterarm-Achse auf 13 Grad (weich ein), 18-29 halten, 29-40 zurück (weich aus), 34-42 Nachschwingen -1,6 Grad.
- Je Raste ein kurzer Ruck: Mündung 1,5 Grad (Tick 19-24) und 3 Grad (27-33) hoch, Zug zur Schulter bis 13 mm, 3 mm nach links.

**B, Stiller Hahn** (`schussfolge-pistole-b.mp4`, `streifen-b.png`): Die Hand bleibt, nur der Hahn geht; je Raste ein Ruck (Tick 19-26 und 27-36, höchstens 2 Grad, 7 mm).

Warum A: B bleibt unter der Lesbarkeitsschwelle der Art Bible (15 mm / 5 Grad), dort erzählt nur der dunkle Hahn. A zeigt das Spannen und macht trotzdem keine größeren Sprünge je Tick als der vorhandene Rückstoß. Risiko: Bei Dauerfeuer dreht sich die Pistole alle 0,7 s; wirkt das unruhig, ist B die Rückfallfassung.

Vom Nachladen (1,5 s) unterscheiden sich beide klar: Dort geht die Pistole steil hoch und die Stulpe aus dem Bild, hier bleibt alles in der Ruhelage.

## Messwerte je Tick (ohne das Schussbild selbst, Bild 1280x720)

Gemessen aus den Matrizen, mit denen das Spiel zeichnet (`messen.py`). Fälle Folge, Abbruch, Puffer:

| | ohne neue Bewegung | A | B |
|---|---|---|---|
| größter Sprung (Stulpe, Rückstoß-Rücklauf) | 19,6 px / 15,3 mm | gleich | gleich |
| Lauf/Schaft allein nach dem Rückstoß | 0,3 px | 6,9 px | 9,2 px |
| größte Drehung | 2,23 Grad | 2,26 Grad | 2,23 Grad |
| Hahn | 6,1 Grad | 8,9 Grad | 8,9 Grad |
| Auslenkung der Mündung gegen Ruhe | 0 px | 29,9 px | 6,9 px |
| Knick Stulpe/Unterarm in der neuen Bewegung | 0 Grad | 3,34 Grad | 2,30 Grad |
| nächster Punkt zum Fadenkreuz | 75 px | 75 px | 75 px |
| weitester sichtbarer Punkt vom Auge (Grenze 0,299 m) | 0,284 m | 0,284 m | 0,286 m |

Fall letzter Schuss (Übergang ins Nachladen), in allen drei Ständen gleich: Sprung 29,9 px / 29,7 mm, Drehung 6,53 Grad, Hahn 38 Grad (der vorhandene Sprung am Ende des Nachladens).

- **Handgelenk:** Hand und Stulpe sind ein starres Netz, der Winkel darin ändert sich nie. Messbar ist der Knick Stulpe/Unterarm: in Ruhe 0, im vorhandenen Rückstoß 11,56 Grad, im vorhandenen Nachladen 57 Grad. Die Naht war in keinem Bild im Bildausschnitt, kein offenes Armende.
- **Ruhehaltung:** `rest-blade-pistol` mit und ohne Tabelle pixelgleich. `waffenhaltung_pruefen.py` (Klasse seitlich): 0 Verletzungen; 80,3 px zur Bildmitte, Oberkante y=263, 71,5 px zur Mittelspalte, Stielachse -36,6 Grad (Regel 5 nennt -15 bis 0, ist aber wie die Regeln 1-4 "Urteil offen").

## Vier Fälle (in jedem Film nacheinander, erst Echtzeit, dann x2,5 langsamer)

- **Folge:** drei Schüsse direkt hintereinander.
- **Abbruch:** Waffenwechsel in Tick 18; nach dem Ziehen beginnt die Wartezeit und damit die Bewegung von vorn.
- **Puffer:** Wechsel kurz vor Ende der Wartezeit; nach dem Ziehen schussbereit in Ruhe.
- **Letzter:** letzter Schuss, Nachladen mitten in der Wartezeit (`streifen-a-letzter.png`). Die Tabelle blendet mit `1 - ReloadWeight` aus, der halb gespannte Hahn geht dabei stetig wieder herunter.

## Schwächen

- Der Hahn spannt sich "von selbst": Ein Daumen lässt sich mit der starren Hand nicht zeigen.
- Der Hahn ist dunkel vor dunklem Grund und trägt die Bewegung allein schlecht (vor allem in B).
- Heute kommt der Hahn mit dem Rückstoß (0,18 s) zurück; hier bleibt er bis Tick 16 unten. Das ändert vorhandenes Verhalten.
- Beim Nachladen nach dem letzten Schuss geht ein halb gespannter Hahn erst wieder zurück.

## Nicht geprüft

Ton; Gehen/Wippen zusammen mit der Bewegung; Wände (die Waffe wird in einem eigenen Tiefendurchgang gezeichnet, gemessen ist nur der Abstand vom Auge); keine Core-Tests, weil kein Core-Code eingecheckt ist; andere Bildformate als 16:9.

## Dateien und Aufnehmen

- `tabellen.py` schreibt `a.csv`, `b.csv` (43 Zeilen; Drehung, Mündung hoch, Zug, y, x, Hahn-Anteil 1 = abgeschlagen).
- `patch/lokal-fuer-aufnahme.patch`: Tabellenleser, Messprotokoll, vier Szenen `sf-pistole-*` (nur lokal).
- `aufnehmen.sh`, `messen.py <log>`, `film.sh <Rohordner> <aus.mp4>`.
- Ablauf aus dem Wurzelverzeichnis: Patch mit `git apply` anwenden, `dotnet build src/SilverAndAsh.Game`, `python <Probe>/tabellen.py <Probe>/tab`, `bash <Probe>/aufnehmen.sh <abs. Tabelle> <abs. neuer Ordner> sf-pistole-folge sf-pistole-abbruch sf-pistole-puffer sf-pistole-letzter`, danach `git apply -R`.

Für einen Einbau: eigene Tabelle in `ShotGapMotion` (Pistole hat eine andere Haltung als Gewehr und Messer), der Hahn aus der Tabelle statt aus dem Rückstoß, dazu Core-Tests für Reichweite und Bildrand je Zeile.
