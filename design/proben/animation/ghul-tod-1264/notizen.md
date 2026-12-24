# Tode des Ghuls (#1264), eingebaut mit #1480

Drei Fassungen, beide Ghule: **Astra**, **A „letzter Griff“** und **B „weggeschlagen“**. Abgenommen am 2026-12-23 („Die Goulanimationen sind so abgenommen.“, Kommentar in #1264).

## Was hier liegt

| Datei | Inhalt |
|---|---|
| `runde3/vergleich_astra_a_b.mp4`, `…_zeitlupe.mp4` | die drei Fassungen im Vergleich (Urteil „Können wir alle drei einbauen?“) |
| `runde4/tod_an_der_wand.mp4` | Tod an der Wand, vorher und nachher (Teil der Abnahme) |
| `einbau/tode_im_spiel.mp4` | die Tode im Spiel nach dem Einbau: freier Raum, an der Wand entlang, Kopf zur Wand |
| `runde3/messung.txt`, `runde4/messung.txt` | Messwerte je Lauf, Grenzen der Messung |
| `koerperdaten.py` | schreibt `GhoulDeathBody.cs` (Drehpunkte und Hüllpunkte) aus den beiden Modellen |

## Was auf dem Arbeits-Branch bleibt

Der Löser, der die Fälle gerechnet hat, das Mess-Programm (`messung/`), die Skripte der Filme und alle Zwischenstände liegen auf `chore/ghul-tod-probe-1264`. Das Spiel braucht sie nicht: Es liest nur `assets/models/ghoul_deaths.bin` (dort `runde3/ghoul_deaths.bin`, Commit e6f5e8ba).

## Wann die Tabelle neu gerechnet werden muss

Wenn sich an `ghoul.glb` oder `ghoul_strong.glb` ein Drehpunkt oder die Länge eines Teils ändert. `GhoulDeathPlayTests.The_body_the_falls_reckon_with_is_the_one_of_the_models` wird dann rot. Weg:

1. Auf dem Arbeits-Branch die neuen Modelle einspielen, `koerperdaten.py` laufen lassen, dann
   `dotnet run -c Release --project design/proben/animation/ghul-tod-1264/messung -- --tabelle <Datei>` (rechnet alle 257 Starthaltungen, das dauert lange).
2. Die Datei als `assets/models/ghoul_deaths.bin` übernehmen, hier `python design/proben/animation/ghul-tod-1264/koerperdaten.py` und `python tools/models/checksums.py` ausführen.

## Abweichung vom Probe-Einbau

Im letzten lebenden Bild steht ein Fuß bis 12 mm im Boden. Die Probe hob ihn im ersten Bild des Falls auf 0; der Oberschenkel sprang dabei um 3,5 bis 9,4 mm. Im Spiel kommt der Fuß über 12 Ticks heraus (`GhoulDeathPlay.Stand`). Die Fälle selbst sind unverändert.

## Offen

- **Stufen:** Der Weg aus dem Stein kennt keine Bodenhöhen; an einer Stufe von 0,25 m steckten Glieder bis 253 mm darin. Heute hat keine Raumvorlage eine Stufe.
- **Portalsteine, Kisten, andere Leichen und Spieler** kennt er auch nicht.
- **Vorspringende Ecke:** bis 67 mm Rest, wenn die Ecke zwischen zwei Hüllpunkte fällt.
