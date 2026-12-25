# Archiv: Türen vor #1574

`door.py` und `boss_portal.py` sind die Fassungen aus `tools/models/`, Stand `b84d1561` auf `main`. Sie bauten Holztür, Eisentür
und Bosstor mit bis zu 768 Dreiecken je Flügelpaar und 1 878 im Rahmen des Bosstors; über dem Richtwert von 400 entfielen sie.
Die Modelle dazu liegen in `design/archiv/modelle/tueren-vor-1574/`, dazu das Fallgitter mit den 5 cm tiefen Querbändern und
seine Führungsringe bei ±0,07 m. Heute bauen beide Skripte mit `tools/models/tuer_bauen.py`.

Allein laufen sie hier nicht: Sie brauchen `psx.py`, `pillar_kit.py` und die Palette-Bausteine aus `tools/` neben sich.
