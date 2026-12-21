# Bewegung zwischen zwei Schüssen (Issue #1146), Probe

Nur Probe, nichts im Spielcode. Die Bewegung hängt am Fortschritt der Wartezeit (`1 - Cooldown.RemainingFraction`, 1 = bereit) und wird als Tabelle (eine Zeile je Tick) additiv auf Rückstoß/Wurf gelegt, mit `(1 - ReloadWeight)` gewichtet. Anfang und Ende der Tabelle sind Nullausschlag: kein Sprung am Start (Rückstoß/Wurf laufen unverändert), keiner am Ende (Ruhehaltung) und keiner beim Übergang ins Nachladen (die Gewichtung blendet aus, während das Nachladen einblendet). Abbruch und Puffer ergeben sich aus `Cooldown.PutAway`: Abbruch setzt die Wartezeit voll zurück, also beginnt der Fortschritt bei 0; Puffer lässt die Waffe bereit, also steht die Tabelle am Ende (Nullausschlag), keine Bewegung.

## Zeiten (60 Ticks je Sekunde; Dauer = Abklingzeit aus balance.json)

Gewehr, 84 Ticks (1,4 s):
- Tick 8-22 Nachfassen: Hand 20 mm tiefer, 22 mm zurück, Laufmündung 4 Grad nach unten, Rolle 5 Grad; weich ein, Plateau bis 30, weich aus bis 44.
- Tick 38-58 Ruck der Hand: 16 mm zurück, Anheben 2,5 Grad, Rolle -3 Grad.
- Tick 40-48 Hahn kippt 0 -> 30 Grad (schnell), ab Tick 66 über 14 Ticks zurück auf 0.
Wurfmesser, 60 Ticks (1,0 s), über dem Wurf (der bis Tick 40 läuft):
- Tick 14-52 Nächstes Messer greifen: Hand 30 mm tiefer, 12 mm nach rechts, 10 mm zurück, Neigung +10 Grad, Gierung -6, Rolle -14, weich ein/aus.
- Tick 40-58 kleiner Zug: Hand 8 mm hoch, Fächer +3 Grad (Fächer bleibt über 16 Grad), Rolle +5.
Unterscheidung vom Nachladen: Nachladen senkt die Hand um etwa 50 mm über 150 Ticks (Gewehr) bzw. nimmt sie aus dem Bild (Messer); die Zwischenbewegung bleibt im Bild und kleiner.

## Dateien
- `schussfolge-gewehr.mp4`, `schussfolge-messer.mp4`: je vier Fälle nacheinander (folge, abbruch, puffer, letzter Schuss mit Übergang ins Nachladen), erst Echtzeit, dann Zeitlupe (x2,5 langsamer), je 0,4 s Standbild dazwischen.
- `streifen-*.png`: Bildstreifen (Gewehr folge alle 7 Ticks ab Tick 14, Messer folge alle 5 Ticks ab 12, Gewehr letzter alle 10 Ticks).
- `tabellen.py` erzeugt `tab/gewehr.csv`, `tab/messer.csv`; `aufnehmen.sh`, `film.sh`, `kalibrierung.py` (Achsen einzeln ausschlagen, nicht mehr nötig).
- `patch/lokal-fuer-aufnahme.patch`: die lokalen, nicht eingecheckten Änderungen unter `src/` (Tabellenleser, Szenen, `WaitProgress`, verstecktes Fenster für `--clip`).
- Aufnehmen: Patch anwenden, `dotnet build src/SilverAndAsh.Game`, `bash aufnehmen.sh <tab> <abs. neuer Ordner> sf-gewehr-folge ...`, `bash film.sh <Ordner> gewehr out.mp4`. Neues Werkzeug: `tools/animation/bildstreifen.py`.

## Offen / nicht geprüft
- Handgelenkswinkel gegen Manschette nicht gemessen; nur im Bild gesehen. Ärmel am Gewehr liegt meist außerhalb des Bilds.
- Rest-Foto-Prüfer (`waffenhaltung_pruefen.py`) nicht gelaufen: die Ruhehaltung ist unverändert (Tabelle endet bei Null).
- Hahn geht am Ende wieder auf 0 zurück (Ruhehaltung des Modells), das liest sich als Entspannen; besser wäre ein gespannter Hahn als Ruhe (Modelländerung/Core nötig).
- Sprünge je Tick nicht numerisch ausgewertet, nur im Bildstreifen. Der Messer-Fall `letzter` zeigt im Film den Übergang ins Nachladen nur grob; Durchstiche in den Bildern nicht gesehen.
