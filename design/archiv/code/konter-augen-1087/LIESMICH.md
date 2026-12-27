# Archiv: rotes Leuchten der Augen als Ankündigung, erste Fassung des Konters (#1087)

Alle Dateien sind unverändert vom Stand `bf57262f` (Branch `feat/konter-1087`), als `.txt`, damit sie niemand baut.

| Datei | Woher | Was darin steckt |
|---|---|---|
| `GhoulEyes.cs.txt` | `src/SilverAndAsh.Core/Presentation/` | stufenweises rotes Glimmen der Ghul-Augen während des Ausholens |
| `GhoulEyesTests.cs.txt` | `tests/SilverAndAsh.Core.Tests/Presentation/` | die Tests dazu |
| `GhoulViews.cs.txt` | `src/SilverAndAsh.Game/Rendering/` | zeichnete das Glimmen (Augen-Texturen je Stufe) |
| `BatViews.cs.txt` | `src/SilverAndAsh.Game/Rendering/` | färbte die ganze Fledermaus vor dem Spucken rot |
| `CryptWardenViews.cs.txt` | `src/SilverAndAsh.Game/Rendering/` | wechselte beim Gruftwächter auf das Bild mit rotem Auge |
| `CryptWardenReactions.cs.txt` | `src/SilverAndAsh.Core/Presentation/` | `HasRedEye`: wann das rote Auge galt |
| `CounterTests.cs.txt` | `tests/SilverAndAsh.Core.Tests/Gameplay/` | Tests der ersten Regel: Konter während der ganzen Ankündigung, mit Schonzeit |
| `DoomedEnemiesTests.cs.txt` | `tests/SilverAndAsh.Core.Tests/Presentation/` | darin zwei Tests des roten Leuchtens beim Todesschlag |

**Warum ersetzt:** Urteil des Menschen vom 2026-12-26: Der Zeitraum für den Konter war zu lang, die Schonzeit störte, und
statt des Leuchtens soll „ein kurzes aufblitzen in sternform“ zu sehen sein.

**Was jetzt gilt:** `CounterWindow` (Regel), `CounterStar` und `CounterStarView` (Bild), geprüft in `CounterTests`. Das Bild
des Gruftwächters mit rotem Auge liegt weiter unter `assets/`, das Spiel lädt es nicht mehr.
