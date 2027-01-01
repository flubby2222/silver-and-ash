# Neue Gegenstände und Waffen – Prüfliste

Diese Liste sagt, was alles beachtet und gebaut werden muss, wenn ein neuer Gegenstand (Item, passiv) oder eine neue Waffe ins Spiel kommt. Sie gilt für die Leitung beim Schreiben der Issues und für jede Sitzung, die daran arbeitet (Auftrag des Menschen am 2026-12-21, Issue #1368).

Die Liste ersetzt nicht die Stil-Dokumente. Bei Bild und Ton gelten [art-bible.md](art-bible.md) und [audio-bible.md](audio-bible.md). Wie Beute heute funktioniert, steht in [wiki/beute.md](../wiki/beute.md) und [wiki/waffen.md](../wiki/waffen.md); Umfang und Regeln in [ADR 0008](../entscheidungen/0008-ausruestung-haendler-waffenkammer.md) und [ADR 0011](../entscheidungen/0011-umfang-von-1-0.md).

## Ablauf

1. **Umfang prüfen.** Gehört das Stück zu 1.0 (ADR 0008, 0011)? Sonst ein Issue mit Label `später`.
2. **Ein Design-Issue und ein Code-Issue, getrennt.** Vor dem Probestück wird der [Kurzauftrag](kurzauftrag.md) ausgefüllt. Zuerst entstehen Modell und Bewegung als Probestück außerhalb des Spiels, dann urteilt der Mensch, erst danach folgt der Einbau. Jedes Urteil trägt die Leitung in [abnahmen.md](abnahmen.md) ein.
3. **Bewegungen und Effekte als Film vorlegen** (mp4), nie nur als Standbild. Daneben liegt das Blatt mit Einzelbildern.
4. **Vor dem Vorlegen selbst prüfen:** vergrößert ansehen und ehrlich beschreiben, was noch von der Vorlage abweicht.

## Für jedes Stück (Gegenstand und Waffe)

| # | Was | Wo / Werkzeug |
| --- | --- | --- |
| 1 | **Eigener Name**, auf Englisch, nichts aus Castlevania, Devil May Cry, Vampire Hunter D oder Hellsing | Issue, `Items.cs` bzw. `Weapons.cs` |
| 2 | **Werte nur in `assets/balance.json`**, mit Kommentar; dazu passend `Balance.cs` und `BalanceFile.cs`. Tests rechnen mit `Balance.Default`, nie mit festen Zahlen | `assets/balance.json`, [balancing.md](../balancing.md) |
| 3 | **Beute-Vorrat und Seltenheitsstufen:** in welchen Stufen das Stück vorkommt und wo es zu finden ist (Truhe, Händler, Boss-Fund) | `balance.json` → `loot`, `ItemLoot.cs`, `EquipmentDrop.cs` |
| 4 | **Wirkung in `Core`**, ohne Raylib, als eigene Methode oder als Tabelleneintrag, nicht als weiterer Zweig in einer großen Methode | `ItemEffects.cs`, `Player.Items.cs` |
| 5 | **Modell per Blender-Python**, Stil nach der art-bible: keine schwebenden Teile, Beschläge eingelassen, sichtbare Rückseite, Farbstärke etwa auf dem Niveau von Rot (Urteile U2–U4 unten) | `tools/models/` (z. B. `gegenstaende3.py`), danach `bestand.py`, `check_closed.py`, `durchdringung_check.py` |
| 6 | **Herkunft und Prüfsumme:** eine Zeile in `assets/HERKUNFT.md` (Skript und Datum), `assets/models/models.sha256` neu erzeugen | `tools/models/checksums.py` |
| 7 | **Kartenbild:** immer eine Vorder- oder Seitenansicht, in der das Stück gut erkennbar ist (Urteil U1) | `tools/models/kartenbild.py`, `CardPictureChoice.cs`, `GearCards.cs` |
| 8 | **Am Boden:** schwebt frei, ohne Platte, mit Seltenheitsschimmer (Aufleuchten, Bodenschein, Funken, art-bible Regel 31); dazu ein Foto in der Szene mit allen Stücken am Boden | `LootModels.cs`, `LootShimmerScenes.cs` |
| 9 | **Aus der Truhe:** Das Stück braucht ein liegendes Modell, sonst zeigt die Truhe beim Zerbrechen nur den Ersatzbalken (#1312) | `ShellSplit`, `Discovery/PieceDiscovery.cs` (ab PR zu #1312) |
| 9a | **Brunnen-Lage** (Sirius’ Relief): Nach jedem neuen oder geänderten Beutemodell `dotnet run tools/well-poses.cs` ausführen und die Tabelle mitcommitten; `WellRiseTests` ist rot, solange sie nicht passt. Die erwartete Lage des Stücks dort als `[InlineData]` eintragen | `WellPoses.Table.cs`, `tests/SilverAndAsh.Core.Tests/Presentation/WellRiseTests.cs` |
| 10 | **HUD-Zeichen** (einfach und doppelt groß), danach den Atlas prüfen; Platz im HUD | `tools/hud/hud_teile.py`, `hud_atlas_doppelt.py`, `hud_atlas_pruefen.py` (Reihenfolge und neue Skripte: `KETTE`), `assets/hud/hud_parts*.json`, `HudLayout.cs` |
| 11 | **Klang:** Aufnehmen und Benutzen als Eintrag in der Klang-Tabelle (`KindFor`). Eine neue Geräusch-Kategorie bekommt zuerst eine Hörprobe beim Menschen | `GameEvent.cs` (Ereignis aus `Core`), `SoundCues.cs`, `SoundPack.cs`, `KindForTableTests.cs` |
| 12 | **Fotos:** Szenen für Kartenbild, Boden und Wirkung; die Liste der Szenen im Test nachziehen | `PhotoScenes.cs`, `CourseScenes.cs`, bei Waffen `WeaponRestScenes.cs`; `tests/…/Photos/photo-scenes.txt`, [foto-skript.md](../foto-skript.md) |
| 13 | **Ausstellungsraum,** falls das Stück dort gezeigt wird | `Showroom/ShowroomPiece.cs`, `tests/…/Showroom/showroom-layout.txt` |
| 14 | **Tests mit Gegenprobe:** Wirkung, Werte aus `Balance.Default`, Beute-Vorrat; ein Test wird rot, wenn man die Stelle kaputt macht | `tests/SilverAndAsh.Core.Tests/Gameplay/` |
| 15 | **Doku:** Wiki-Seite (`beute.md` bzw. `waffen.md`), `CHANGELOG.md` unter *Unveröffentlicht*, nach dem Merge eine Zeile in der [Spieltest-Liste](../spieltest-liste.md), neue Begriffe ins [Glossar](../glossar.md) | `docs/` |

## Bei Effekten, Schaden über Zeit und Gegnern (Regeln vom 2026-12-24)

**Beschlossen, zum Teil noch nicht im Spiel.** Die Regeln der Combo gelten seit #1593, die Effektwerte und Gorms Verlangsamung durch den Stun seit #1594. Das Taumeln samt Schonzeit gilt seit #1086, der Konter seit #1087, der Schaden beim Aufprall an Wand, Säule und Gegner seit #1035 ([Wiki](../wiki/trefferzustaende.md)). Neue Stücke werden schon nach den Regeln hier entworfen.

- **Schaden, der ohne eigenen Treffer weiterläuft**, zählt nicht für die Combo und bricht sie nicht ab; sein Kill bekommt den Bonus der laufenden Stufe (#1593). Neue Stücke dieser Art gehen denselben Weg wie die Reinigende Flamme.
- **Kein Stück gibt der Combo Extraschaden** über den ihrer Stufen hinaus (#1797: 10, 20 und 30 %). Kritische Treffer kommen nur über Kopftreffer und Boons (#1551).
- **Ein Effekt muss spürbar sein:** Als Anhalt gelten die Werte aus #1594 (Stun 1,5 s; Flamme, Grabeskälte und Markierung 4 bis 6 s; Lebensraub hat keine Dauer). Zeiten und Stärken stehen in `balance.json`.
- **Gorm wird nie angehalten**, außer durch das kurze Taumeln mit 5 s Schonzeit (#1086). Ein Effekt, der andere festhält, verlangsamt ihn nur; mehrere Verlangsamungen addieren sich nicht.
- **Ein neuer Gegner** bekommt seine Klasse (leicht, schwer, Boss) als Zeile in der Tabelle von [`WeightClass.cs`](../../src/SilverAndAsh.Core/Gameplay/WeightClass.cs) (#1086).

## Zusätzlich für Waffen

| # | Was | Wo / Werkzeug |
| --- | --- | --- |
| W1 | **Werte:** Schaden, Tempo, Magazin, Nachladen, Abklingzeit (ab #1593 bestimmen Abklingzeit und Nachladen auch, wie lange die Combo wartet: gegen die langsamste Waffe der anderen Hand prüfen); bei Nahkampf der Trefferkegel. Gegen Gruppen messen (keine Waffe trifft viele Gegner auf einmal, außer sie soll es) | `Weapons.cs`, `Damage.cs`, `GameWorld.Combat.cs`, `MeleeStrike.cs`, `tools/gruppen-treffer.py`, `tools/peitschen-raster.py` |
| W2 | **Haltung in der Ich-Sicht:** Die Armhaltung orientiert sich am Original. Bei sichtbarer Hand läuft der Unterarm gerade in die Manschette (0° zwischen Unterarm und Manschette, kein Knick, kein zweites Handgelenk); es zählt das Bild, nicht der Messwert (Urteile U5, U6). **Wer Hand oder Waffe ändert, dreht die Hand, nicht den Arm** (art-bible Regel 41): Der Arm folgt der Armnorm `docs/design/armnorm.json`; eine neue Armhaltung braucht erst die Abnahme des Menschen, dann einen Eintrag dort | `WeaponPose.cs`, `HandsMotion.cs`; Prüfung: `ArmNormTests`, `tools/waffenhaltung_pruefen.py` |
| W3 | **Bewegungen:** Ziehen, Angriff bzw. Schuss, die Folge zwischen zwei Schüssen, Nachladen, Wegstecken. Jede Bewegung als mp4 vorlegen | Animationsdesigner, `tools/animation/` |
| W4 | **Modell der Waffe:** kein Mündungsfeuer am Modell (das ist ein Effekt, Urteil U7); die Hand greift sauber, nichts dringt durch | `WeaponModels.cs`, `WeaponViews.cs` |
| W5 | **Waffen-Bild im HUD:** drehendes 3D-Modell (art-bible Regel 32); Wurfwaffen im Fächer | `WeaponPicture.cs`, `WeaponPictureScenes.cs` |
| W6 | **Effekte:** Mündungsfeuer, Treffer, Spur; Farbstärke angeglichen | Effektdesigner |
| W7 | **Trefferzustände und Rückstoß** prüfen | [trefferzustaende.md](trefferzustaende.md), `Knockback.cs` |
| W8 | **Bot:** Der Bot kann die Waffe benutzen; ein Bot-Durchlauf ohne Befund gehört zum Test | `tools/SilverAndAsh.BotRun/`, `tests/…/Bot/` |
| W9 | **Ausrichtung am Boden:** Spitze bzw. Lauf (+z der Datei) nach oben wie bei den übrigen Waffen; nichts steckt im Boden (art-bible Regel 39). Ausnahme: Die Wurfmesser („Dreistich“) behalten ihre abgenommene Form mit den Spitzen nach unten. Beute-Zeile in `WeaponLoot`, Foto `loot-shimmer-all-weapons-3m` um die Waffe ergänzen | `WeaponLoot.cs`, `LootShimmerScenes.cs`, `WeaponLootTests.cs` |
| W10 | **Farben nur aus der Waffenpalette** ([`assets/palette/waffenpalette.json`](../../assets/palette/waffenpalette.json), art-bible Palettenregel 10; [Farbtafel](waffenpalette.png)), für Modell, Beute und Karte; Hand und Ärmel zählen nicht. Auf der Karte sind außerdem der Umriss (150, 153, 158) und der durchsichtige Grund (0, 0, 0 mit Deckung 0) erlaubt. Jede neue Modelldatei kommt in die Liste `Weapons` (oder `NoWeapon`) des Tests, nie in `NotYet` oder `CardsNotYet` | prüfen mit `python tools/models/textur_pruefen.py <png> --waffe`, das Kartenbild mit `--karte`; `tests/SilverAndAsh.Core.Tests/WeaponPaletteTests.cs` |

## Urteile des Menschen, auf die sich die Liste stützt

Diese Urteile fielen im Chat und stehen hier wörtlich, damit die Liste nicht auf Quellen außerhalb des Repositorys verweist. Die Zeilen in [abnahmen.md](abnahmen.md) und die Regeln in der art-bible trägt die Leitung im nächsten Doku-PR nach.

| | Datum | Stück | Urteil (wörtlich) | Regel daraus |
| --- | --- | --- | --- | --- |
| U1 | 2026-12-21 | Kartenbilder (#1345) | „Das Bild der Items und waffen in den Karten sollte immer eine front oder seitenansicht des items / der waffe sein, in der sie/es gut erkennbar ist.“ | Kartenbild als Vorder- oder Seitenansicht |
| U2 | 2026-12-21 | Beute-Schimmer (#1354) | „Grüner und Blauer effekt sind recht stark. Lila ist recht schwach. Alles sollte etwar auf dem Level von rot liegen.“ | Farbstärke aller Stufen etwa wie Rot |
| U3 | 2026-12-21 | Parierschild (#1355) | „Das Parryschild braucht eine Rückseite (lederriemen)“ und „allerdings schweben die stacheln außen rum frei. Das sollte behoben werden.“ | sichtbare Rückseite, keine schwebenden Teile |
| U4 | 2026-12-21 | Pistole (#1358) | „Der vordere Part gefällt mir, der Übergang in den Griff aber nicht.“ Angenommen wurde dann Runde 3 mit eingelassenen Platten | Beschläge eingelassen, saubere Übergänge |
| U5 | 2026-12-21 | Ich-Sicht-Hand | „Der knick sollte nicht existieren. Ist praktisch ein Handgelenk zu viel.“ und zur Pistole „0 grad“ | Unterarm gerade in die Manschette |
| U6 | 2026-12-21 | Arm der Pistole | „Der arm ist etwas weit oben. da soll er sich von der haltung mehr am original orientieren.“ | Armhaltung am Original |
| U7 | 2026-12-21 | Pistolenmodell | „warum ist da ein Muzle flash an dem Model?“ | kein Mündungsfeuer am Modell |

## Was die Leitung ins Issue schreibt

- welche Zeilen dieser Liste das Issue abdeckt und welche später kommen (mit Issue-Nummer)
- die geltenden Urteile des Menschen zu diesem Stück
- Risikoklasse und Modell der Sitzung
