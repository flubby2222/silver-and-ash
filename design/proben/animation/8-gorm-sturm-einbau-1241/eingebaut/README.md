# Gorm: Sturmangriff eingebaut (#1241 Teil 2)

Seitenansicht aus dem Spiel (lokale Mitführ-Kamera, nur für diese Aufnahme; Fenster unsichtbar, Hände und HUD ausgeblendet). 30 fps, GIF mit 15 fps (`sturm-erster.gif`) bzw. 30 fps (`sturm-spaeter.gif`). Gorm läuft nach rechts.

- `sturm-erster.gif`: erster Ansturm nach dem Brüllen, mit Ankündigung. Bild 0 bis etwa 44 (Tick 0 bis 88): Brüllen und Warnung (48 Ticks: Aufrichten 22, Fixieren 14, Ducken 10, Halt 2), danach Lauf; er verfehlt den Spieler (Fehlschuss-Ende: Bremsen, Rutschen, Erschöpfung, 120 Ticks).
- `sturm-spaeter.gif`: späterer Ansturm ohne Ankündigung, aus dem Gehen direkt in den Lauf (12 Ticks Übergang, kein Sprung der Haltung im Starttick).

Laufzyklus 34 Ticks je Doppelschritt, Flug 14 von 17 Ticks, Hüpfer 0,11 m. Das Bremsen-Rutschen kann nicht gezeigt werden: Core hält Gorm im Ende sofort an.
