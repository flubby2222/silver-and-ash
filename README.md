# Silver & Ash

Ein Ego-Action-Roguelike im Low-Poly-Stil der PS2-Ära: Als Vampirjäger kämpfst du dich mit Silberklinge und Pistole durch ein Vampirschloss – von den Katakomben bis zur Schlosshalle.

> **Status:** Projektstart – noch nicht spielbar. Ziel für v1.0: Anfang Februar 2027.

## Worum es in diesem Projekt geht

Silver & Ash ist ein **Lernprojekt**: Ziel ist es, den Ablauf professioneller Softwareentwicklung mit KI-Unterstützung kennenzulernen – Issues, Feature-Branches, Pull Requests, Code-Review, automatisierte Tests, CI und Releases. Ein fertiges Spiel ist das Nebenziel.

## Technik

- C# / .NET 10
- [Raylib-cs](https://github.com/ChrisDill/Raylib-cs) für Fenster, Eingabe und Darstellung
- Eigene, einfache 3D-Physik
- xUnit für Tests, GitHub Actions für CI

## Dokumentation

- [Entscheidungen](docs/entscheidungen/) – warum das Projekt so ist, wie es ist
- [Glossar](docs/glossar.md) – die eigenen Begriffe des Projekts
- [Changelog](CHANGELOG.md) – was sich pro Version geändert hat
- [Level-Format](docs/level-format.md) – wie man Level baut
- [Release veröffentlichen](docs/release.md) – Schritt für Schritt
- [CLAUDE.md](CLAUDE.md) – Arbeitsregeln für die KI

## Steuerung (geplant)

| Eingabe | Aktion |
|---|---|
| WASD | Laufen |
| Maus | Umsehen / Zielen |
| Leertaste | Springen |
| Shift | am Boden: Ausweichrolle (Dodge, geduckt) · in der Luft: Dash in Laufrichtung |
| W + Shift (in der Luft) | Dash in Blickrichtung, auch schräg nach oben |
| Linke Maustaste | Silberklinge |
| Rechte Maustaste | Pistole (7 Schuss) |
| R | Nachladen (bei leerem Magazin lädt auch ein Schuss nach) |
| Mausrad, 1 / 2 / 3 | Fernwaffe wechseln (bis zu drei Plätze) |
| F | Interagieren (Türen, Kisten), Ausrüstung aufheben: Eine Fernwaffe kommt auf den ersten freien Fernwaffen-Platz (die geführte Waffe bleibt in der Hand), sonst wird sie gegen die geführte Fernwaffe getauscht; eine Nahkampfwaffe wird gegen die geführte Nahkampfwaffe getauscht. Die hergegebene Waffe bleibt am Boden liegen |
| G | Menüseite „Equipment“ (Inventar) an/aus, aus der Kartenseite blättert G dorthin um; nur hier erscheint der Mauszeiger |
| Tab | Menüseite „Map“ an/aus, aus der Ausrüstungsseite blättert Tab dorthin um: links Werte (Leben, Ausdauer, Schaden, Tempo …) und gewählte Boons, rechts die Karte mit betretenen Räumen, ihren Türen (Schloss, Boss-Tür), Kisten, liegen gelassenen Blutphiolen und der eigenen Position; das Spiel läuft weiter, Laufen und Treffer schließen sie nicht |
| N | Ton aus/an |
| F9 | Die letzten 5 Sekunden Spiel als GIF speichern (in `%LOCALAPPDATA%\SilverAndAsh\recordings`, die 20 neuesten bleiben; umbenannte Dateien werden nie gelöscht) |
| X, dann 1–4 oder Klick | Bonus nach einem Stufenaufstieg wählen – das Spiel läuft weiter; mehrere Aufstiege warten und kommen nacheinander; man kann dabei laufen und getroffen werden; X oder Esc schließt die Wahl |
| Q | Blutrausch |
| Esc | Schließt zuerst ein offenes Fenster (Bonus-Wahl, Menü mit Karte und Ausrüstung), sonst Menü: weiter, Einstellungen, zum Titel, beenden (allein steht das Spiel solange still). In den Einstellungen und bei der Frage vor dem Beenden geht Esc einen Schritt zurück |

**Einstellungen** erreichst du vom Titelbild und aus dem Esc-Menü, auf den Seiten Gameplay, Audio und Controls (Reiter anklicken oder Q/E). Solange das Fenster im Hintergrund ist, ist der Ton aus. Zur Wahl stehen: Mausempfindlichkeit, Gesamtlautstärke, Lautstärke der Effekte (alle kurzen Geräusche), Lautstärke der Atmosphäre (die Musik), Lebensbalken über allen Gegnern („Enemy health bars“, ab Werk an; der Rahmen des Bosses bleibt), Schadenszahlen über getroffenen Gegnern („Damage numbers“, ab Werk an), die Minimap („Minimap“, ab Werk an; aus bleibt die Ecke unten links frei), schnelleres Laufen, solange kein Gegner mehr im Level unterwegs ist („Fast walk out of combat“, ab Werk aus), Aufnahme der letzten 5 Sekunden („Clip recorder“: Off, On oder No HUD) und Fenster oder Vollbild. **Links/Rechts** ändert einen Wert in Schritten. Mit der Maus greifst du einen Regler: Ein Klick setzt ihn an die Klickstelle, und solange du die linke Taste hältst, folgt er der Maus nach links und rechts. Ein Klick auf die Zeile „Display“ schaltet zwischen Fenster und Vollbild um. Jede Änderung wirkt sofort. Das Spiel speichert sie lokal in `%LOCALAPPDATA%\SilverAndAsh\settings.json` – kein Spielstand, nichts wird verschickt – und startet beim nächsten Mal genauso. **Aufnahme:** Solange „Clip recorder“ nicht auf Off steht, hält das Spiel die letzten 5 Sekunden als kleine Bilder im Arbeitsspeicher (bei 16:9 etwa 70 MB); erst F9 schreibt sie als GIF nach `%LOCALAPPDATA%\SilverAndAsh\recordings` (die 20 neuesten bleiben). Größe (`clipHeight`, 180 bis 480 Zeilen, Standard 360) und Bilder je Sekunde (`clipFramesPerSecond`, 5 bis 30, Standard 15) stehen nur in der `settings.json`. Mit **No HUD** (`clipWithoutHud`) fehlen im GIF HUD, Fadenkreuz, Boss-Rahmen, Fenster, Hinweise und Meldungen; Waffe, Hand und die Lebensbalken der Gegner bleiben, falls „Enemy health bars“ an ist (ab Werk an). Auf dem Bildschirm bleibt alles; ein Wechsel zwischen On und No HUD leert die gepufferten Sekunden. Fehlt die Datei oder ist sie kaputt, gelten die Standardwerte (volle Lautstärke, Fenster). **Beenden** fragt vorher nach; vorausgewählt ist „Cancel“.

**Run-Statistik:** Jeder Durchlauf (Tod, Sieg oder Abbruch) landet als eine Zeile in `%LOCALAPPDATA%\SilverAndAsh\runs.log`, z. B. `2026-11-15 18:40:12 | won | seed 123 | 12:34 | ghouls 31 | bats 9 | dealt 4210 | taken 380 | level 6 | rooms 9/9 | silver 142 | gorm slain 1:23 | ticks 45264 | room boss/great-hall.txt`. Auch das bleibt auf dem eigenen Rechner. Die Spielzeit wertet `tools/spielzeit.ps1` aus ([docs/balancing.md](docs/balancing.md#spielzeit-ablesen-963)).

## Rechte

© 2026 flubby2222 – alle Rechte vorbehalten. Der Code ist öffentlich einsehbar, damit man die Entwicklung mitverfolgen kann; Verwenden, Kopieren, Verändern oder Weitergeben (Code, Assets, Spiel) ist ohne schriftliche Erlaubnis nicht gestattet. Details in [LICENSE](LICENSE).
