# Silberklinge #977 · Runde 6: Arm und Lage der Axt aus dem Probe-Stand #1064

Runde 5 glich gegen den Axtarm von `main` ab (Ruhedrehung 90 Grad). Das aktuelle Axtmodell ist `probe/axt-faust-ingame-1064` (Stand 698cdda4): Die Axt sitzt dort ohne Biegen und ohne Ruhedrehung, der Ärmel `club_hand.glb` steht als `Blade(0,0,0)` plus `AxeFistShift` (-0,10 / -0,04 / 0 m, Kameraraum). `WeaponPose.cs` des Stands wird im Skript auf diese Werte geprüft.

## Größe geprüft (Foto-Modus)
Foto `axe-rest` aus dem gebauten Probe-Stand (nur lesend, Ausgabe nach `tmp/`) gegen die Posenrechnung im selben Render-Weg: Manschette liegt an derselben Stelle und hat dieselbe Größe (`arm_abgleich.png`, links Foto, Mitte Rechnung). Die Größe von Runde 5 (etwa halb) kam vom falschen Axtstand, nicht von der Rechnung.

## Fassung A (wörtlich)
- Arm: `arm_cuff` und `arm_forearm` aus `club_hand.glb` (Axtarm), Manschette in Ruhe exakt auf der Axtpose (Abweichung 0). Unterarm dreht wie im Spiel zur Schulter (`ForearmTurn`, `BladeShoulder`), Ruhe des Unterarms = Axtpose.
- Hand, Klinge, Griff aus `astra2/` unverändert, starr in der Manschette (zentriert, kein Spalt).
- Stoßbahn: Tabelle A3 der Runde 4, als Ganzes um die Ruhe-Verschiebung der Manschette (Runde 4 -> Axt) versetzt (Verschiebung -0,134 / 0,031 / -0,083 m, Drehung 24,4 Grad). Zeitverlauf A3 unverändert. Spitze Tick 8 im Fadenkreuz (427, 240) durch Nachführung der Stoßbahn: Kipp -14,4, Gier -25,3 Grad und Handhub 0,10 m, alles mit dem Stoß eingeblendet (Ruhe unberührt). Ohne Nachführung läge die Spitze bei (485, 281).

## Messwerte
- Klinge gegenüber Runde 4: Ruhe 24,3 Grad, Tick 4 24,0, Tick 8 3,6. Gegenüber Runde 5 (Ruhe): 81,5 Grad (Runde 5 stand wegen der falschen Axt fast senkrecht).
- Klingenrichtung (Kamera): Ruhe (0,43 / 0,05 / 0,90), Tick 8 (0,26 / 0,31 / 0,92).
- Spitze: Ruhe (415, 308), Tick 4 (353, 357), Tick 8 (427, 240).
- Winkel Handachse zu Unterarm: Ruhe 53,8 Grad, Tick 4 59,4, Tick 8 36,2, größter Wert 59,5.
- Armende in keinem der 170 Zeilen im Bild; kleinster Abstand Hand/Klinge zur Kamera 0,147 m.

## Was nicht passt
- Der Winkel zwischen Manschette und Unterarm (54 Grad) liegt in der Armdatei selbst; die Axt verdeckt ihn mit der Faust. Mit diesem Arm bleibt er auch bei der Klinge, weit über den 15 Grad der Art-Bible-Richtwerte. In Runde 4 war er derselbe.
- Die Nachführung ist groß (Gier -25 Grad), weil die Hand 13 cm weiter links und 8 cm weiter hinten sitzt als in Runde 4.
- Fassung B (Hand gerade zum Unterarm) habe ich nicht gebaut: Sie verlangte, die Manschette gegen den Arm zu drehen oder den Arm zu ändern, also etwas Eigenes.
