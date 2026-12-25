# Archiv: Türen vor #1574

`door.py` und `boss_portal.py` sind die Fassungen aus `tools/models/`, Stand `b84d1561` auf `main`. Sie bauten Holztür, Eisentür
und Bosstor mit bis zu 768 Dreiecken je Flügelpaar und 1 878 im Rahmen des Bosstors; über dem Richtwert von 400 entfielen sie.
Die Modelle dazu liegen in `design/archiv/modelle/tueren-vor-1574/`, dazu das Fallgitter mit den 5 cm tiefen Querbändern und
seine Führungsringe bei ±0,07 m. Heute bauen beide Skripte mit `tools/models/tuer_bauen.py`.

Allein laufen sie hier nicht: Sie brauchen `psx.py`, `pillar_kit.py` und die Palette-Bausteine aus `tools/` neben sich.

## Stufen im Bogen des Bosstors und alte Türfarben

Unveränderte Abschriften aus `main`, Stand `e974991f`. Nichts davon wird kompiliert: Zu keinem Projekt gehört dieser Ordner.

- `BossPortal.cs` (früher `src/SilverAndAsh.Core/World/`): Über dem Bogenansatz stand der Stein in vier Stufen
  (`ArchFrom` 0,5, 0,3, 0,095 und 0 m vor der Türebene, `ArchNormal(across, up)` ohne Schräge). Seit #1574 läuft das Modell
  dort als gerade Schräge, und der Trefferkörper folgt ihr.
- `BossPortalTests.cs` (früher `tests/SilverAndAsh.Core.Tests/World/`): darin der Strahltest zu den Stufen,
  `A_ray_along_the_passage_above_the_springing_hits_the_face_of_a_run_with_the_normal_back_along_the_passage`, samt seinen fünf
  Fällen, dazu die Maße und Ecken der Bogenstufen und der gebauten Deckplatte. An seiner Stelle prüft heute
  `A_ray_along_the_passage_above_the_springing_hits_the_splay_with_its_slanted_normal` die Schräge.
- `BossPortalBlockTests.cs` (derselbe Ordner): darin die Zeilen `arch run 1` bis `arch run 4`.
- `EnvironmentPaletteTests-Auszug.cs`: die Farbreihen der alten Türen, darunter `Tür Glut`, `Bosstor Holz` und
  `Bosstor Eisen`, die kein Modell mehr benutzt.

Zum Zurückholen: `git show e974991f:<früherer Pfad>`. Die Stufen passen nur zu den alten Rahmen in
`design/archiv/modelle/tueren-vor-1574/`.
