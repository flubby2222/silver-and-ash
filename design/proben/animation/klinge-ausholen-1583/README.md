# Silberklinge: weiter ausholen, neue Hand (#1583)

Probe des Animationsdesigners vom 2026-12-25, kein Einbau. Wortlaut aus dem Spieltest 0.14.0: „aufladung kaum erkennbar – Weiter ausholen“, „Dolch hand sieht funky aus - rework“.

- `modell/`: Klinge mit neuer Hand (`klinge_faust.glb`, 1 370 Dreiecke) und Ärmel (`klinge_aermel.glb`, 184), Textur unverändert aus `blade_fist.glb`.
- `skripte/hand.py`, `aermel.py`, `bauen.py`: Modell; `ansichten.py`: Nahbilder; `messen.py`: Durchdringung (mit `--gegenprobe`).
- `skripte/haltungen.json`: alle Haltungen beider Fassungen (`huefte` = A, `schulter` = B); `pruefe.py`: jede Phase je Vierteltick; `vorschau.py`: Phasen ohne Spiel.
- `skripte/probe.patch`: hängt die Probe in das Spiel (nur lokal, über `KLINGE_HALTUNGEN` und `KLINGE_FASSUNG`), Stand `3e941a80`.
- `skripte/foto/`, `drehen.sh`, `film.sh`, `pruefblatt.sh`: Szenen, Film und Prüfblätter.
- `runde1/`: Filme, Phasenblätter und Nahbilder der Hand.

Bauen: `blender --background --python skripte/bauen.py -- <Ausgabeordner>`.
