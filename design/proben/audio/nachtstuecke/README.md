# Nachtstücke (Astra, 2026-12-17)

Drei Musikstücke, von Astra (Codex) per Synthese-Skript gebaut. Der Mensch hat sie nach einer Nachbesserung abgenommen (2026-12-17, wörtlich: „Astra hörprobe hat 3 stücke gebaut. nach einmal nechbessern habe ich sie abgenommen.“).

## Angenommener Stand

| Stück | Datei | Skript |
|---|---|---|
| Die versunkene Kapelle | `sanfter/01-die-versunkene-kapelle.ogg` | `bauen_sanfter.py 1` |
| Sieben Schlüssel | `02-sieben-schluessel.ogg` | `bauen.py 2` |
| Jagd im Ascheregen | `sanfter/03-jagd-im-ascheregen.ogg` | `bauen_sanfter.py 3` |

## Runden

- **Runde 1** (`bauen.py`): alle drei Stücke. Stück 2 blieb unverändert.
- **Runde 2** (`bauen_sanfter.py`): Stück 1 mit zurückgenommener heller Attacke der Tasten-Stimme (−3,8 dB, Tiefpass 1120 Hz), Stück 3 mit leiserer, dunklerer Asche-Stimme (−2,8 dB, Tiefpass 450 Hz) und leiserem Bass (−1,6 dB).

Die Fassungen der Runde 1 von Stück 1 und 3 liegen nicht im Repository; `bauen.py 1` und `bauen.py 3` erzeugen sie neu. Die Skripte brauchen die Bausteine aus `../runde31`, `../runde38` und `musik_klang`/`synth`.

Noch nicht im Spiel; der Einbau braucht ein eigenes Issue.
