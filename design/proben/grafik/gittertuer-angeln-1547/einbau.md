# Gittertür mit Kloben und Band (#1547): was der Einbau (#1006) wissen muss

Ersetzt im [`einbau.md` der Bewegung](../../animation/gittertuer-1539/einbau.md) die Absätze zur Drehachse und zum Modell. Zeiten, Winkel und Schloss der Fassung A bleiben.

- **Modell:** `modell/gittertuer.glb` (Skript `gittertuer.py`, 692 Dreiecke statt 428, Texturgröße und Farben wie Runde 1). Kein Teilen mehr nötig.
- **Drehachse:** senkrecht durch x 0,835, z -0,07 (Außenkante des Flügels, 2,5 cm hinter seiner Rückseite). Die Knoten `leaf` und `pintle` tragen diesen Drehpunkt.
- **Knoten:** `leaf` (Flügel mit Bändern und Augen) und `lockcase` drehen um die Achse; `bolt` zieht zusätzlich 0,13 m nach +x zurück; `bail` und `padlock` fallen wie in #1539; **`pintle` bewegt sich nie** (Zapfen, Kloben, Mauerplatte).
- **Kein Hängen:** Ein Kippen des Flügels (Fassung B) würde das obere Auge 1 cm vom Zapfen heben.
- **Nachmessen:** `GateOpeningProbeTests` (Probecode auf diesem Branch) schreibt `messung.txt`. `ansichten.py` und `filme.sh` bauen die Bilder und Filme neu.
- **Probecode** in `SilverAndAsh.Core` und `.Game` (Commit „NICHT FÜR MAIN“ aus #1539, hier um die neue Achse und den Knoten `pintle` ergänzt) kommt nicht auf `main`; `SA_GATE_OLD=1` zeichnet den Stand vorher.
