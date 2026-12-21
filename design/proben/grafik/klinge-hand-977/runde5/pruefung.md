# Silberklinge #977 · Runde 5: Armdrehung der Axt

Hand, Klinge, Griff aus `astra2/` unverändert (wie Runde 4), Arm aus `blade_hand.glb` unverändert; Manschette und Hand sitzen wie in Runde 4 zueinander (zentriert im Mund, kein Spalt).

## Was neu ist
Die Manschette steht in Ruhe exakt wie bei der Axt im Spiel: Matrix `Biegung * Ruhedrehung * Griff` aus `WeaponPose.MeleeSleeve` (`vorlage/axt_haltung.py`, gegen den Code geprüft). Der Unterarm dreht wie im Spiel (`ForearmTurn`, Schulter `BladeShoulder`). Die Manschetten beider Modelle sind eckpunktgleich (Abweichung 0,0 m), der Drehpunkt ist derselbe. Über den Stoß blendet die Ruhedrehung wie bei der Axt aus (Gewicht aus dem Vorschub der A3-Tabelle: Ausholen mit Ruhedrehung, Ausblenden in Tick 5 bis 7); danach gilt die A3-Haltung. Hand und Klinge hängen starr an der Manschette.

## Messwerte
- Klinge gegenüber Runde 4 gedreht: Ruhe **76,4 Grad**, Tick 4 77,4 Grad, Tick 8 9,1 Grad.
- Spitze: Tick 8 bei **(427, 240)** im Fadenkreuz. Dafür Nachführung der Stoßbahn um Kipp -7,4 und Gier -28,8 Grad (mit dem Stoß eingeblendet, Ruhe bleibt unberührt). Zeitverlauf A3 unverändert. In Ruhe (462, -42) und Tick 4 (428, 121) liegt die Spitze oben außerhalb oder am Rand des Bildes.
- Winkel Handachse zu Unterarm: Ruhe 62,9 Grad, Tick 4 59,4, Tick 8 37,5, größter Wert 67,4 Grad (Axtwert; der Axtarm knickt selbst so, die Axt versteckt es hinter dem Schaft).
- Armende in keinem der 170 Zeilen im Bild; kleinster Abstand Hand/Klinge zur Kamera 0,259 m.

## Was nicht passt
- Mit der Axtdrehung steht die Klinge in Ruhe fast senkrecht (wie der Axtschaft), Spitze oben aus dem Bild. Ein Degen-Stoß beginnt damit als 77-Grad-Schwenk nach vorn in Tick 5 bis 7.
- Der Handgelenkswinkel von 63 Grad liegt weit über den 15 Grad der Art-Bible-Richtwerte; er folgt aus der Axtdrehung, nicht aus der Hand.
- Der Axtarm im Referenzbild des Spiels (`bilder/axt_referenz.png`) wirkt etwa doppelt so groß wie der aus der Posenrechnung gerenderte (`arm_abgleich.png`, Mund an derselben Stelle bei etwa 270/335 Pixel). Ich habe nicht klären können, ob im Spiel noch eine Bewegung (`HandsMotion.ModelMotion`) dazukommt.
