# Flächenangriff des Gruftwächters (Issue #1332), Effekt-Probe

Drei Varianten des Bereichsangriffs: Laternenstab auf den Boden, nach der Ankündigung geht ein Lichtring nach außen. Spieler im Umkreis nehmen Schaden, andere Gegner werden geheilt (er selbst nicht). Alles entsteht per Skript: `python flaechenangriff.py` (Blender-Python mit NumPy, Laufzeit etwa 4 Minuten). Das Modell `modell/warden_r6.glb` ist der angenommene Wächter (nur Größenvorlage, ruhende Haltung; die Stampf-Bewegung gehört dem Animationsdesigner).

Gemeinsam: Umkreis 4 m, Ankündigung 72 Ticks (1,2 s), Ring läuft in 24 Ticks (0,4 s, 10 m/s) nach außen, Gesamtdauer 150 Ticks. Verbündeter im Ring bei 2,8 m (rechts), einer bei 6,0 m außerhalb (links, bleibt unberührt). Das Heilzeichen startet, wenn der Ring ihn erreicht (Tick 89), und dauert 54 Ticks (0,9 s). Farben: Messing der Laterne für Schaden, bleiches Salbeigrün bis Weiß (Haut/Knochen-Rampe) für Heilen. Kein Rot.

| | A Lichtring flach | B Fläche und Welle | C Speichenrad |
|---|---|---|---|
| Ankündigung | gestrichelte Linie am Rand, läuft im Uhrzeigersinn | Boden füllt sich von innen mit Raster | acht Speichen und Außenring |
| Auslösung | flaches Band auf dem Boden | 0,55 m hohe Lichtwand | 16 senkrechte Lichtlanzen wandern nach außen |
| Heilzeichen | 3 steigende Funken, Bodenring | 4 Funken in Wendel, Bodentönung | 2 steigende Kreuze |
| Mittlere Bodenhelligkeit im Kreis (Ruhe 57) | Ankündigung +9 %, Auslösung +49 % | +51 %, +109 % | +29 %, +51 % |
| Heilteil, Seitenlänge bei 7 m | 4 px | 4 px | 15 px |
| Wächter-Beine verdeckt (Bildzeilen, 40 über den Füßen, Tick 80) | 13 | 41 | 0 |

Messwerte vollständig in `messwerte.txt`. Der Wächter ist bei 5 m 193 px hoch (854x480).

## Dateien
`blatt_A/B/C.png`: Spielersicht 5 m, 9 Standbilder plus 2-fach-Nahsicht auf den Verbündeten. `clip_A/B/C.gif`: ein Durchlauf, alle 3 Ticks ein Bild. `innensicht_A/B/C.png`: Spieler 2,5 m vom Wächter, also mitten im Ring (Schadenslesung).

## Ehrliche Mängel
- Aus 5 m erreicht der Ring den Spieler nie; die Schadenslesung zeigt nur die Innensicht.
- B ist als Welle am deutlichsten, aber massiv und grell (+109 % Helligkeit), das Gegenteil von „subtiler“. Die Wand verdeckt Beine und Stab.
- A passt am besten zu „subtiler, ohne Glühen“, das Heilzeichen (4 px) ist aber schwach und in der Totalen kaum zu sehen. B hat dasselbe Problem (die Wendel wirkt wie ein Strich).
- C hat das lesbarste Heilzeichen (Kreuz, 15 px), aber die Lanzen sind klobig und der Ring als Fläche fehlt: man liest Speichen, keinen Kreis.
- Alle drei Verbündeten sind graue Kastenfiguren, keine echten Ghul-Modelle; die Heilfarbe gegen Haut-Grün ist daher nur grob geprüft.
- Wächter statisch, Licht der Laterne wird nur heller, nicht geworfen.
