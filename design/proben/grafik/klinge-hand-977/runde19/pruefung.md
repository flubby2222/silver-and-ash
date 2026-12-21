# Runde 19 – Echtes Vorher/Nachher

- Fehler in Runde 18 gefunden: Das Spiel prueft die Modelle gegen models.sha256; die in Runde 18 kopierten Dateien stimmten nicht mit der Pruefsumme ueberein, die Bilder zeigten deshalb nicht das neue Modell (PSNR 68 dB). Jetzt: checksums.py vor jedem Bau, Vorher = Modelle aus 78f67c53 (alt/), gleiche Kamera.
- Vorher-Befund (naht_nah.png, rot eingekreist = die um 0,064 m nach hinten gezogenen Kragen-Dreiecke): zwischen Kragen und Aermel sitzt ein brauner Handschuh-/Faust-Block frei sichtbar in der Luecke (Seite und oben deutlich, aus der Ich-Sicht als Fleck am Kragen).
- Nachher: Kragen sitzt wieder am Aermel (Runde 10), nichts verdeckt oder gedehnt. Handschuh-Stulpe (hilt, Ruecken) wird ab 0,016 m vor der Muendung radial auf r 0,028 verjuengt (kleiner als der kleinste Mundring 0,031) und bei s = 0,002 m abgeschnitten. Skriptpruefung: 48 Handschuh-Ecken zwischen Muendung und Schnitt, 0 ausserhalb der Huelle, groesster Radius 0,034.
- Bildmessung im eingekreisten Bereich vorher/nachher (mittlere Abweichung 0-255): ich 51,6, Seite 32,7, oben 56,1.
- Restmangel: In der Ansicht von oben bleibt ein spitzer Zipfel der verjuengten Handschuh-Rueckseite sichtbar (Ich-Sicht und Spiel zeigen ihn nicht).
