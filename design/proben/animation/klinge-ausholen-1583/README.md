# Silberklinge: weiter ausholen, neue Hand (#1583)

Probe des Animationsdesigners vom 2026-12-25. Angenommen („Passt“ zur Klinge, „Ausholen A“ zur Bewegung) und eingebaut: `assets/models/blade_fist.glb`, `blade_fist_hand.glb` und `blade_whole.glb` waren byte-gleich mit `modell/` (seit #1657 tragen Klinge und Faust eine neue Textur, siehe `design/proben/grafik/klinge-textur-1657/`), die Haltungen stehen in `BladeThrust.cs`. Wortlaut aus dem Spieltest 0.14.0: „aufladung kaum erkennbar – Weiter ausholen“, „Dolch hand sieht funky aus - rework“.

- `modell/` (Runde 2): `klinge_faust.glb` (neue Klinge mit Hand, 1 488 Dreiecke), `klinge_aermel.glb` (184), `klinge_ganz.glb` (Waffe allein, 270, Knoten `sword` und `hilt` wie `blade_whole.glb`), `klinge.png`. Der Stand der Runde 1 steht in Commit `f8d698ae`.
- `skripte/klinge.py`: die Waffe selbst (Klinge, Parierstange, Griff, Knauf, Textur); läuft vor `bauen.py`.
- `skripte/hand.py`, `aermel.py`, `bauen.py`: Modell; `ansichten.py`: Nahbilder; `messen.py`: Durchdringung (mit `--gegenprobe`).
- `skripte/haltungen.json`: alle Haltungen beider Fassungen (`huefte` = A, `schulter` = B); `pruefe.py`: jede Phase je Vierteltick; `vorschau.py`: Phasen ohne Spiel.
- `skripte/probe.patch`: hängt die Probe in das Spiel (nur lokal, über `KLINGE_HALTUNGEN` und `KLINGE_FASSUNG`), Stand `3e941a80`.
- `skripte/foto/`, `drehen.sh`, `film.sh`, `pruefblatt.sh`: Szenen, Film und Prüfblätter.
- `runde1/`: Phasenblätter und Hand vorher/nachher. Filme und Nahbilder der Hand bleiben auf dem Branch `chore/klinge-ausholen-1583`.

- `runde2/`: neue Klinge vorher/nachher, Nahbild, Kartenbild, Phasen und Film (`skripte/film2.sh`).
- `einbau/spiel-vorher-nachher.jpg`: dasselbe im fertigen Spiel (Szene `stab-hit` aus `skripte/foto`, aufgeladener Stich), oben `013a1d65`, unten der Einbau; das Aufblitzen kommt jetzt mit dem Einschlag.

Urteil zur Runde 1: „Ausholen A Das dolch Model sollte überholt werden“ – gebaut wird Fassung A (`huefte`).

`skripte/tabelle.py` liest die alte Tabelle aus `BladeThrust.cs`; `haltung.py` und `pruefe.py` brauchen sie und laufen deshalb nur auf dem Stand vor dem Einbau (Commit `013a1d65`), `probe.patch` ebenso. Leder und Ärmelstoff kommen aus der archivierten `design/archiv/modelle/blade_fist.glb`.

Bauen: `blender --background --python skripte/klinge.py -- <Ausgabeordner>`, danach `skripte/bauen.py` mit demselben Ordner.
