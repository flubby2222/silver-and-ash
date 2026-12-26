# Probe #1686: Treffer-Reaktion für Gruftwächter und Armbrust-Skelett

Stand 2026-12-26. Reine Darstellung, keine Regel in `Core` geändert, Trefferzonen unverändert. **Kein Einbau:** `probe.patch`
ist Probe-Code mit Schalter, nicht für `main`.

## Filme (heute links, neu rechts; erst Echtzeit, dann 1/4)

| Film | Inhalt |
|---|---|
| `ergebnis/gruftwaechter.mp4` | Fassung B (empfohlen): vorn, schwer, Seite, hinten, drei Treffer, beim Ausholen, Flanke in der Erholung |
| `ergebnis/gruftwaechter-front.mp4` | heute, Fassung A (voll), Fassung B (Panzerfront gedämpft): vorn, schwer, drei Treffer |
| `ergebnis/skelett.mp4` | vorn, schwer, Seite, hinten, drei Treffer, beim Anlegen |

## Die Bewegungen (60 Ticks je Sekunde)

Beide nutzen die Uhr von `main` (`HitRecoilProfile`, `HitRecoils`): Haltung im Treffer-Tick sofort da, gehalten, dann zurück;
die Ansage gewinnt immer.

| | halten | zurück bis | Nachschwung | Kopf hinterher | ganz | Verlauf | schwer |
|---|---|---|---|---|---|---|---|
| Ghul (main, Maßstab) | 2 | 9 | 8-12, 0,22 | 3 | 15 (0,25 s) | schnappt | - |
| Gruftwächter | 4 | 26 | 22-36, 0,16 | 9 | 45 (0,75 s) | gebremst | x1,45 |
| Skelett | 7 | 16 | keiner | 2 | 18 (0,3 s) | starr, dann gleitet es zurück | x1,4 |

**Gruftwächter, „auf den Stab gestützt“:** Die Füße bleiben stehen, der Stabfuß bleibt am Boden. Rumpf 9 bis 13 Grad um die
Hüfte, eine Schulter wird weggeschlagen (17 Grad Drehung, 8 Grad Kippen, Seite wechselt je Treffer), danach sackt das Gewicht
nach (11 cm). Der freie Arm fliegt aus, der Stab wippt, die Laterne oben zeigt es auch auf Abstand. Der Kopf schaut schwer zum
Angreifer. Keine Körperdrehung. Von der Seite knickt er zusätzlich nach vorn ein. **Panzerfront (Fassung B, empfohlen):** Ein
Treffer im vorderen 60-Grad-Winkel (dort 10 % Schaden) lässt ihn nur halb nachgeben, damit das Bild nicht „wirkt“ behauptet.

**Skelett, „steifes Brett“:** Becken und Brust drehen als ein Stück mit geraden Beinen, die Armbrust schlägt zur Seite aus, der
Schädel schlenkert, der Kiefer klappert. Von der Seite wird es starr nach hinten gebogen und kurz so gehalten. Kein eigener
Nachschwung: Das Zittern (#1529) bleibt das einzige Wackeln.

**Was man sieht:** Der Spieler blickt immer entlang der Stoßrichtung; der Rückstoß selbst läuft also in die Bildtiefe. Sichtbar
ist, was quer dazu geschieht. Deshalb die getroffene Schulter (vorn, hinten) und das Einknicken oder Zurückbiegen (Seite).

## Geprüft

`messung/` rechnet beide Haltungen Tick für Tick (vorn, hinten, beide Seiten, leicht und schwer, Serie; beim Wächter auch über
Punkte seiner Erholung) und misst an den Netzpunkten: nichts unter den Boden, Füße fest, Gelenke zu, Hände an Stab und Armbrust,
Sprung je Tick. Werte in `messung/messwerte.txt`.

## Nachbauen

```
git worktree add --detach tmp/skel 56cb0c3c            (Skelett-Zweig feat/skelett-334, Stand der Probe)
cd tmp/skel && git apply <pfad>/probe.patch && dotnet build src/SilverAndAsh.Game
sh <pfad>/film.sh <aufnahmen> "" "heute neu voll"
sh <pfad>/vergleich.sh <aufnahmen> <pfad>/ergebnis w   (und s, front)
dotnet build <pfad>/messung/mess.csproj -p:Kopie=<absolut zur Kopie>
```

`SILVERANDASH_RECOIL=neu|voll` wählt das neue Bild, `SILVERANDASH_PROBE_NOTURN=1` hält die Figuren für die Clips fest.
