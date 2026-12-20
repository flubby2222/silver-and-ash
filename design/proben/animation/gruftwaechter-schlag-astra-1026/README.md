# Gruftwächter · Der Querhieb (#1026)

Der Wächter sinkt zur Stabseite, schiebt die freie Faust vor und zieht die Laterne weit hinter die Schulter. Die Hüfte reißt den Rumpf herum, die Laterne fegt durch die Sichtachse und der Schwung zieht die Deckung unter die Brust, bis der Wächter erst den Kopf und dann den Stab wieder hebt.

## Ablauf bei 60 Ticks pro Sekunde

- −24 bis 0 und 144 bis 168 · ruhiger Atem, je 0,4 s.
- 0 bis 60 · 1 s Ausholen mit rotem Auge, maximale Verdrehung bei 49, danach beschleunigter Hieb.
- **60 · Treffer** bei 1,4 s im Film (Bild 84 ab null). Das Auge erlischt.
- 60 bis 144 · 1,4 s Erholung. Überschwingen bis 67, Rückfederung bis 73, zweites Einsinken bis 91, langsam zurück in die Deckung.

## Nachbauen und übertragen

Im Probenordner mit Windows PowerShell 5.1 `.\bauen.ps1` ausführen. Blender 5.3 (Pfad über `-Blender`), Python 3, FFmpeg und Consolas Bold werden lokal vorausgesetzt. Blender-Python liest R6 direkt und zeichnet mit Z-Puffer und ungefiltertem Atlas. MP4 mit 60, GIF mit 30 Bildern/s. Die Blätter stammen aus den MP4s.

Im Spiel braucht es die Kurven aus `astra.py`, die Bein-IK für feste Füße, Unterarmdrehung und die rote Augenfarbe. Keine neuen Modellteile. Die R6-Knoten sind maßgeblich. Gegenüber der Tabelle sitzen Schultern, Ellbogen, Hüften, Knie und Knöchel 8 cm weiter außen, auch die Handgelenke weichen ab. Die ganze Figur steht 6,55 mm tiefer, damit die Sohlen aufliegen.

## Grenzen

Die Laterne reicht bis 2,15 m vor den Ursprung. Die 3,4 m und ±100° aus `cryptWarden` sind die spielmechanische Trefferfläche. Die Lücke zwischen sichtbarer Waffe und Treffergrenze bleibt im Spiel zu beurteilen. Spielansicht bei 3 m, zusätzlich einzelne Posen bei 8 m gesichtet. Kein Spieltest, keine Prüfung gegen Räume, Spielerwaffe oder zwischen den Ticks. Die Winkelgrenzen sind Entwurfswerte. Der Kontaktprüfer sucht getrennte Gelenkteile und ausgewählte Durchdringungen, keine vollständige Selbstkollision.