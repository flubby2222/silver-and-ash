# Runde 9: Diagnose des Knicks (Klinge und Axt)

## Ergebnis in einem Satz
Runden 6 bis 8 haben das falsche Netz begradigt. Der sichtbare blaue Aermel samt Pelzkragen ist `arm_cuff`; `arm_forearm` ist nur die Faust (plus ein Rohr, das hinter der Kamera liegt). Der Knick steckt im Netz `arm_cuff` selbst.

## Belege
1. **Bildvergleich:** `tick8.png` aus Runde 6, 7, 8 und 9 ist pixelgleich (PSNR unendlich, 0 abweichende Pixel). Die Begradigung hat das Bild nie veraendert. Der Mensch sah also zu Recht keinen Unterschied.
2. **Quellen** (`quellen.png`): Mit nur `arm_cuff` sieht man Aermel und Kragen unveraendert; mit nur `arm_forearm` nur die braune Faust. Alle Unterarm-Eckpunkte liegen mit z bis -1,2 hinter der Kamera; vor der Kamera bleiben 39 Stueck, nur die Faust.
3. **Knick im Netz `arm_cuff`:** Hinterer Ring (Aermelende) und vorderer Ring (Kragenrand zur Hand) stehen 35,4 Grad zueinander schief (Ringnormalen). Die Hauptachse (PCA) der Manschette weicht von der Sehne Rueckring-Mund um 8 bis 17 Grad ab, der Kragen ist kein gerades Rohr (Scheibenmittelpunkte wandern bis 9 cm seitlich). Das ist der "Handgelenk zu viel"-Knick: Aermel zeigt in eine Richtung, Kragen und Hand in eine andere.
4. **Winkel gesetzt** (Hauptachsen aus den Eckpunkten, `diagnose.png`): Aermel-Kragen 3D 16,6 Grad (Axt und Klinge, in jeder Pose gleich, da starres Netz); Kragen-Hand 16,6 Grad (Klinge) und 35,3 Grad (Axt, 3D); im Bild Aermel-Kragen 3,8 Grad in Ruhe, 8,9 (Klinge Tick 8) und 10,7 Grad (Axt gestreckt), Kragen-Hand im Bild bis 19,5 Grad bei der Axt.
5. Die Messung "0,8 Grad" aus Runde 8 galt dem Netz `arm_forearm` und ihren eigenen Achsen; sie sagte nichts ueber das sichtbare Netz.

## Vorschlag (nicht fertig eingebaut)
- Die Manschette im Skript begradigen: Rueckring um 35 Grad um den Mundring in die Mundring-Richtung zurueckdrehen, weicher Verlauf (smoothstep) ueber die Laenge; der Mundring bleibt, die Hand sitzt daran. Umgesetzt als `gerade_manschette()` in `kopf.py` (Umschalter `CUFF_GERADE=1`).
- Wirkung bei der **Axt** (`axt_manschette_gerade.png`): Aermel laeuft sichtbar gerade in den Kragen und die Faust.
- **Klinge:** Die Verfolgung (Handlage `Sl`/`X`) leitet ihre Achse aus der Manschette ab. Mit begradigter Manschette kippt die Klingenlage (Bild lag quer). Dort muss die Achse ACHSE0 weiter aus dem **Originalnetz** kommen; dann begradigen. Das ist klein, aber nicht in dieser Runde geprueft.
- Danach muss `club_hand.glb` neu erzeugt werden; es gilt fuer Keule, Jaegeraxt und Peitsche (WeaponPose.cs). Keine Aenderung an Main oder im 1064-Worktree.
