# Steam-Seite: Store-Texte und Tags (Entwurf)

Issue [#959](https://github.com/flubby2222/silver-and-ash/issues/959). Stand 2026-12-22, `main` c2a94a10. Grundlage für das Gespräch über den Marketing-Plan am 25.12. **Nichts davon ist in Steamworks eingetragen**; das macht der Mensch nach seiner Abnahme.

Die Texte für die Seite sind Englisch. Sie nennen keine Vorbilder und keine anderen Spiele, keine Preise, keine Daten und keine Spielzeit. Sie beschreiben nur, was heute im Spiel ist.

## Kurzbeschreibung

Die Zeichenzahlen zählen Leerzeichen und Satzzeichen mit.

### A: Haken Kombo (Empfehlung), 268 Zeichen

<!-- short:A -->
> Strike, then shoot. Hit the same foe with melee and ranged in quick succession and the second hit is critical. A first-person action roguelike in gothic catacombs with a PS1-inspired low-poly look: new layout every run, sealed arenas, and Gorm, the Chained at the end.

### B: Haken Ort und Stimmung, 256 Zeichen

<!-- short:B -->
> Enter the catacombs alone. Iron gates slam shut, ghouls crawl at you out of the dark, and only steel and shot get you through. A gothic first-person action roguelike with a PS1-inspired low-poly look. Die, and the next run starts from zero in a new layout.

### C: Haken Aufbau im Durchlauf, 267 Zeichen

<!-- short:C -->
> Build your hunter as you go: a whip or an axe, a blunderbuss or throwing knives, new items, and a boon at every level up. A gothic first-person action roguelike with a PS1-inspired low-poly look, new catacombs every run and a chained troll waiting at the end of them.

**Empfehlung A**, weil nur dieser Haken im ersten Satz etwas sagt, das man tut und in zehn Sekunden Video sieht, und er der These „kreativ bei der Kombo aus Nah- und Fernkampf“ folgt.

Vor dem Trailer sollte die Kombo deutlicher zu sehen sein: Heute zeigt sie nur das rote Aufblitzen wie beim Kopftreffer, bei Fledermaus und Gruftwächter gar nichts (Anzeige: #1017).

## Lange Beschreibung („About This Game“)

Überschriften in Steamworks mit `[h2]…[/h2]`, Aufzählungen mit `[list][*]…[/list]`.

<!-- long:start -->
**Silver & Ash** is a gothic first-person action roguelike with a PS1-inspired low-poly look. You go into the catacombs with a blade and a pistol. What you find on the way decides how you leave them, if you leave them at all.

### Two hands, one fight

Melee and ranged sit on their own buttons, so you never have to put one away to use the other. Hit a foe with one and follow up quickly with the other, and the second hit lands as a critical. It works both ways: cut and then shoot, or shoot and then close in.

* Hold the attack to charge a melee strike
* Aim for the head
* Break off a reload with a dodge when things get close

### Keep moving

Jumping, dashing and dodging run on stamina, and so do charged strikes. Most attacks announce themselves before they land. Read them, get out of the way, and hit back.

### A new layout every run

* Rooms are built by hand and put together differently for every run
* Combat rooms seal behind iron gates until nothing in them is left alive
* Locked treasure rooms need a key
* Some walls hide more than stone
* Teleporters save you the long way back

### Build your hunter

* Melee: a silver blade, a club, a hunting axe, a whip that drags lighter enemies to you
* Ranged: pistol, rifle, blunderbuss, stake crossbow, throwing knives
* Some weapons carry effects that mark, burn, chill, stun or drain
* Items change how you move, reload and survive
* Every level up offers you a choice of boons

### What waits down there

Ghouls that crawl out of the dark. Bats that dive and spit blood. And at the end, **Gorm, the Chained**: a troll with a club and a chain who breaks the columns you hide behind and sends stones falling from the ceiling when he gets desperate.

Die, and your level, weapons and items are gone. The next run is a new one.
<!-- long:end -->

### Zusatzblock „geplant“ (erst nach Entscheidung des Menschen)

Nur einsetzen, wenn die Seite auch das Vollspiel ankündigen soll. Die Review-Doku verlangt, Geplantes klar als solches zu kennzeichnen (Quelle unten).

> ### Planned for the full game
>
> * A hub between runs with permanent unlocks
> * A tutorial
> * More skills

## Belege

### In der Demo vorhanden

Die Demo enthält nach [ADR 0013](../entscheidungen/0013-steam-fahrplan-demo-und-vollspiel.md) alles bis 0.13 Gebaute und endet mit dem Sieg über Gorm (Entscheidung in #967). Was nach 0.13 gemergt ist, steht in `CHANGELOG.md` unter *Unveröffentlicht*; die Tabelle nimmt an, dass es mit in die Demo kommt.

| Aussage | Beleg |
|---|---|
| Ego-Sicht, Action-Roguelike | [ADR 0001](../entscheidungen/0001-projektgrundlagen.md) |
| Gothic, PS1-nah, Low-Poly | ADR 0010, `docs/design/art-bible.md` |
| Katakomben | ADR 0011, `src/SilverAndAsh.Core/Gameplay/LevelZero.cs` |
| Start mit Klinge und Pistole | `src/SilverAndAsh.Core/Gameplay/Player.cs` |
| Nah und Fern auf eigenen Tasten | `src/SilverAndAsh.Game` (linke und rechte Maustaste) |
| Kombo: schneller zweiter Treffer mit der anderen Waffe ist kritisch | #1016, PR #1387, `Core/Gameplay/WeaponCombo.cs`, `combo` in `assets/balance.json` |
| Aufgeladener Schlag, Ausdauer | `Core/Gameplay/MeleeCharge.cs`, `Stamina.cs` |
| Kopftreffer | #1016 („zusätzlich zum Kopftreffer“), `Core/Gameplay/Damage.cs` |
| Nachladen, Abbruch durch Ausweichen | `Core/Gameplay/Magazine.cs`, #1025 |
| Sprung, Dash, Ausweichen | `CHANGELOG.md` (#994, #1025), `Core/Gameplay/Player.Steps.cs` |
| Die meisten Angriffe werden angekündigt (Ausnahme: Gorms spätere Sturmläufe in Phase 2 starten ohne Ausholen) | `docs/design/kampf-pfeiler.md`, `CHANGELOG.md` (Gorm, Ghul, Gruftwächter), `gorm.chargeRepeatWindUp` in `assets/balance.json` |
| Neuer Aufbau je Durchlauf aus handgebauten Räumen | `Core/World/LevelGenerator.cs`, `assets/rooms/` |
| Fallgitter schließen Kampfräume | `CHANGELOG.md` (Fallgitter), `Core/World/GratePlacement.cs` |
| Verschlossene Schatzräume, Schlüssel | `Core/World/RoomKind.cs`, `CHANGELOG.md` (Schlüssel) |
| Geheimraum hinter einer Wand | `Core/World/RoomKind.cs`, `CHANGELOG.md` (#985) |
| Teleporter | `Core/World/TeleporterPlan.cs`, `CHANGELOG.md` (#854) |
| Vier Nahkampf-, fünf Fernwaffen; Peitsche zieht heran | `Core/Gameplay/Weapons.cs` |
| Effekte: Marked, Cleansing Flame, Grave Chill, Stun, Leech | `Core/Gameplay/StatusEffects.cs` |
| Gegenstände ändern Bewegung, Nachladen, Überleben | `Core/Gameplay/Items.cs`, `ItemEffects.cs` (Hunter's Boots, Quickdraw Holster, Ashen Heart) |
| Segen bei jedem Stufenaufstieg | `Core/Gameplay/Boon.cs`, ADR 0004 |
| Ghule, Fledermäuse mit Blutgeschossen | `Core/Gameplay/Ghoul.cs`, `Bat.cs`, `Projectile.cs` |
| Gorm: Troll mit Keule und Kette, Säulen brechen, Steine fallen in Phase 2 | `Core/Gameplay/Gorm.cs`, `ColumnWear.cs`, `CHANGELOG.md` |
| Tod setzt Stufe, Waffen und Gegenstände zurück | ADR 0004, ADR 0011 |

### Beschlossen, noch nicht im Spiel (nicht in den Text, solange es fehlt)

| Aussage | Wann | Beleg |
|---|---|---|
| Altar mit Effekt-Wahl und erste Fähigkeit („Ash Nova“) | Demo | ADR 0013, #511 bis #514 |
| Skelett mit Armbrust | Demo | ADR 0013, #334 |
| HUD und Menü in Richtung A, mehr Requisiten und Texturen | Demo | ADR 0013, #342, #397, #214, #244 |
| Hub zwischen den Durchläufen, dauerhafte Freischaltungen | Vollspiel | Kommentar in #970 (2026-12-09), #1003, #1004, ADR-Nachtrag #1084 (noch nicht gemergt) |
| Tutorial | Vollspiel | #1005 |
| Lexikon im Hub | nach der Demo | #1313 |
| Weitere Fähigkeiten, Zwischenboss-Räume, Brunnen mit Wirkung, neue Raumgestaltung | Vollspiel | ADR 0013 |
| Händler | offen, kommt mit dem neuen Raum-Set | Kommentar in #197 |

### Nicht behaupten

| Nicht schreiben | Grund |
|---|---|
| Koop, Mehrspieler | Nicht in 1.0 (ADR 0011) |
| Controller-Unterstützung, Steam Deck | Gespielt wird nur mit Tastatur und Maus |
| Dauerhafter Fortschritt | Nicht gebaut. Gemerkt wird nur, welche Stücke je gefunden wurden; das bringt keinen Vorteil (`Core/Discovery/`) |
| Kerker, Schlosshalle, mehrere Gebiete | Nur die Katakomben (ADR 0011) |
| Kampf gegen Vampire | Es gibt noch keinen Vampir-Gegner |
| Gruftwächter (Name oder Bild als Zusage für die Demo) | Im Spiel (#940), aber ADR 0013 zählt ihn zum Vollspiel; siehe offene Fragen |
| Händler, Silber als Währung zum Ausgeben | Es gibt nichts zu kaufen |
| Wirkung des Brunnens | Noch keine echte Belohnung |
| Zahlen (Schaden, Zeitfenster, Raumzahl, Spielzeit) | Vorläufig |
| Story, Lore, Zwischensequenzen | Nicht in 1.0 (ADR 0011) |
| Knappe Munition | Nachschub ist unbegrenzt |

## Tags

Die Reihenfolge zählt: Die ersten fünf sollen das Bild klar machen, höchstens 20 werden berücksichtigt. Alle Namen stehen so in Steams Liste der beliebten Tags.

| Nr. | Tag | Begründung |
|---|---|---|
| 1 | Action Roguelike | Genauestes Untergenre; Steam gewichtet genaue Tags stärker als breite |
| 2 | First-Person | Trennt das Spiel sofort von den vielen Roguelikes mit Draufsicht |
| 3 | Gothic | Setting und wichtigstes Unterscheidungsmerkmal |
| 4 | Hack and Slash | Nahkampf ist die halbe Kombo |
| 5 | FPS | Fernkampf in Ego-Sicht; erreicht das Publikum der Retro-Shooter |
| 6 | Retro | PS1-nahe Optik |
| 7 | Dungeon Crawler | Räume, Schlüssel, Truhen, Geheimraum |
| 8 | Dark Fantasy | Ton der Welt: Ghule, Troll, Blut |
| 9 | Procedural Generation | Neuer Aufbau je Durchlauf |
| 10 | Roguelike | Tod setzt alles zurück, kein dauerhafter Fortschritt |
| 11 | Swordplay | Klinge ist die Startwaffe |
| 12 | Shooter | Zweite Hälfte der Kombo |
| 13 | Difficult | Der Mensch: das Spiel wird „recht herrausfordernd“ (#967) |
| 14 | Singleplayer | Nur allein spielbar |
| 15 | Dark | Lichtstimmung der Katakomben |
| 16 | Atmospheric | Klang und Licht tragen die Stimmung |
| 17 | Perma Death | Ergänzt Nr. 10 |
| 18 | Loot | Waffen und Gegenstände in Truhen und vom Boss |
| 19 | Action | Breit, deshalb weit hinten |
| 20 | Indie | Breit, deshalb zuletzt |

Bewusst nicht gesetzt: **Roguelite** (erst mit dauerhaften Freischaltungen; dann Nr. 10 ersetzen), **Vampires** (erst, wenn ein Vampir vorkommt), **Horror** (kein Grusel als Ziel), **Fast-Paced** (die Kampf-Pfeiler sagen bedacht statt hektisch), alle Koop-Tags. Einen Tag für „Low-Poly“ oder „PSX“ habe ich in der Liste der beliebten Tags nicht gefunden; im Tag-Assistenten nachsehen.

## Genre- und Feld-Angaben

| Feld | Vorschlag |
|---|---|
| Genre | Action, Indie |
| Spielerzahl | Single-player |
| Sprachen | Oberfläche und Text: English. Keine Sprachausgabe, keine Untertitel |
| Controller | keine Angabe (nicht unterstützt) |
| Plattform | Windows |
| Errungenschaften, Cloud-Speicher, Sammelkarten | nicht angeben (nicht gebaut) |

Die Feldnamen für Genre und Funktionen habe ich in der Doku nicht vollständig gefunden; beim Eintragen im Editor prüfen.

## Steams Regeln

Gelesen am 2026-12-22.

| Regel | Quelle |
|---|---|
| Kurzbeschreibung: „limited to a few hundred characters“, nur reiner Text, keine zeitgebundenen Angaben wie „Now Available“, keine vollständigen Funktionslisten. Die Doku nennt **keine genaue Zahl**; 300 ist die verbreitete Angabe, im Editor prüfen | https://partner.steamgames.com/doc/store/page/description |
| Lange Beschreibung: Formatierung und Bilder erlaubt (je unter 5 MB, zusammen unter 15 MB); verboten sind Links (auch QR und ausgeschriebene Adressen), nachgebaute Steam-Knöpfe und Werbung für andere Produkte | ebenda |
| Keine Links zu Webseiten, keine nachgebaute Steam-Oberfläche, keine Verweise auf andere Spiele | https://partner.steamgames.com/doc/store/page |
| Tags: mindestens 5 vor der Veröffentlichung, bis zu 20 empfohlen, Reihenfolge gewichtet; unpassende Tags entfernen | https://partner.steamgames.com/doc/store/tags |
| Englisch ist Standard und Ersatzsprache, das englische Feld muss gefüllt sein. Gezeigte und beschriebene Funktionen sollen im Build sein, Späteres muss gekennzeichnet sein; keine Preise, keine Termine; Sprachen erst angeben, wenn sie im Spiel sind; mindestens fünf Screenshots als Gameplay markieren | https://partner.steamgames.com/doc/store/review_process |

Unsicher: Die Review-Doku beschreibt die Prüfung gegen den Build. Ob eine „Coming Soon“-Seite Geplantes nennen darf, sagt sie nicht ausdrücklich. Darum steht Geplantes hier nur als getrennter, gekennzeichneter Block.

## Offene Fragen an den Menschen

1. **Sprachen der Seite:** nur Englisch oder Englisch und Deutsch? Englisch ist Pflicht. Eine deutsche Seite ändert nichts daran, dass das Spiel nur Englisch kann; das steht dann in der Sprachtabelle.
2. **Dauerhafter Fortschritt:** Er gehört zu deiner Einordnung des Genres, ist aber noch nicht gebaut. Soll die Seite ihn als geplant nennen (Zusatzblock) oder erst, wenn der Hub steht?
3. **„Vampire hunter“:** Das Wort ist als Genre-Signal nützlich, aber im Spiel kommt noch kein Vampir vor. Darum steht es in keiner Fassung. Kommt ein Vampir-Gegner, oder soll der Text nur vom Jäger sprechen?
4. **Gruftwächter in der Demo?** Er ist gebaut und steht kurz vor Gorm, ADR 0013 zählt ihn zum Vollspiel.
