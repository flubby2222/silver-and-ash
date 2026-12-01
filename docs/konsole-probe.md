# Konsole-Probe

`tools/konsole-probe.ps1` misst am gebauten Spiel, was beim Start im Terminal ankommt. Issue #899, Hintergrund #886.

## Warum

Das Spiel ist eine Fensteranwendung ohne eigene Konsole. Es hängt sich nur dort an das Terminal des Aufrufers (`ParentConsole.Attach`), wo es eine Zeile schreibt: Startfehler, `--photo list`, `--clip list`, Absturz. Beim normalen Start bleibt das Terminal leer, und Strg+C beendet das Spiel nicht. Ein Test kann keine echte Konsole öffnen. `StartConsoleSourceTests` halten deshalb im Quelltext fest, *wo* angehängt wird; ob die Wirkung stimmt, zeigt dieses Skript.

## Aufruf

```
powershell -NoProfile -ExecutionPolicy Bypass -File tools\konsole-probe.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools\konsole-probe.ps1 -Fall normal -Seconds 10
```

Das Spiel muss gebaut sein (`dotnet build -c Release`); das Skript nimmt Release, sonst Debug, oder `-Exe <Pfad>`.

## Was es tut

Es startet eine eigene, versteckte PowerShell-Konsole (nichts umgeleitet). Darin startet es das Spiel mit `UseShellExecute=false`, sodass das Spiel diese Konsole erbt wie von einem Terminal. Danach liest es den Konsolenpuffer aus (`RawUI.GetBufferContents`).

| Fall | Ablauf | Erwartet |
|---|---|---|
| `normal` | Start ohne Argumente, einige Sekunden warten, Zeilen zählen; ein Kontroll-`ping` in derselben Konsole, dann Strg+C an die Konsole; prüfen, ob das Spiel noch lebt; nur diesen Spielprozess beenden | 0 Zeilen, `ping` beendet (Strg+C kam an), Spiel lebt |
| `startfehler` | Start mit `--give gibtesnicht` | Exit-Code 1, Meldung im Puffer |

Das Skript gibt die Zahlen aus und endet mit Exit-Code 1, wenn eine Erwartung nicht stimmt. Als Gegenprobe des Skripts selbst: Hängt man die Konsole vor `RunGame(` an, meldet der Fall `normal` über 1000 Zeilen und ein totes Spiel.

## Grenzen

- Nur Windows; nur ein Elternprozess ohne Shell-Besonderheiten (kein cmd, keine interaktive Eingabezeile).
- Der Rauchtest und die Bilder (`--smoke`, `--photo`, `--clip`, `--bench`) schreiben ohne Umleitung nichts ins Terminal und sind kein Fall.
