# Standard für die Tode der Gegner (#1264)

Abgeleitet vom abgenommenen Ghul-Tod. 60 Ticks je Sekunde. Keine Spielregel: Trefferzeit, Liegezeit (`corpseTime`) und `balance.json` bleiben, wie sie sind.

## Ablauf, für jeden Gegner gleich

| Phase | Ticks | Verlauf | Regel |
|---|---|---|---|
| Übergang | 0–12 | weich | Tick 0 ist genau die zuletzt lebend gezeigte Haltung; der Unterschied zur Tabelle blendet aus. |
| Treffer | 0–8 | weich an und aus | Der Rumpf weicht vom Schuss zurück. Im ersten Tick höchstens 15 mm Änderung am Rumpf. |
| Nachgeben | 8 bis Aufschlag | beschleunigt | Eine Stütze bricht (Knie, Gelenk, Flügel). Arme und Kopf kommen 2–4 Ticks später als der Rumpf. |
| Aufschlag | leicht 30–45, schwer 30–75 | letzte 20 % gefangen | Ein Nachfedern von 4–6 Ticks. Kein Teil mehr als 5 mm im Boden, die Aufliegepunkte rutschen nicht. |
| Setzen | leicht bis 64, schwer bis 90–100 | auslaufend | Waffe, Kopf, Stoff kommen zuletzt. Danach steht alles still. |
| Liegen | bis `corpseTime` | – | Kein Zucken, kein Glühen; Rot bleibt der Ansage vorbehalten. |
| Verschwinden | – | – | Heute schlagartig bei `IsGone`. Vorschlag: in den letzten 24 Ticks der Liegezeit nur im Bild im Boden versinken. |

Fassung: aus dem Seed, nie dreimal dieselbe in Folge. Wand und Säule: wie `GhoulDeathRoom` schieben. Trifft ein weiterer Schuss die Leiche, passiert nichts.

## Je Gegner

| Gegner | Stütze bricht | Tabelle | Liegezeit | Fassungen | Stand |
|---|---|---|---|---|---|
| Ghul | Vorderbeine/Knie | 64 Ticks | 120 (2 s) | A, B, Astra | abgenommen |
| Gruftwächter | Knie, schwer | 100 Ticks | 150 (2,5 s) | Kniefall, Letzte Wache | diese Probe |
| Armbrust-Skelett | alle Gelenke, fällt auseinander | 90 Ticks | mit #334 festzulegen, mindestens 90 | Zusammensacken, Zerschossen | diese Probe |
| Fledermaus | Flügel falten, Fall | heute Taumeln bis 160 Grad | 150 (2,5 s) | eine | offen |
| Gorm | – | – | – | – | nicht Teil dieses Auftrags |
