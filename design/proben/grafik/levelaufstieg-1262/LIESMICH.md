# Probestück #1262: Levelaufstieg (Werte, Erhalt, Auswahl)

Drei Entwürfe für den Levelaufstieg-Bildschirm neben dem heutigen Fenster. Nur Bild, kein Einbau, kein Klang. Keine Änderung am Spielcode.

## Aufruf

    "D:\Program Files\Blender Foundation\Blender 5.3\blender.exe" --background --python levelaufstieg.py -- <Ausgabeordner, absolut>

Bausteine (Schrift, Silberfassung, Pfeile, PNG-Ein-/Ausgabe): `tools/design/hud_blatt.py`, aus dem Skript der Gegenstandskarte (#1311) herausgelöst.
Grundbilder in `basis/` sind echte Fotos (Debug-Fassung, `--photo hud-calm` und `--photo hud-skillpoint`, je 854x480 und 1920x1080).

## Dateien (`bilder/`)

- `vergleichsblatt.png` (heute + A + B + C, 854), `vergleichsblatt-spaet.png` (Stufe 5 -> 6 mit Skillpunkt)
- `heute-854.png`, `heute-1920.png`, `A-854.png`, `A-1920.png`, `B-...`, `C-...`; `*-spaet-854.png` für den Spätfall
- `streifen-<A|B|C>-erhalt.png`: sechs Bilder des Moments "Punkt erhalten" (t = 0; 0,12; 0,3; 0,5; 0,9; 1,4 s), `streifen-<v>-fenster.png`: Fenster geht auf / offen
- `C-ohne-zielen-854.png`: Entwurf C, bevor auf eine Karte gezielt wird
- `verdeckt.txt`: Anteil der Bildfläche, den das Fenster verdeckt

## Die Entwürfe

- **A Spalte:** Werte als Silbertafel links (STATS), die drei Segen als Karten rechts, Kopfband mit Stufe 0 -> 1. Gezielte Karte golden, Zeilen der Tafel zeigen Vorher -> Nachher.
- **B Karte:** eine einzige Silberkarte (Stil C1): goldenes Kopfband, Werte als Tabelle, die drei Segen als Kacheln darunter. Schmalste Fassung, nimmt am wenigsten Bild.
- **C Zielen:** Segen als große Karten oben, alle Werte als Streifen darunter; Pfeile erscheinen erst, wenn man auf eine Karte zielt (vorher nur die Hinweiszeile).

## Werte und Auslegungen

- Quelle: `CharacterSheet.cs`, `balance.json` (Klinge 40, Pistole 35, 100 Leben, 6 m/s), `Boon.cs`/`BoonTexts.cs` (+5 Leben, +5 % Regeneration, +5 % Schaden, +2,5 % Erfahrung). Hauptfall = Foto-Szene: Stufe 0 -> 1, 75/100 Leben, kein Segen.
- Das heutige Fenster ist ein **Nachbau** von `BoonWindow.cs` (Fensterpixel, Größen 32/20/18/16), weil es keine Foto-Szene für das offene Fenster gibt.
- Skillpunkt-Zeile nur im Spätfall (Stufe 6, jede dritte Stufe): Auslegung, Skills gibt es noch nicht.
- Im Spätfall steht im HUD-Foto im Hintergrund noch "1" (Foto-Grund ist Stufe 1).
- Neu gezeichnet und nicht im Atlas: Herz, Ausdauerbalken (Segen-Zeichen), Pfeil; Gold bleibt Erfahrung und Hinweis, Rot nur im Herz-Zeichen.
- Der Schein am Rand folgt `ScreenEffects` (Gold 214,170,64, Band 6 %), die Blitze am HUD-Kasten und die Strahlen in C sind Vorschläge.

## Runde 2: A gespiegelt (Auswahl des Menschen)

Segen-Karten links, Stat-Tafel rechts, Kopfband darüber, Zeiger-Raute an der gewählten Karte rechts. B und C sind aus dem Skript-Lauf entfallen (Code bleibt im Skript); `bilder/` zeigt nur HEUTE und A gespiegelt (`vergleichsblatt*.png`, `A-*-854/1920.png`, `streifen-A-*.png`). Die Wertezeilen stehen jetzt in Schriftstufe 2 (14 px hoch statt 7), die Tafel ist dafür breiter und wird aus dem breitesten Wertepaar berechnet; die Segen-Beschreibung auf den Karten bleibt Stufe 1.
