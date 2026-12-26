# Keule und Peitsche: alte Hand, alter Schlag, alte Aufladung

**Woher:** `Core/Presentation` (`WhipPose`, `HandsMotion`), `Game/Rendering` (`WeaponViews`), `tools/models`, `tools/hud` und die
Tests dazu, jeweils die ganze Datei im Stand vor dem Umbau.

- `WhipPose.cs`: die Schlaufe, die beim Aufladen um den Griff wirbelt (`Whirl…`), das Durchhängen auf dem Rückweg (`SagDegrees`)
  und der Wechsel zwischen Ruhe- und Schlagdatei mitten im Schlag (`ShowsStrike`).
- `HandsMotion.cs`, `WeaponViews.cs`: Keule und Peitsche in der Manschette `club_hand.glb`, am Griff geknickt, mit dem Schwung der
  Klinge.
- `club.py`, `whip.py`, `drop_waffen.py`, `hud_peitsche.py`: Modelle, Beute und HUD-Zeichen vor der Waffenpalette (#1476);
  `hud_peitsche.py` hängt das Zeichen neu an die Atlanten an, die heutige Fassung ersetzt es an seinem Platz.
- `tests/`: die Tests, die diese Haltung und diese Schläge beschrieben.

Nichts davon wird kompiliert.

**Warum weg:** Der Mensch hat die Haltung im Spiel beanstandet und die neue Hand mit eigenen Schlägen als Probe abgenommen (#1379,
Runde 9, 2026-12-23): „Ja, beide passen“. Dazu gehören das Peitschen-Modell aus #984 und die Aufladung aus #983, Fassung A.

**Abgeschrieben aus Commit:** `6726f92c` (`main`).

**Beim Wiederverwenden zu beachten:** Die Modelle dazu liegen unter `design/archiv/modelle/keule-peitsche-vor-1379/`. `ClubBend` und
`MeleeGrip` gibt es im aktiven Code weiter: Aus dieser alten Haltung wird die Schnur der Peitsche gezielt
(`WhipPose.LashReference`).
