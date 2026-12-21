# Neue Gegenstände und Waffen – Prüfliste

Diese Liste sagt, was alles beachtet und gebaut werden muss, wenn ein neuer Gegenstand (Item, passiv) oder eine neue Waffe ins Spiel kommt. Sie gilt für die Leitung beim Schreiben der Issues und für jede Sitzung, die daran arbeitet (Auftrag des Menschen am 2026-12-21, Issue #1368).

Die Liste ersetzt nicht die Stil-Dokumente. Bei Bild und Ton gelten [art-bible.md](art-bible.md) und [audio-bible.md](audio-bible.md). Wie Beute heute funktioniert, steht in [wiki/beute.md](../wiki/beute.md) und [wiki/waffen.md](../wiki/waffen.md); Umfang und Regeln in [ADR 0008](../entscheidungen/0008-ausruestung-haendler-waffenkammer.md) und [ADR 0011](../entscheidungen/0011-umfang-von-1-0.md).

## Ablauf

1. **Umfang prüfen.** Gehört das Stück zu 1.0 (ADR 0008, 0011)? Sonst ein Issue mit Label `später`.
2. **Ein Design-Issue und ein Code-Issue, getrennt.** Zuerst entstehen Modell und Bewegung als Probestück außerhalb des Spiels, dann urteilt der Mensch, erst danach folgt der Einbau. Jedes Urteil trägt die Leitung in [abnahmen.md](abnahmen.md) ein.
3. **Bewegungen und Effekte als Film vorlegen** (mp4), nie nur als Standbild. Daneben liegt das Blatt mit Einzelbildern.
4. **Vor dem Vorlegen selbst prüfen:** vergrößert ansehen und ehrlich beschreiben, was noch von der Vorlage abweicht.

## Für jedes Stück (Gegenstand und Waffe)

| # | Was | Wo / Werkzeug |
| --- | --- | --- |
| 1 | **Eigener Name**, auf Englisch, nichts aus Castlevania, Devil May Cry, Vampire Hunter D oder Hellsing | Issue, `Items.cs` bzw. `Weapons.cs` |
| 2 | **Werte nur in `assets/balance.json`**, mit Kommentar; dazu passend `Balance.cs` und `BalanceFile.cs`. Tests rechnen mit `Balance.Default`, nie mit festen Zahlen | `assets/balance.json`, [balancing.md](../balancing.md) |
| 3 | **Beute-Vorrat und Seltenheitsstufen:** in welchen Stufen das Stück vorkommt und wo es zu finden ist (Truhe, Händler, Boss-Fund) | `balance.json` → `loot`, `ItemLoot.cs`, `EquipmentDrop.cs` |
| 4 | **Wirkung in `Core`**, ohne Raylib, als eigene Methode oder als Tabelleneintrag, nicht als weiterer Zweig in einer großen Methode | `ItemEffects.cs`, `Player.Items.cs` |
| 5 | **Modell per Blender-Python**, Stil nach der art-bible: keine schwebenden Teile, Beschläge eingelassen, sichtbare Rückseite, Farbstärke etwa auf dem Niveau von Rot | `tools/models/` (z. B. `gegenstaende3.py`), danach `bestand.py`, `check_closed.py`, `durchdringung_check.py` |
| 6 | **Herkunft und Prüfsumme:** eine Zeile in `assets/HERKUNFT.md` (Skript und Datum), `models.sha256` neu erzeugen | `tools/models/checksums.py` |
| 7 | **Kartenbild:** immer eine Vorder- oder Seitenansicht, in der das Stück gut erkennbar ist (Urteil vom 2026-12-21) | `tools/models/kartenbild.py`, `CardPictureChoice.cs`, `GearCards.cs` |
| 8 | **Am Boden:** schwebt frei, ohne Platte, mit Seltenheitsschimmer (Aufleuchten, Bodenschein, Funken, art-bible Regel 31); dazu ein Foto in der Szene mit allen Stücken am Boden | `LootModels.cs`, `LootShimmerScenes.cs` |
| 9 | **Aus der Truhe:** Das Stück braucht ein liegendes Modell, sonst zeigt die Truhe beim Zerbrechen nur den Ersatzbalken (#1312) | `ShellSplit`, `Discovery/PieceDiscovery.cs` (ab PR zu #1312) |
| 10 | **HUD-Zeichen** (einfach und doppelt groß), danach den Atlas prüfen | `tools/hud/hud_teile.py`, `hud_atlas_doppelt.py`, `hud_atlas_pruefen.py` |
| 11 | **Klang:** Aufnehmen und Benutzen als Eintrag in der Klang-Tabelle (`KindFor`). Eine neue Geräusch-Kategorie bekommt zuerst eine Hörprobe beim Menschen | `SoundCues.cs`, `KindForTableTests.cs` |
| 12 | **Fotos:** Szenen für Kartenbild, Boden und Wirkung; die Liste der Szenen im Test nachziehen | `PhotoScenes.cs`, `tests/…/Photos/photo-scenes.txt`, [foto-skript.md](../foto-skript.md) |
| 13 | **Ausstellungsraum,** falls das Stück dort gezeigt wird | `Showroom/ShowroomPiece.cs` |
| 14 | **Tests mit Gegenprobe:** Wirkung, Werte aus `Balance.Default`, Beute-Vorrat; ein Test wird rot, wenn man die Stelle kaputt macht | `tests/SilverAndAsh.Core.Tests/Gameplay/` |
| 15 | **Doku:** Wiki-Seite (`beute.md` bzw. `waffen.md`), `CHANGELOG.md` unter *Unveröffentlicht*, nach dem Merge eine Zeile in der [Spieltest-Liste](../spieltest-liste.md), neue Begriffe ins [Glossar](../glossar.md) | `docs/` |

## Zusätzlich für Waffen

| # | Was | Wo / Werkzeug |
| --- | --- | --- |
| W1 | **Werte:** Schaden, Tempo, Magazin, Nachladen, Abklingzeit; bei Nahkampf der Trefferkegel. Gegen Gruppen messen (keine Waffe trifft viele Gegner auf einmal, außer sie soll es) | `Weapons.cs`, `Damage.cs`, `MeleeStrike.cs`, `tools/gruppen-treffer.py`, `tools/peitschen-raster.py` |
| W2 | **Haltung in der Ich-Sicht:** Die Armhaltung orientiert sich am Original. Bei sichtbarer Hand läuft der Unterarm gerade in die Manschette (0°, kein Knick, kein zweites Handgelenk); es zählt das Bild, nicht der Messwert | `WeaponPose.cs`, `HandsMotion.cs` |
| W3 | **Bewegungen:** Ziehen, Angriff bzw. Schuss, die Folge zwischen zwei Schüssen, Nachladen, Wegstecken. Jede Bewegung als mp4 vorlegen | Animationsdesigner, `tools/animation/` |
| W4 | **Modell der Waffe:** kein Mündungsfeuer am Modell (das ist ein Effekt); die Hand greift sauber, nichts dringt durch | `WeaponModels.cs`, `WeaponViews.cs` |
| W5 | **Waffen-Bild im HUD:** drehendes 3D-Modell (art-bible Regel 32); Wurfwaffen im Fächer | `WeaponPicture.cs`, `WeaponPictureScenes.cs` |
| W6 | **Effekte:** Mündungsfeuer, Treffer, Spur; Farbstärke angeglichen | Effektdesigner |
| W7 | **Trefferzustände und Rückstoß** prüfen | [trefferzustaende.md](trefferzustaende.md), `Knockback.cs` |
| W8 | **Bot:** Der Bot kann die Waffe benutzen; ein Bot-Durchlauf ohne Befund gehört zum Test | `tools/SilverAndAsh.BotRun/` |

## Was die Leitung ins Issue schreibt

- welche Zeilen dieser Liste das Issue abdeckt und welche später kommen (mit Issue-Nummer)
- die geltenden Urteile des Menschen zu diesem Stück
- Risikoklasse und Modell der Sitzung
