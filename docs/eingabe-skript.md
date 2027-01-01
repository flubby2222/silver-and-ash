# Eingabe-Skript: Spielfahrten ohne Tastatur und Maus

Mit `--input-script <datei>` spielt das Spiel Tasten und Mausklicks aus einer Textdatei ab (Issue #1194). Die Eingaben gehen denselben Weg wie echte Tasten: Menüs, Pause, F5, Einstellungen und Beenden laufen durch den normalen Code. Solange ein Skript läuft, gilt das Fenster als fokussiert (die Pause bei Fokusverlust greift nicht), es fängt die Maus nicht ein und öffnet sich, ohne den Vordergrund zu nehmen, soweit Raylib das erlaubt. Der Mensch kann nebenbei am Rechner arbeiten. Ganz ohne Fenster: [versteckt fahren](#versteckt-fahren---hidden).

Der Schalter gibt es **nur in der Debug-Fassung** (`dotnet run`, wie `--give`); die Release-Fassung bricht mit der Meldung ab, er gehe nur dort. Für Spieler ändert sich nichts.

## Format

Eine Zeile je Zeitpunkt: `<Bild> <Wort> <Angaben>`. Leere Zeilen und alles ab `#` zählen nicht. Die Bilder sind gezeichnete Bilder ab 0 (bei 60 Bildern je Sekunde ist 60 gleich eine Sekunde); `120` ist absolut, `+30` zählt ab der Zeile davor. Die Zeilen müssen in der Zeit vorwärts gehen.

| Wort | Wirkung |
|---|---|
| `key <Name> [hold=<Bilder>]` | Taste drücken, `hold` Bilder halten (Standard 1) |
| `click <left\|right> <x> <y> [hold=<Bilder>]` | Maus dorthin setzen und klicken (Fensterpixel, Standardfenster 1280x720) |
| `move <x> <y>` | Maus dorthin setzen, ohne zu klicken |
| `look <dx> <dy>` | Mausbewegung für Blicksteuerung, nur in diesem Bild |
| `wheel <n>` | Mausrad, nur in diesem Bild |
| `close` | Fenster schließen, wie das Kreuz oben rechts |

Tastennamen sind die der Raylib (`Enter`, `Escape`, `W`, `F5`, `Down` ...), Groß- und Kleinschreibung egal; die erlaubten stehen in der Fehlermeldung bei einem falschen Namen. Bewegungstasten brauchen mehrere Bilder (`key W hold=30`), ein einzelnes Bild bewegt kaum etwas. Zwischen zwei Tasten im Menü etwa 20 Bilder Pause lassen (`+20`), damit die Auswahl nachkommt.

Ein Skript mit Fehler (falsche Zeile, falscher Tastenname, fehlende Datei) stoppt den Start vor dem Fenster mit Exit-Code 1 und einer Zeile wie `Input script 'a.txt', line 2: unknown key 'Enterr'. ...`. Die Ticks laufen weiter nach echter Bildzeit, die Fahrt ist deshalb nicht tick-genau; gleiche Fahrten geben gleiche Logs, wenn man Zeit, Pfad, Seed und Version ausblendet (`tools/spiel-fahren.ps1` tut das).

## Fertige Fahrten

Unter `tools/fahrten/`: `titel-spiel-pause-ende.txt`, `einstellungen-speichern.txt`, `balancing-neu-laden-f5.txt`, `zurueck-zum-titel-neuer-lauf.txt`. Jede endet mit `close` als Netz, falls ein Menü nicht greift. Jede eigene Fahrt im sichtbaren Fenster braucht ein `close` am Ende: ohne es (auch bei einem leeren Skript) bleibt das Fenster offen, bis das Zeitlimit des Werkzeugs es beendet oder jemand es schließt. Sie sind nach den Menüs im Quelltext geschrieben; ob die Wartezeiten auf einem langsamen Rechner reichen, zeigt erst ein Lauf im Fenster.

## Versteckt fahren (`--hidden`)

Für Prüfer, die Menüs, Pause oder einen Neustart sehen wollen, während jemand am Rechner arbeitet (Issue #1866): `--input-script` zusammen mit `--hidden` und `--out <ordner>`. Nur in der Debug-Fassung; die Release-Fassung bricht ab.

- **Nichts zu sehen und zu hören:** Das Fenster wird nie gezeigt, ein Tongerät wird gar nicht erst geöffnet, Maus und Tastatur werden weder gelesen noch gefangen. „Vollbild“ (Einstellungen, Alt+Enter) merkt sich die Fahrt nur: Das Fenster behält seine Größe, die Mausorte des Skripts gelten weiter.
- **Eigener Ordner:** `--out` ist Pflicht. Dort liegen `settings.json`, `runs.log`, `discovered.json`, `recordings\` und unter `logs\` das Protokoll. `%LOCALAPPDATA%\SilverAndAsh` wird weder gelesen noch geschrieben, ein Ordner darin wird abgelehnt. Ein neuer oder leerer Ordner beginnt mit den Standard-Einstellungen; derselbe Ordner noch einmal zeigt, was die Fahrt davor gespeichert hat. Je gleichzeitiger Fahrt ein eigener Ordner.
- **Tempo:** höchstens 60 Bilder je Sekunde, auch ohne Bildschirm. Auf einem ausgelasteten Rechner sind es weniger; dann vergehen je Bild mehr Ticks, und eine gehaltene Taste wirkt weiter (siehe oben: nicht tick-genau).
- **Ende von selbst:** Ist das Skript zu Ende (letzte Zeile gespielt, jede gehaltene Taste losgelassen), endet das Spiel; ein `close` ist nicht nötig. Nach spätestens 10 Minuten Spielzeit (ab dem Ende des Ladens) endet es in jedem Fall, hängt es, nach weiteren 30 Sekunden.
- **Rückgabewert:** 0 = Skript zu Ende, `close` oder „Quit“; 1 = falsche Startschalter, fehlerhaftes Skript (sofort, mit Zeile in Konsole und Log) oder Absturz; 2 = Zeitgrenze. Das Spiel ist ein Fensterprogramm: `dotnet run` und Git Bash warten auf sein Ende, PowerShell nur mit `Start-Process -Wait -PassThru`.
- **Was passiert ist,** steht im Log: Jeder Wechsel des Bildschirms ist eine Zeile `Drive: frame <Bild>, tick <Tick>: <wo>.` mit `title screen`, `run`, `pause menu`, `end screen` und der offenen Seite (`page Settings`, `page ConfirmQuit`). Steht die Welt, bleibt der Tick stehen.

`tools/spiel-fahren.ps1` braucht es dafür nicht: Es gibt nichts zu sichern. Solange eine versteckte Fahrt läuft, startet das Werkzeug keine eigene (Exit 6).

### Beispiel: Pause

```text
# Titel "Start", etwas laufen, Pause oeffnen, 3 Sekunden warten, schliessen, weiterlaufen
120 key Enter
+240 key W hold=60
+120 key Escape      # Pause auf
+180 key Escape      # Pause zu
+60 key W hold=60
+120 close
```

Als `tmp\pause.txt` speichern, dann:

```powershell
dotnet run --project src/SilverAndAsh.Game -- --seed 7 --input-script tmp\pause.txt --hidden --out tmp\fahrt-pause
```

Das Protokoll liegt unter `tmp\fahrt-pause\logs\`. Zwischen den Zeilen `pause menu` und der folgenden Zeile `run` liegen 180 Bilder, aber (bis auf den Tick des Weiterspielens) kein Tick: Die Welt hat gestanden.

## tools/spiel-fahren.ps1

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/spiel-fahren.ps1 -Exe <Debug-exe> -Skript tools/fahrten/titel-spiel-pause-ende.txt
powershell -NoProfile -ExecutionPolicy Bypass -File tools/spiel-fahren.ps1 -ExeAlt <alte exe> -Exe <neue exe> -Skript tools/fahrten/balancing-neu-laden-f5.txt
```

Sichert `settings.json`, `runs.log`, `discovered.json` (entdeckte Stücke) und den Ordner `logs\` aus `%LOCALAPPDATA%\SilverAndAsh` (oder `-Datenordner`), startet die exe, wartet höchstens `-Zeitlimit` Sekunden (Standard 120; danach wird nur der selbst gestartete Prozess beendet), stellt alles Byte für Byte wieder her (was es vorher nicht gab, verschwindet wieder), auch bei Absturz, Zeitlimit und Exit 4. Prüfer müssen diese Dateien also nicht mehr selbst sichern. Läuft schon ein `SilverAndAsh.Game`, startet keine Fahrt (Exit 6, nichts verändert, das Spiel läuft weiter): Das Zurückspielen würde sonst zurücksetzen, was dort erspielt wird. Ein Spiel, das erst während der Fahrt gestartet wird, erkennt das Werkzeug nicht. Was während der Fahrt neu unter `recordings\` entsteht (Ordner und Dateien), wird nicht gelöscht, sondern nach `<Ausgabe>\recordings\<alt|neu>\` verschoben: erst kopiert, verglichen, dann im Datenordner entfernt (nur die verglichenen Dateien, Ordner nur leer). Verschoben wird nur, was ruht: Dateiliste und Größen 2 Sekunden lang unverändert; eine Aufnahme, die noch geschrieben wird, bleibt liegen. Was vor der Fahrt da war, bleibt unberührt; ein `recordings\`, das erst die Fahrt angelegt hat, verschwindet wieder. Eine Aufnahme, die du während einer Fahrt selbst im Spiel machst, landet deshalb ebenfalls dort. Lässt sich etwas nicht verschieben, bleibt es liegen, die Ausgabe nennt den Pfad und der Exit-Code ist 5. Vor dem Löschen prüft das Werkzeug die Sicherung gegen Prüfsummen; ist sie unvollständig, löscht es nichts. Die Sicherung liegt unter `<Ausgabe>\sicherung` und bleibt dort liegen (sie enthält die Protokolle des Menschen; löschen erst nach geprüfter Rückkehr). `-Ausgabe` darf nicht im Datenordner liegen (Exit 1). Nie zwei Fahrten gleichzeitig starten: Sie teilen sich den Datenordner und würden sich gegenseitig zurückspielen. Das Werkzeug gibt Exit-Code und normalisiertes Log aus (Ausgabe unter `tmp-fahrten\` im Repository, von Git ignoriert, nicht im Temp-Ordner auf C:). Mit `-ExeAlt` läuft dieselbe Fahrt mit beiden exe und die normalisierten Logs werden verglichen; damit beide denselben Level würfeln, hängt das Werkzeug dann `--seed 7` an, außer `-Weitere` nennt `--seed` oder `--showroom` (der Showroom verträgt keinen Seed; mit `--level` bleibt `--seed 7` nötig, denn Gegner und Beute würfeln mit dem Seed). `--course` lässt sich nicht mit `--input-script` fahren (`CourseOptions.Check` erlaubt neben `--course` nur `--look`). Mit `-File` kommt `-Weitere --seed,7` als ein Element an; mehrere Schalter mit `|` trennen: `-Weitere '--seed|7'`. Die Normalisierung ersetzt Zeit und Datum an jeder Stelle der Zeile sowie Dauern mit Punkt oder Komma (`10,0 ms` auf einem deutschen Rechner). Ersetzt werden auch Laufzeiten (`m:ss`, etwa `0:03` und `gorm alive`) und `ticks <n>`, weil sie der echten Bildzeit folgen. Grenze: Der Vergleich sieht Ereignisse und Zähler, aber keine Änderung der Laufdauer oder der Tick-Zahl. Ausgangscodes: 0 gut, 1 falsche Parameter, 2 Zeitlimit, 3 Spiel mit Fehlercode, 4 Logs verschieden, 5 der Datenordner ist nach dem Zurückspielen nicht Byte für Byte wie vorher (die Ausgabe nennt den Ort der Sicherung; die Dateien dann von Hand zurückkopieren) oder eine neue Aufnahme ließ sich nicht verschieben, 6 es läuft schon ein Spiel. Prüfung ohne Fenster gegen ein Ersatzprogramm: `tools/spiel-fahren.tests.ps1`.

Hinweise: `-Datenordner` gilt nur für Ersatzprogramme; das echte Spiel schreibt immer nach `%LOCALAPPDATA%\SilverAndAsh`. Das Protokoll der Fahrt selbst liegt danach nur noch unter `-Ausgabe`, roh als `neu.log` (bei `-ExeAlt` auch `alt.log`) neben dem normalisierten `neu.normalisiert.log`, nicht mehr in `logs\`. Eine Taste, die aus einer früheren Zeile noch gehalten wird und in einem späteren Bild erneut steht, zählt dort wieder als gerade gedrückt; eine echte Tastatur kann das nicht.
