# Bedienung und Startparameter

Tasten und Kommandozeile. Gelesen wurden die Eingabe- und Startdateien in `SilverAndAsh.Game` und `Core` ([Program.cs](../../src/SilverAndAsh.Game/Program.cs), [LaunchOptions.cs](../../src/SilverAndAsh.Core/LaunchOptions.cs)). Stand der Prüfung 2026-12-14 (Tasten, Startparameter), 2026-12-24 (Menüs und Einstellungen: [MenuLayout.cs](../../src/SilverAndAsh.Core/Presentation/MenuLayout.cs), [GameSettings.cs](../../src/SilverAndAsh.Core/GameSettings.cs)); die Tastenbelegung ist im Code festgelegt, ein Menü zum Umbelegen wurde nicht gefunden (ungeprüft).

## Tasten (ist so)

| Taste | Wirkung |
| --- | --- |
| W, A, S, D | gehen ([Spieler](spieler.md)) |
| Leertaste | springen |
| linke Umschalttaste | Ausweichen |
| Maus | umsehen |
| linke Maustaste | Nahkampf: gedrückt halten lädt auf, Loslassen schlägt ([Waffen](waffen.md)) |
| rechte Maustaste | Fernkampf schießen |
| R | nachladen |
| 1, 2, 3 oder Mausrad | Fernkampfplatz wählen |
| F | benutzen: Truhe, Tür, Beute, Treppe, Brunnen ([Beute](beute.md), [Level](level.md)) |
| X | Bonuswahl öffnen und schließen, solange ein Bonus wartet; gewählt wird per Klick oder mit 1 bis 4 ([BoonWindow.cs](../../src/SilverAndAsh.Game/Rendering/BoonWindow.cs)) |
| G | Ausrüstungsseite |
| Tab | Kartenseite (nicht mit Alt) |
| T | Reiseziel wählen, auf einem freigeschalteten Teleporter |
| Pfeiltasten, D-Pad oder Klick; Enter, A, Doppelklick oder der Knopf darunter | auf der Kartenseite: freigeschalteten Teleporter wählen und hinreisen; B schließt die Karte ([Level](level.md)) |
| Esc | Menü / Pause |
| Alt + Eingabe | Vollbild |
| N | Ton stumm |
| F9 | die letzten 5 Sekunden Spiel als GIF nach `%LOCALAPPDATA%\SilverAndAsh\recordings` schreiben (die 20 neuesten bleiben; gelöscht werden nur Dateien mit dem Namen `clip-<Zeit>.gif`); abschaltbar in den Einstellungen („Clip recorder“) |
| L | Beschriftungen (nur im Schauraum und auf der Prüfstrecke) |
| F5 | Balancing neu laden, nur in der Debug-Version |

Ist die Maus für ein Fenster im laufenden Spiel freigegeben (Bonuswahl, Ausrüstungsseite, Kartenseite, Reisefenster), gelten Gehen, Springen, Ausweichen, F und R weiter; es entfallen Umsehen, Maustasten, 1/2/3 und Mausrad (`Program.cs`: `keysWithFreeMouse`, [RaylibInput.Read](../../src/SilverAndAsh.Game/Input/RaylibInput.cs)). Gar keine Eingabe gibt es mit freier Maus ohne solches Fenster, im Esc-Menü und auf dem Endbildschirm (Letzteres nach dem Kommentar zu `frozen` in Program.cs: ungeprüft im Einzelnen). Was die Seiten im Einzelnen zeigen, steht bei [HUD](hud.md). Auf der Ausrüstungsseite blättert das Mausrad durch die Gegenstände.

## Menüs und Einstellungen (ist so)

Das Titelbild hat „Start“, „Settings“ und „Quit“; das Pausenmenü (Esc) „Resume“, „Settings“, „Back to title“ und „Quit“. „Quit“ fragt nach, „Cancel“ steht oben. Im Bogen des Pausenmenüs zeigen vier Spitzbogenfenster aus rotem Glas das Leben: Jedes steht für ein Viertel des Höchstlebens und ist von unten gefüllt ([TafelParts.cs](../../src/SilverAndAsh.Core/Presentation/TafelParts.cs)).

Das Einstellungsmenü ([SettingsMenu.cs](../../src/SilverAndAsh.Game/Rendering/SettingsMenu.cs)) ist von beiden aus erreichbar. Die Einstellungen stehen auf drei Seiten mit Reitern oben: **Gameplay** (auch die Anzeige), **Audio**, **Controls** (#1805); der Reiter der offenen Seite ist golden. Die Seite wechselt ein Klick auf ihren Reiter oder **Q** (zurück) und **E** (vor), am Ende herum. Beim Wechsel ist die erste Zeile gewählt, beim Öffnen immer Gameplay. Jede Seite ist ganz zu sehen, geblättert wird nichts; „Back“ steht auf jeder Seite unten. **Auf/Ab** wählt eine Zeile und läuft um.

| Eintrag | Bedeutung |
| --- | --- |
| **Seite Gameplay** | |
| Camera shake | Stärke jedes Kamerawackelns und des kurzen Zooms beim Konter, 0 bis 100 %, ab Werk 100 %; bei 0 gibt es beides nicht ([Trefferzustände](trefferzustaende.md)) |
| Hit-stop | wie lange das Bild beim Nahkampftreffer anhält, 0 bis 100 %, ab Werk 100 %, 0 % = aus ([Trefferzustände](trefferzustaende.md)) |
| Enemy health bars | On oder Off, ab Werk On; schaltet die Balken über allen Gegnern, der Rahmen des Bosses bleibt ([HUD](hud.md)) |
| Damage numbers | On oder Off, ab Werk On; zeigt den Schaden über getroffenen Gegnern ([HUD](hud.md)) |
| Minimap | On oder Off, ab Werk On; Off lässt die Ecke unten links frei, auch der Rahmen fehlt ([HUD](hud.md#minimap-ist-so)) |
| Rotating minimap | On oder Off, ab Werk On; On: Die Minimap dreht mit, die Blickrichtung ist oben. Off: Norden bleibt oben. Ohne Minimap ist die Zeile gedämpft und ändert nichts ([HUD](hud.md#minimap-ist-so)) |
| Fast walk out of combat | On oder Off, ab Werk Off; schnelleres Laufen, solange in der Ebene kein Gegner da ist ([Spieler](spieler.md)) |
| Clip recorder (F9) | Off, On oder No HUD, ab Werk On; mit „No HUD“ fehlt im GIF das HUD. Bildhöhe und Bildrate des GIF stehen als `clipHeight` und `clipFramesPerSecond` in `settings.json` ([SettingsFile.cs](../../src/SilverAndAsh.Core/SettingsFile.cs)) |
| Display | Fenster oder Vollbild |
| **Seite Audio** | |
| Master volume, Effects volume, Ambience volume | Lautstärke gesamt, Effekte, Umgebung |
| **Seite Controls** | |
| Mouse sensitivity | Mausempfindlichkeit |
| **Auf jeder Seite** | |
| Back | zurück |

## Kein Ton? (ist so)

Der Reihe nach prüfen:

1. **Regler „Master volume“** in den Einstellungen: Bei 0 % ist alles stumm. Der Wert bleibt auch nach einem Update, weil die Einstellungen außerhalb des Spielordners liegen (`%LOCALAPPDATA%\SilverAndAsh\settings.json`).
2. **Fenster im Hintergrund:** Solange das Spiel nicht vorn ist (Alt+Tab, minimiert), ist der Ton aus; zurück im Spiel gilt wieder der eingestellte Wert, und ein mit N stummgeschaltetes Spiel bleibt stumm (#1807, [FocusPause.cs](../../src/SilverAndAsh.Core/Input/FocusPause.cs)).
3. **Taste N** schaltet den Ton stumm und wieder an, auch auf dem Titelbild ([GameLoop.cs](../../src/SilverAndAsh.Game/GameLoop.cs)). Nach einem Neustart ist der Ton wieder an.
4. **Windows:** richtiges Ausgabegerät gewählt, und das Spiel im Lautstärkemixer nicht leise oder stumm? Nach einem Wechsel des Geräts das Spiel neu starten (ob es einem Wechsel im laufenden Betrieb folgt: ungeprüft).
5. **Fehlende Dateien:** Das ZIP ganz entpacken; der Ordner `assets\audio` gehört neben die `.exe`. Fehlen Klänge, bleibt das Spiel ganz oder teilweise stumm ([SoundPlayer.cs](../../src/SilverAndAsh.Game/Audio/SoundPlayer.cs)). So fehlte in v0.11.0 die Musik (Issue #422, behoben).

Das Log hilft dabei: Die neueste Datei in `%LOCALAPPDATA%\SilverAndAsh\logs` nennt beim Start und nach jeder Änderung die Zeile `Volume settings: …` mit Master, Effekten, Umgebung und der daraus folgenden Gesamtlautstärke; bei Master 0 % ist es eine Warnung ([VolumeLog.cs](../../src/SilverAndAsh.Core/Logging/VolumeLog.cs)). Die Taste N steht als eigene Zeile darin, fehlende Dateien und ein fehlendes Tongerät stehen als Warnungen darin. Das Log bleibt auf dem Rechner.

## Startparameter (ist so)

Aufruf: `dotnet run --project src/SilverAndAsh.Game -- <Optionen>`. Ein unbekannter Parameter bricht mit einer Fehlermeldung samt Liste der bekannten ab (`LaunchOptions.Parse`).

| Option | Bedeutung |
| --- | --- |
| `--level <name>` | Level; Standard ist das erzeugte (`generated`) |
| `--seed <zahl>` | fester Grundriss und feste Gegner ([level-format.md](../level-format.md)) |
| `--give <waffe oder gegenstand>[:<effekt>]` | Ausrüstung zu Beginn ([Statuseffekte](statuseffekte.md)) |
| `--no-enemies` | ohne Gegner |
| `--room <datei>` | einen Raum aus einer Vorlage ([musterraum.md](../musterraum.md)) |
| `--window <BxH>` | Fenstergröße, Breite und Höhe je 200 bis 7680 |
| `--speed <0.5-2>` | Spielgeschwindigkeit |
| `--input-script <datei>` | spielt Tasten und Mausklicks aus einer Textdatei, ohne Tastatur und Maus ([Eingabe-Skript](../eingabe-skript.md)) |
| `--showroom`, `--look <1-4>` | Schauraum (`--look` nur damit) |
| `--course` | Prüfstrecke ([pruefstrecke.md](../pruefstrecke.md)) |
| `--photo`, `--clip`, `--bench`, `--out` | Bildschirmfotos, Clips, Messläufe ([foto-skript.md](../foto-skript.md)); `--out` nur mit `--photo`, `--clip` oder `--hidden --input-script` |
| `--clip-times` | schreibt zu jedem Bild eines Clips die Zeit mit und nennt das längste; nur mit `--clip` und `--hidden` ([foto-skript.md](../foto-skript.md)) |
| `--hidden` | verborgen: kein Fenster, kein Ton, der Datenordner des Spielers bleibt unberührt; nur mit `--photo`, `--clip`, `--bench` oder `--input-script`; bei `--photo`, `--clip` und `--input-script` nur mit `--out` ([foto-skript.md](../foto-skript.md), [eingabe-skript.md](../eingabe-skript.md)) |
| `--smoke` | Rauchtest, nur allein |

Einschränkungen: In der Release-Version brechen `--smoke`, `--showroom`, `--course`, `--bench`, `--photo`, `--clip`, `--clip-times`, `--hidden`, `--look`, `--window`, `--speed`, `--give` und `--input-script` mit der Meldung ab, sie gingen nur in der Debug-Version (`dotnet run`); die Release-Version startet dann nicht. Die genauen Wertebereiche und Kombinationsverbote jeder Option sind nur für die oben genannten gelesen; der Rest: ungeprüft.
