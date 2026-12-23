# Messwerte (#984)

Stand 2026-12-23, Spielstand Runde 9 von #1379. „Heute“ = `assets/models/whip_*.glb`, „neu“ = dieser Ordner. Radien im Spielmaß.

| Größe | heute | neu |
|---|---|---|
| Dreiecke Ruhe / Schlag (W1, bis 1500) | 1200 / 1200 | 1388 / 1356 |
| Dateigröße Ruhe / Schlag (Byte) | 109 572 / 108 868 | 137 920 / 115 752 |
| Textur (W2, W3) | 128 × 128 | 128 × 128, 12 Farben, 0 palettenfremd |
| Offene Kanten | 0 | 0 |
| Hals am Ansatz, Radius | 15,0 mm | 17,0 mm |
| Dickste Stelle von Glied 1, Datei Ruhe | 26,9 mm (+79 % gegen den Hals) | 17,0 mm am Ansatz (0 %) |
| Dickste Stelle von Glied 1, Datei Schlag | 39,0 mm | 24,6 mm |
| Seil zu Hals bei vollem Schlag (gezeichnet mit 0,84–0,89) | 2,2- bis 2,3-fach | 1,2- bis 1,3-fach |
| Seil zu Hals kurz nach dem Loslassen (gezeichnet mit 0,36) | 0,94-fach | 0,52-fach |
| Knick am ersten Gelenk, Ruhe | 63 Grad | 0 Grad (27 Grad laufen als Bogen durch Glied 1) |
| Knick am ersten Gelenk, voll geladen | 94 Grad | 33 Grad |
| Verschiebung der 14 Drehpunkte (Reichweite) | – | 0,0000 mm |

- Winkel und Zeichendicke stammen aus dem laufenden Spiel (Lage jedes Glieds je Bild mitgeschrieben), nicht aus der Datei.
- Glied 13 ist in der Ruhe-Datei 0,6 mm weiter von der Geraden entfernt als heute, weil es jetzt gebogen ist; Glied 1 bis 10 sind dünner.
- Griff unter dem Silber, Haltung, Hand, Bewegungen und Dolch sind unverändert.
- Nachrechnen: `uebergang.py` baut, `pruefen.py` misst und rendert, `blatt.py` setzt die Spielbilder zusammen.
- Variante mit Wülsten ab Glied 5: `PEITSCHE_GLATT=4 PEITSCHE_VOLL=9` (1508 / 1476 Dreiecke, in Ruhe über der Grenze).
