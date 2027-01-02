# Prüfstrecke

Die Prüfstrecke (englisch *test course*, Issue #718; Begriffe im [Glossar](glossar.md)) ist ein von Hand gebautes Level, in dem alle offenen Urteile eines Releases als **Stationen** hintereinander auf einem geraden Weg stehen. Anders als im [Musterraum](musterraum.md) gelten hier die **echten Spielregeln**: Gegner leben und greifen an, das Fallgitter sperrt die Arena, die Bosstür fällt zu, Gorm kämpft. So sieht und hört der Mensch beim [Spieltest](release.md) jedes Urteil so, wie es im Spiel vorkommt, ohne erst ein passendes Level suchen zu müssen.

## Starten

```powershell
dotnet run --project src/SilverAndAsh.Game -- --course
```

Nach dem Titelbildschirm stehst du am Westende des Wegs und blickst nach Osten. Dazu passt nur `--look <1-4>`; jeden anderen Schalter lehnt `--course` mit einer Meldung ab (geprüft in `CourseOptions.Check`, nicht als weiterer Zweig in `LaunchOptions.Parse`).

**Nur in der Debug-Version** (`dotnet run` baut Debug). Wie der Musterraum ist die Prüfstrecke ein Werkzeug für die Entwicklung. Die Release-Version meldet „works only in the debug version“.

**Kein Spieler stirbt:** Das Leben fällt nie unter 1. Das ist eine Regel der Welt (`GameWorld.PlayersCannotDie`), die jeder Spieler bei jedem Treffer abfragt (`Player.CannotDie`); auch ein später dazukommender Spieler hält sich daran (Issue #722, [ADR 0003](entscheidungen/0003-online-coop-offenhalten.md)). Jeder Treffer wird trotzdem gezeigt und gespielt, auch der Klang. Wer alle Waffen sehen will, hat sie von Anfang an (wie im Musterraum). **Folge:** Was vor dem Tod bewahrt, etwa das *Ashen Heart*, greift hier nie, weil es keinen Tod gibt; seine Wirkung lässt sich auf der Strecke nicht prüfen.

**Kein Eintrag in `runs.log`:** Wer auf der Strecke Gorm besiegt und die Treppe hinaufsteigt, sieht den Siegbildschirm wie im Spiel. Die Welt ist aber eine Testwelt (`GameWorld.IsTestWorld`, wie jeder Musterraum), und `RunLog.AppendRun` schreibt für sie keine Zeile. Die Balancing-Runde wertet `runs.log` aus; ein unsterblicher, voll bewaffneter Lauf darf dort nicht stehen. Außerhalb von `Core` führt kein anderer Weg ins Protokoll: `RunLog.Append` ist `internal` (Issue #722). Dasselbe gilt für die Raum-Vorschau (`--room`, Issue #754) und für Durchläufe mit `--give` (`RunStatistics.StartedWithGifts`, Issue #722): In `runs.log` stehen nur normale Durchläufe.

| Taste | Wirkung |
|---|---|
| **L** | Schilder aus- und einblenden |
| **F** | Türen öffnen, Gegenstände aufheben, Teleporter und Brunnen benutzen |
| **N** | Ton und Musik stumm |
| **1 / 2 / 3**, Mausrad | Waffe wechseln; weitere liegen an Station 1 (**F** tauscht sie gegen die geführte) |

## Die Stationen

Über dem Eingang jeder Station hängt ein Schild mit Nummer und Namen. Die Stationen liegen von West nach Ost, getrennt durch Holztüren:

| Nr. | Station | Raumart | Was zu sehen ist |
|---|---|---|---|
| 1 | **Arms** | Start | Alle Waffen in zwei Reihen an der Nordwand (eine Reihe aus neun Waffen passte auf kein Foto mehr, Issue #204), die Gegenstände *Leech* und *Ashen Heart* an der Südwand, je mit `[F]`-Hinweis; der Teleporter des Starts auf dem Weg |
| 2 | **Columns** | Start | Zwei Säulen links und rechts des Wegs, Silber neben einer, dahinter ein wacher Ghul |
| 3 | **Cracked wall** | Start | Rissige Wand in der Mitte der Nordwand, dahinter die geheime Kammer mit Truhe. **So geht sie auf:** dicht vor die Wand treten, sie ansehen, die linke Maustaste halten, bis die Nahkampfwaffe voll aufgeladen ist und zittert, dann loslassen. Jeder voll aufgeladene Nahkampfhieb aus Reichweite bricht sie auf, mit der Silberklinge wie mit der Keule; **F**, normale Hiebe und Schüsse tun nichts |
| 4 | **Portcullis** | Arena | Betritt ein Spieler sie, fallen die Gitter; ein Ghul und eine Fledermaus kommen bei der Säule heraus |
| 5 | **Teleporter** | Start | Ein zweiter Teleporter (zum Eingang gedreht) und der Brunnen „Sirius' Relief“ neben dem Weg. **Zu hören (Issue #815, Urteil offen):** das Gurgeln des Wassers, sobald man näher als 8 m kommt, aus der Richtung des Brunnens und lauter, je näher man steht – ist es zu laut, zu leise, passt die Reichweite? Mit **F** am Brunnen fällt die Münze (bei jedem Wurf); jeder zweite Wurf hat Glück, dann steigt dazu ein Funkeln auf. Danach ist der Brunnen trocken und still. Ein neuer Versuch: Strecke neu starten |
| 6 | **Boss** | Vorraum | Silber und eine Blutphiole vor dem Bossportal, dahinter der Bossraum mit Gorm |

**Eine neue Station** ist ein Eintrag in `TestCourse.Stations` (`src/SilverAndAsh.Core/Course/TestCourse.cs`): Name, Raumart, Breite in Zellen und eine Methode, die sie einrichtet (`CourseRoom.Ghoul`, `Column`, `Weapon`, `Teleporter`, `Well`, `SecretRoomNorth`, `BossRoomSouth` …). Tür und Schild entstehen von selbst. Säulen prüft dieselbe Regel wie in den erzeugten Levels (`ColumnPlacement.Check`); passt eine nicht, bricht der Aufbau mit einer Meldung ab, statt sie still wegzulassen. Ebenso bricht er ab, wenn sich zwei Räume überschneiden oder ihre Böden ohne Wand dazwischen aneinanderstoßen, auch über Eck (`CourseBuilder`, Issue #722).

### Abweichungen vom Spiel

- **Teleporter:** Der zweite Teleporter (Station 5) trägt den Ort `BossGate`, einen der Orte des Spiels. So gibt es zwei Teleporter, zwischen denen man reisen kann. Im Reisefenster heißen beide nach ihrer Station, wie auf dem Schild („1 - Arms“, „5 - Teleporter“), nicht nach dem Ort (`TeleporterPlan.Name`, Issue #722).
- **Zerbrechende Säulen:** Säulen zerbrechen nur durch Gorms Angriff. Die Säulen in Station 2 und 4 bleiben stehen; das Zerbrechen ist im Bossraum (Station 6) zu sehen, wo das Spiel selbst Säulen stellt.
- **Vampir-Waffe:** Eine Waffe mit der Eigenschaft *Vampiric* gibt es (noch) nicht als Fund. Station 1 zeigt stattdessen die beiden Gegenstände der Stufe *Vampiric*: *Leech* (heilt um einen Teil des Schadens) und *Ashen Heart* (bewahrt einmal vor dem Tod).

## Fotos

Für jede Station gibt es ein Foto mit Schildern (siehe [foto-skript.md](foto-skript.md)). Welche Schilder zu sehen sind, entscheidet die Welt selbst, nicht der Startschalter (`WorldSigns.Of` und `GameWorld.IsTestCourse`, Issue #722). Deshalb zeigen die Fotos dieselben Schilder wie `--course`, obwohl sie ihre Welt ohne `--course` bauen:

```powershell
dotnet run --project src/SilverAndAsh.Game -- --photo course-1-arms --out <leerer Ordner>
```

Die Namen sind `course-1-arms`, `course-1-arms-row`, `course-2-columns`, `course-3-cracked-wall`, `course-4-portcullis`, `course-5-teleporter` und `course-6-boss`. Die Türen auf dem Weg werden vor dem Bild mit **F** geöffnet, wie ein Spieler es täte; das Foto der Arena zeigt sie versiegelt. Die Probenblätter des Issues liegen unter `design/proben/grafik/pruefstrecke/`. Jedes Foto zeigt, wofür seine Station da ist, und ihr Schild (Issue #722); nur `course-1-arms-row` steht nah an der Waffenreihe und zeigt dafür kein Schild – mit Schild stünde die Kamera so weit weg wie im ersten Foto (Issue #736). Wo die Kamera steht, steht als Tabelleneintrag (`Shot`) in `CourseScenes.cs`, in Metern von der Nordwest-Ecke des Bodens ihrer Station aus: Wird eine Station davor breiter, wandert die Kamera mit. Die Bilder der Stationen 1, 4, 5 und 6 entstehen erst, wenn der Name des Levels verblasst ist (`CourseScenes.BannerTicks`, aus `LevelNameBanner.Seconds` in Core berechnet: 215 Ticks); in den Stationen 2 und 3 liefe sonst der wache Ghul bis vor die Kamera. Ihre Bilder entstehen nach dem ersten Tick: Der Name ist dort erst zu knapp 6 % eingeblendet, vor dem dunklen Raum der Station 2 als schwacher Schriftzug zu sehen, vor der helleren Wand der Station 3 nicht. Vorher/Nachher: `design/proben/grafik/stationsfotos-722/` und `design/proben/grafik/stationsfotos-736/`.

## Tests

`tests/SilverAndAsh.Core.Tests/Course/TestCourseTests.cs` läuft Tick für Tick vom Start durch alle Türen bis in den Bossraum und prüft die Stationen einzeln (Funde, rissige Wand, Gitter, Teleporter, Bosstür und Gorm, Bruch einer Säule im Bossraum). Ein weiterer Lauf geht bis zum Sieg auf der Treppe und prüft, dass er nicht ins Lauf-Protokoll kommt. Sie rechnen mit `Balance.Default`.
