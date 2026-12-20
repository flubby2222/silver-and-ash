# Peitsche aufladen, Probe fuer Issue #983

Urteil des Menschen: "Peitsche auflade animation ist funky". Probestueck ausserhalb des Spiels; Zeiten aus balance.json bleiben (Aufladen 60 Ticks, Schwung 38 Ticks).

## Befund heute (blatt-heute.png)
- Die Schlaufe dreht sich wie ein Propeller um den Griff (bis 2,5 U/s, ca. 24 Ticks je Umdrehung), der Griff steht steil und nah an der Linse: die Schlaufe verlaesst das Bild und flackert (Aliasing).
- Beim Loslassen springt die Drehung auf 0 und die Haltung in ca. 4 Ticks von steil zu flach.
- Dateiwechsel Ruhe- zu Schlag-Modell (Schwung ab 0,5): Dicke und Groesse springen; auf dem Rueckweg ein zweiter Sprung.

## Gemeinsam in A und B
Griff beim Aufladen weniger steil (Lift -24, Gier +14 Grad je voller Aufladung), damit die Schlaufe im Bild bleibt. Beim Loslassen wird der Zustand eingefroren statt auf 0 gesetzt. Die Schlag-Datei startet als Schlaufe in Ruhemass (Skala 0,156, 29,6 Grad Kruemmung je Gelenk), waechst in den ersten 25 % des Schwungs auf 0,88, rollt sich ab, und zieht sich ab 45 % wieder zur Schlaufe zusammen (Spitze zuerst). Bei Schwung 1 ist sie gleich der Ruhe-Datei.

## A, Spannen (Empfehlung)
Aufladen (0-60 Ticks): Schlaufe schwingt als gedaempftes Pendel (Eigenfrequenz 9 rad/s, Daempfung 0,22, max. 22 Grad) mit Verzoegerung hinter dem Zurueckziehen; Gelenke kruemmen sich bis +14 Grad mehr (Spannung). Halten: ruhig, Pendel klingt aus. Loslassen: Spannung eingefroren, Abrollen. Schwung 38 Ticks wie im Spiel.
## B, Kreisen
Aufladen: Schlaufe kreist um die Griffachse, Drehzahl weich hochgefahren (Ziel 0,5 bis 1,4 U/s, Nachlauf mit Rate 3/s). Loslassen: Drehung wird mit abrollender Schlaufe bis zur naechsten ganzen Umdrehung ausgetragen (kein Reset).

Empfehlung: A. Die Schlaufe bleibt immer im Bild und liest sich als Spannung; B verlaesst bei ca. t=44 den oberen Bildrand.

## Pruefung
Alle Phasen (Start, Halten, Loslassen, Schwung, Rueckweg, Ruhe) an Bildfolgen aus --clip whip-charge-983 geprueft; Messwerte von tools/waffenhaltung_pruefen.py liegen NICHT vor (Ruhehaltung unveraendert, nur Aufladehaltung angepasst).

## Schwaechen
- Dicke: die Ruhe-Schlaufe ist massiver als die Schlag-Peitsche; beim Wechsel bleibt ein leichter Dickensprung. Vorschlag an den Grafikdesigner: Ruheschlaufe aus der Schlag-Geometrie bauen.
- B verlaesst kurz den Bildrand; Griffhaltung nicht fein abgestimmt. Daumen am Griff nicht gesondert geprueft (kein Finger-Modell).
- Der Schwung selbst verlaeuft tief quer vor dem Koerper (Aermel prominent), Peitsche dort dunn und schlecht lesbar; nicht Teil dieser Probe.

## Dateien
blatt-A-und-B.png, blatt-A.png, blatt-B.png, blatt-heute.png, clip-A.gif, clip-B.gif; probe-code.patch + WhipProbe.cs.txt (lokaler Spielcode, nicht im Spiel), tools/animation/clip_blatt.py, clip_filmen.sh. Aufruf: WHIP_PROBE=A|B WHIP_LIFT=-24 WHIP_YAW=14.
