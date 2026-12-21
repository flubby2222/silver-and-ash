# Prüfung Runde 7 (Probestück #977)

Urteil zu Runde 6: „Der Knick sollte nicht existieren. Ist praktisch ein Handgelenk zu viel."

Ursache: In `club_hand.glb` sitzt `arm_forearm` um 53,8 Grad schief zur Manschette `arm_cuff` (gemessen an der Datei). Runde 6 hat den Unterarm
außerdem zur Schulter nachgedreht. Beides zusammen ergab den Knick unter der Manschette.

Änderung (nur im Skript, die Datei bleibt unangetastet): Der Unterarm wird einmal um seinen Drehpunkt in die Verlängerung der Manschettenachse
gedreht und danach starr mit der Manschette geführt; keine Nachführung zur Schulter. Hand und Klinge (`astra2/`, Bahn A3, Spitze im Fadenkreuz) sind unverändert.

| Winkel (Grad), gemessen je Zeile der Bahn (170 Zeilen, 17 Ticks) | Ruhe | Tick 4 | Tick 8 | Maximum über alle Zeilen |
|---|---|---|---|---|
| Unterarm gegen Manschette (Knick) | 0,0 | 0,0 | 0,0 | 0,0 |
| Manschette gegen Hand (Handgelenk, Grenze 15) | 0,0 | 0,0 | 0,0 | 0,0 |

Beides ist 0 aus Bauart (starre Kette). Das Handgelenk gibt es als Gelenk nicht mehr; die Hand sitzt gerade in der Manschette.
Spitze: Ruhe (415,308), Tick 4 (353,357), Tick 8 (427,240) = Fadenkreuz. Armende im Bild: 0 Eckpunkte über alle Zeilen. Kleinster z von Hand/Klinge 0,147 m.

Axt mit Faust (Probe-Stand 1064, `axt_knick.png`): derselbe Messweg ergibt Ruhe 53,8 Grad und in der am weitesten gestreckten Pose (swing 1,0) 72,0 Grad
zwischen Unterarm und Manschette; im Bild ist der Knick dort sichtbar (Ärmel waagerecht, Manschette geneigt).
