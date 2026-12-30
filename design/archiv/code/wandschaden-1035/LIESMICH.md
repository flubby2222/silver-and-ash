# Archiv: Fall „die Wege kreuzen sich“ beim Zusammenstoß (#1035)

`Hurl.WegeKreuzen.cs.txt` sind `Distance` und `Side` aus `src/SilverAndAsh.Core/Gameplay/Hurl.cs` unverändert, Stand
`7be33a13`. Der Tester fand, dass der Zweig für kreuzende Wege mit den Werten des Spiels nie den Ausschlag gibt: Kreuzen
sich zwei Wege eines Ticks, liegt ein Ende des kürzeren höchstens um dessen halbe Länge vom anderen entfernt. Ein
geschleuderter Gegner fliegt je Tick höchstens 0,6 m (Fledermaus unter der geladenen Keule, 6 m × 1,5 in 15 Ticks), die
Hälfte sind 0,3 m; getroffen ist schon, wer näher als zwei Radien kommt, mindestens 0,7 m. An der Stelle des Zweigs steht
jetzt die Annahme als Kommentar, und `ImpactTests` hält sie gegen `balance.json`.
