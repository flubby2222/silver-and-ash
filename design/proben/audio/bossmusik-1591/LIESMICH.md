# Bossmusik: Phase-2-Musik in Phase 1? (Issue #1591)

Werkzeuge der Ursachensuche. Nichts davon gehört ins Spiel, nichts wird abgespielt, kein Fenster sichtbar. Alles Gebaute landet in `tmp/` des Worktrees.

## Sonde (`Sonde.cs`)

Spielt die Musik-Kette des Spiels (`GameLoop.UpdateSound` → `SoundPlayer.Update` → `MusicStream`) ohne Tongerät nach, mit einem Modell des Puffers aus zwei Hälften, und notiert je gehörtem Takt: Stück und Takt der Datei, Gorms Gesundheit und Phase, den von `Core` geplanten Abschnitt, Sprünge, Lautstärke. Ein **Treffer** ist: Riser oder Drop ohne erreichte Schwelle, Drop in Phase 1, Takte 25–32 außerhalb ihres Abschnitts oder länger als 18 s Spielzeit am Stück.

```bash
bash design/proben/audio/bossmusik-1591/aufbauen.sh sonde v0140 v0.14.0
dotnet tmp/p/v0140/bin/Release/net10.0/probe.dll straight tmp/out/v0140        # 45 ungestörte Kämpfe, kampf.txt = ein Verlauf
dotnet tmp/p/v0140/bin/Release/net10.0/probe.dll rebase tmp/out/v0140          # Lauf verlassen und vor der Titelmusik neu starten
dotnet tmp/p/v0140/bin/Release/net10.0/probe.dll fuzz tmp/out/v0140 0 30 esdvt # Störungen, ab Seed 0, 30 Sitzungen
dotnet tmp/p/v0140/bin/Release/net10.0/probe.dll burst tmp/out/v0140           # ungleichmäßiger Schaden, Tabelle burst.txt
dotnet tmp/p/v0140/bin/Release/net10.0/probe.dll esc tmp/out/v0140             # Esc wenige Ticks vor einem Wechsel, Tabelle esc.txt
```

Störungen für `fuzz`: `e` Esc-Pause, `s` Aussetzer, `l` langsame Bilder, `d` Tod und neuer Lauf, `v` Sieg und neuer Lauf, `t` über das Hauptmenü.

In `burst.txt` steht je Fall, wann Riser und Drop zu hören sind, verglichen mit dem Brüllen (das ist, woran man Phase 2 sieht).

## Film (`KampfHook.cs`, `film.py`)

Ein ganzer Kampf in v0.14.0 mit Spielbild, Spielgeräuschen und Musik aus den Klassen des Spiels; Gorms Leben wird nach Plan gesenkt. Eingeblendet sind Zeit, Gorms Leben und Phase und was klingt. Das Bild läuft mit 15 Bildern je Sekunde (mit 60 dauerte die Aufnahme über eine Stunde), der Ton ist tickgenau. Braucht `tools/audio/hoerfilm/` vom Branch `chore/klaenge-spieltest-0140`.

```bash
bash design/proben/audio/bossmusik-1591/aufbauen.sh film
```
