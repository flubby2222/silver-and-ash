# Gorms Sturmangriff · Phase 2 · #1231

[Übersicht](uebersicht.png) · [Treffer](sturm-treffer.gif) · [Ausweichen](sturm-leer.gif)

**Die Kettenschulter zeigt die Bahn.** Ausgangspunkt ist die angenommene Brüllfassung B aus #1230. Gorm hebt die Maske, dreht die Brust seitlich und sinkt dann tief in die Knie. Die Keule bleibt zurück, die Kette schleift. Dieser Wechsel von hoch zu tief kündigt den Vorstoß an. Kein Arm schwingt über den Kopf. Beim erneuten Einsatz aus der Phase-2-Ruhe in die Startpose überblenden.

## Ablauf bei 120 BPM

Schlag 0 liegt am Ende des Brüllens. Ein Schlag dauert 0,5 s. Geschwindigkeit, Reichweite, Lenkung und Zeitfenster sind Entwurfswerte.

| Abschnitt | Schläge | Sekunden | Bewegung |
|---|---|---|---|
| Ankündigung | 0–2 | 0–1,00 | Bei 0,9 (0,45 s) Ziel festlegen. Bis zum Start bleiben 0,55 s zum Querausweichen. Tiefste Haltung ab 1,6. |
| Lauf | 2–5 | 1,00–2,50 | 3 Wiederholungen à 1 Schlag / 0,50 s. Bei 6 m/s je 3 m, abwechselnder Fußkontakt alle 0,25 s. Abbruch bei Kontakt in jeder Laufphase vorsehen. |
| Kurve | im Lauf | variabel | Zur Kurveninnenseite neigen. Im Ausweichbeispiel dreht Gorm ab 2,00 s nur 13° in 0,75 s, während der Spieler 4,3 m zur Seite geht. |
| Säule | Beispiel 3 | 1,50 | Kinn einziehen, Unterarm anlegen, Schritt und Tempo beibehalten. Nur auf dem Blatt. |
| Treffer | 5–6 | 2,50–3,00 | Schulter hochstoßen. Die Kamera weicht als Trefferreaktion 3,6 m zurück. |
| Erholung nach Treffer | 6–8 | 3,00–4,00 | 1,00 s angreifbar, Arme sinken, zurück in Phase-2-Ruhe. |
| Ins Leere | 5–6,5 | 2,50–3,25 | Arme auf, noch 1,5 m bremsen, Gegenfuß setzen, nach vorn kippen. |
| Erholung nach Fehlschlag | 6,5–9 | 3,25–4,50 | 1,25 s angreifbar. Die Maske hängt länger tief. |

**Effektmarken.** Staub am abstoßenden Fuß bei Schlag 2, dann an der aufsetzenden Sohle alle 0,5 Schläge. Bei Säulenkontakt sofort Trümmer am Schnittpunkt der vorderen Schulter mit dem Schaft und kurzes Beben am Säulenfuß. Bei Spielertreffer Beben am Kontaktpunkt (hier Schlag 5), beim Verfehlen Staub unter dem Bremsfuß (Schlag 6). Effekte selbst sind ausgespart.

## Nachbauen und Einbau

Im Probeordner unter Windows PowerShell 5.1 `.\bauen.ps1` starten. Blender 5.3 läuft im Hintergrund, ffmpeg erzeugt stumme GIFs mit 20 Bildern/s. Zwischenstände liegen in `_arbeit/`. Das Blatt zeigt Projektausschnitte bei 6 und 12 m mit Nebel, Augenhöhe 1,60 m, 70° vertikal, daneben die Kettenseite bei 7,8 m ohne Nebel. Die GIFs beginnen bei 11,45 m. Im Nahkontakt füllt die Schulter absichtlich den Bildrand.

Bestehende Teile aus `tools/models/gorm.py`. Neu nötig sind eine variable Wurzelhöhe nach der tiefsten Sohle, seitliche Rumpfneigung und Gegenrotation der Beine zur verdrehten Brust. Dazu kommen wiederholbarer Sturmzustand, begrenzte Kurskorrektur, Säulenbruch ohne Stopp und getrennte Erholungszeiten.

**Prüfgrenzen.** Keule und Kettenunterarm in beiden Abläufen pro GIF-Bild gegen den Boden geprüft. Die Kette folgt vereinfacht, Füße können gleiten. Bei 12 m bleibt vor allem der Höhenwechsel erkennbar. Keine Prüfung im Spiel von Trefferraum, Körperdurchdringungen, Ausweichfairness, Übergängen aus beliebigen Schrittphasen, Musik oder Effekten.
