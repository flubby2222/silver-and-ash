# Probe #982: Gorms übrige Angriffe

Abgenommen ist diese erste Runde (24.12.2026); im Spiel seit #1513. Der Probe-Einbau (`SA_GORM`, `SA_CAM`, Szenen `p-*`) liegt nur auf dem Branch `chore/gorm-angriffe-probe-982`; `filme.py` läuft nur dort.

## Umfang

Brüllen, Sturm und Aufbäumen sind schon überarbeitet, der Tod bleibt. Noch alt waren **Hammer**, **Kettenschwung** und **Hakenwurf**.

## Dateien

- `<angriff>_normal.mp4`: heute | neu, von vorn aus 8 m, Spielgeschwindigkeit.
- `<angriff>_zeitlupe.mp4`: heute | neu, schräg aus 7,5 m, ein Drittel Tempo.
- `hammer-stuck_*`: Hammer mit steckender Keule.
- `phasenblatt.png`, `messung.txt`.

Videos und Phasenblatt sind **aufgehellt** (Gamma 1,35 und 1,5); im Spiel ist es dunkler.

Neu bauen: `dotnet build -c Debug`, dann `python design/proben/animation/gorm-angriffe-982/filme.py`.

## Phasen (Phase 1, Zeiten aus Core unverändert, 60 Ticks = 1 s)

| Angriff | Ausholen | Schlag | Erholung |
|---|---|---|---|
| Hammer | 48: sammeln (bis 17 %), hochwuchten (56 %), Spitze (78 %, abgebremst), Niederfahren (bis 100 %, beschleunigt) | Treffer zum ersten Tick von Slamming; 5 Ticks Nachsacken, 11 Ticks Rückfedern, dann halten (91) | 72; steckt die Keule: 120 mit dreimal Zerren, dann 72 mit Losreißen |
| Kettenschwung | 36: eindrehen (22 %), Arm hoch (48 bis 70 %), 1,5 Wirbel, letzte 9 Ticks Kette auf Treffhöhe | 36: Winkel folgt Core (-90 bis +90 Grad) | 72: überschwingen, erschöpft stehen (34 bis 64 %), zurück |
| Hakenwurf | 30: Ausfallschritt (18 %), Arm weit zur Seite (50 %, abgebremst), Halten (68 %), über Kopf (86 %, beschleunigt), Abwurf | 47: Nachschwung in 6 Ticks, halten | 72: Kette einholen (20 %), erschöpft (50 bis 66 %), zurück |

Unterschied der Ausholposen von vorn: Hammer = Keule senkrecht oben, Hakenarm mit hängender Kette seitlich. Schwung = Kette wirbelt über dem Kopf. Wurf = Keule unten, Hakenarm weit und kurz zur Seite, roter Haken.

## Für den Einbau

- Die Darstellung braucht die Zeit im Zustand (`since`) und "kam aus Stuck".
- `DrawChain`: 1,5 statt 2 Wirbel, Kette fällt in den letzten 9 Ticks des Ausholens auf Treffhöhe. Heute fällt sie erst nach dem Start des Schwungs.
- Die bestehenden Tests zu `GormPose` prüfen die alten Haltungen und müssten auf die neuen umziehen.
- Keine Änderung an Core-Zeiten vorgeschlagen.

## Offene Schwächen

- Der Hammereinschlag sieht fast wie heute aus: Der Kopf soll im Trefferkörper von Core bleiben. Neu ist vor allem das Ausholen.
- Die Keule oben im Hammer ist von vorn fast auf ihr Ende zu sehen und wirkt kurz.
- Die Durchdringungsmessung erfasst Keule und Unterarme gegen Rumpf, Kopf und Beine, **nicht die Kettenglieder**; die sind nur im Bild geprüft.
- Schwung: Der Keulenarm zieht beim Wirbeln von schräg gesehen kurz vor dem Gesicht vorbei.
- Von vorn fliegen Haken und Kette auf die Kamera zu und füllen kurz das Bild (heute ebenso).
- Phase 2 ist nicht gefilmt. Die Haltungen mit der Ruhe aus Phase 2 sind gemessen (keine Durchdringung), aber mit den Zeiten von Phase 1, nicht 1,4-mal schneller.

## Tests

Ganze Core-Testreihe auf diesem Branch: 9200 von 9202 grün. Rot sind zwei Tests in `MotionSceneTests`, die die genaue Liste der Filmszenen prüfen; sie sehen die vier Probeszenen `p-*`. Nicht angepasst, weil die Szenen nicht auf main sollen. Release-Build des Spiels: ohne Warnungen und Fehler.

## Einbau (#1513)

Gemessen mit `tests/SilverAndAsh.Core.Tests/Presentation/GormStrikesTests.cs`, Tick für Tick an einem echten Gorm, beide Phasen:

- Größter Sprung je Tick (Meter), Phase 1 / Phase 2: Hammer 0,82 / 1,13, Schwung 1,06 / 1,08, Wurf 0,76 / 1,03. Vorher: 4,6 / 3,1 / 2,3.
- Keule und Unterarme gehen nirgends mehr als 2 cm in den Körper.
- In Phase 2 wirbelt die Kette mit 51 Grad je Tick (vorher 37; Phase 1: 30 statt 27), weil die letzten 9 Ticks des Ausholens dem Herunterziehen gehören und vom kürzeren Ausholen mehr wegnehmen.
- Der Kopf-Trefferkörper folgt in allen drei Angriffen dem gezeichneten Kopf (#1534): Stützwerte in `src/SilverAndAsh.Core/Gameplay/GormHeadTrack.cs`, Tick für Tick an der Haltung festgehalten von `tests/SilverAndAsh.Core.Tests/Presentation/GormHeadTests.cs` (größter Abstand 7 cm). Wer eine dieser Haltungen ändert, misst die Stützwerte neu.

Bildfolge aus dem Spiel: `einbau-phase1.png` (Probe über Spiel, dieselben Bilder wie im Phasenblatt), `einbau-phase2.png` (nur Spiel; die Probe hat Phase 2 nie gefilmt).
