# Klang-Bestand: was klingt und was nicht

Erster Schritt von #271 und erstes Abnahmekriterium von #1052. Stand: 2027-01-02 auf `main` (Commit 58876d1bf), aus dem Code abgelesen. Nichts davon ist angehört oder neu beurteilt: Das Dokument zählt auf, es bewertet keinen Klang.

## So liest sich die Liste

- **Ereignis / Code:** Name des Ereignisses aus `Core`. `GE` = `src/SilverAndAsh.Core/Gameplay/GameEvent.cs`, `SC` = `src/SilverAndAsh.Core/Audio/SoundCues.cs`, jeweils mit Zeilennummer. Eine Zahl bei `SC` ist der Eintrag in der Zuordnungstabelle; steht dort nur `GE`, hat das Ereignis keinen Eintrag und ist stumm.
- **Klang:** Datei in `assets/audio/` (Zuordnung Klangart → Datei: `SoundPack.cs` Zeile 46–214), **fehlt**, **bewusst ohne** (mit Beleg) oder **gewollt still** (der Code-Kommentar sagt es so, ein Urteil des Menschen dazu gibt es nicht).
- **Urteil:** letztes Urteil des Menschen mit Datum, Quelle ist [abnahmen.md](abnahmen.md) oder das genannte Issue. „–“ = keines belegt. „33er-Probe“ = „die klänge passen“ vom 29.12. zu 33 Klängen (#1743).
- **Demo:** nach [ADR 0013](../entscheidungen/0013-steam-fahrplan-demo-und-vollspiel.md), der dort als vorläufig gekennzeichnet ist; einen Demo-Zuschnitt im Code gibt es noch nicht (#961). „ja“ = vor oder mit 0.13 gebaut, im ADR genannt oder Teil von etwas, das genannt ist (Ghul, Gorm, Kampfgefühl laut #1052). „nein“ = laut ADR erst im Vollspiel.

## 1. Fernwaffen

| Aktion | Ereignis / Code | Klang | Urteil | Demo |
|---|---|---|---|---|
| Pistolenschuss | `ShotFired` GE:140, SC:693 | `p1-schuss-1..3` | 33er-Probe | ja |
| Geweihter Schuss | `ShotFired` (Consecrated), SC:693 | `p1-schuss-geweiht-1..2` | 33er-Probe | ja |
| Gewehrschuss | `ShotFired`, SC:693 | `gewehr-schuss` | A4 angenommen 25.12. | ja |
| Donnerbüchse | `ShotFired`, SC:693 | `donnerbuechse-schuss` | A angenommen 25.12. | ja |
| Pflockarmbrust, Schuss | `ShotFired`, SC:693 | `armbrust-schuss` | A gewählt 26.11. (#203) | ja |
| Wurfmesser, Wurf | `ShotFired`, SC:693 | `wurfmesser-wurf` | A angenommen 28.11. (#204) | ja |
| Nachladen beginnt (Pistole, Gewehr, Donnerbüchse, Wurfmesser teilen sich den Klang) | `ReloadStarted` GE:148, SC:694 | `p1-nachladen-start` | 33er-Probe | ja |
| Nachladen fertig (dieselben vier) | `ReloadFinished` GE:158, SC:695 | `p1-nachladen-bereit` | 33er-Probe | ja |
| Nachladen Pflockarmbrust (ein Klang für den ganzen Vorgang) | `ReloadStarted`, SC:694 | `armbrust-nachladen` | B gewählt 26.11. | ja |
| Nachladen abgebrochen | `ReloadCancelled` GE:155, `SoundCues.AddReloadStops` | nur die Pflockarmbrust bricht den laufenden Klang ab; bei den anderen vier klingt der Beginn-Klang aus, und „bereit“ entfällt. Beim Tod kommt kein `ReloadCancelled`: Die Pflockarmbrust verstummt auch dann (über `PlayerDied`), bei den anderen vier erklingt „bereit“ trotzdem noch | – | ja |
| Kugel trifft Wand, Boden, Decke (Pistole, Gewehr, Donnerbüchse) | `BulletImpact` GE:188, SC:701 | **fehlt** | – | ja |
| Pflock trifft Stein | `BulletImpact`, SC:701 | `armbrust-treffer-hart` | B gewählt 26.11. | ja |
| Kugel trifft Ghul | `GhoulHit` GE:263, `TargetHitBy` GE:253, SC:699 (keine Zeile für Schusswaffen) | **fehlt** | – (ein Schmerzlaut des Ghuls ist am 30.12. abgelehnt, Abschnitt 4; zum Einschlag der Kugel gibt es kein Urteil) | ja |
| Kugel trifft Gruftwächter | `CryptWardenHit` GE:516 | **fehlt** | – | nein |
| Kugel trifft Fledermaus, Gorm, Skelett | siehe Abschnitt 4 und 5 | Treffer-Laut des Gegners, kein Einschlag der Waffe | – | ja |
| Pflock trifft Gegner | `TargetHitBy`, SC:699 | `armbrust-treffer-fleisch` (Übungspuppe: `armbrust-treffer-hart`) | A gewählt 26.11. | ja |
| Wurfmesser steckt im Gegner | `KnifeStuck` GE:275, SC:765 | `wurfmesser-treffer-gegner` | A angenommen 28.11. | ja |
| Wurfmesser steckt im Stein | `KnifeStuck`, SC:765 | `wurfmesser-treffer-stein` | B angenommen 28.11. | ja |
| Wurfmesser prallt ab | `KnifeRicocheted` GE:283, SC:766 | `wurfmesser-treffer-stein` (vorläufig) | – | ja |
| Wurfmesser am Ende der Reichweite | Kommentar in `SoundPack.cs` Zeile 184–185 | gewollt still | – | ja |
| Angriff prallt an einem Ziel ab, das gerade nichts annimmt | `AttackDeflected` GE:175, SC:767 | `wurfmesser-treffer-stein` (Nahkampf und andere; Messer klingen beim Abprallen) | – | ja |
| Treffer auf gepanzerte Front (Gruftwächter) | `HitGuarded` GE:181 | gewollt still („makes no sound of its own“) | – | nein |
| Waffe wechseln | `WeaponSwitched` GE:161 | **fehlt** | – | ja |
| Waffe beim Tausch zurücklassen | `WeaponDropped` GE:168 | **fehlt** (das Aufnehmen klingt, Abschnitt 6) | – | ja |

## 2. Nahkampf

| Aktion | Ereignis / Code | Klang | Urteil | Demo |
|---|---|---|---|---|
| Silberklinge, Schlag ins Leere | `MeleeSwung` GE:56, SC:698 | `p1-schwung-1..2` | 33er-Probe | ja |
| Silberklinge, Treffer (bei Fledermaus und Gorm ersetzt deren Treffer-Laut den der Klinge, ebenso bei Axt und Peitsche) | `TargetHitBy`, SC:699 | `p1-treffer-1..3` | 33er-Probe | ja |
| Jagdaxt, Schlag | `MeleeSwung`, SC:698 | `axt-hieb` | C angenommen 20.11. (#201) | ja |
| Jagdaxt, Treffer weich (Gegner) / hart (Übungspuppe, Props) | `TargetHitBy`, SC:699; Props SC:861 | `axt-treffer-fleisch` / `axt-treffer-hart` | C / B angenommen 20.11. | ja |
| Jagdaxt, Aufladen | `MeleeChargeStarted` GE:66, SC:1063 | `axt-aufladen` | B angenommen 20.11. | ja |
| Peitsche, Schlag | `MeleeSwung`, SC:698 | `peitsche-schlag` | C angenommen 20.11. (#202) | ja |
| Peitsche, Treffer weich (Gegner) / hart (Übungspuppe, Props) | `TargetHitBy`, SC:699; Props SC:861 | `peitsche-treffer-fleisch` / `-hart` | B / C angenommen 20.11. | ja |
| Peitsche, Aufladen | `MeleeChargeStarted`, SC:1063 | `peitsche-aufladen` | B angenommen 20.11. | ja |
| Peitsche zieht heran | `MeleePulled` GE:88, SC:700 | `peitsche-heranziehen` | C angenommen 20.11. | ja |
| Keule, Schlag | `MeleeSwung`, SC:697 („the club has no sound yet“) | **fehlt** | – | ja |
| Keule, Treffer | `TargetHitBy`, SC:699 (keine Zeile) | **fehlt**; bei Fledermaus, Gorm und Skelett klingt deren Treffer-Laut, Ghul, Gruftwächter und Übungspuppe bleiben stumm | – | ja |
| Aufladen Silberklinge und Keule | `MeleeChargeStarted`, SC:1063 (nur Axt und Peitsche) | **fehlt** | – | ja |
| Aufladen stockt oder verfällt | `MeleeChargeStalled` GE:73, `MeleeChargeDropped` GE:79 | stoppt den Aufladeklang von Axt und Peitsche, solange er noch nicht voll ist; kein eigener | – | ja |
| Taumeln durch geladenen Schlag | `EnemyStaggered` GE:95 | **fehlt** („Nothing is heard or drawn from it yet“) | – | ja (#1052) |
| Konter ausgelöst | `EnemyCountered` GE:104 | **fehlt**; Hörprobe vorgesehen (#1087) | – | ja (#1052) |
| Konter kommt an, Gegner fliegt | `CounterLanded` GE:115 | **fehlt** | – | ja (#1052) |
| Geschleuderter Gegner prallt auf | `EnemyImpact` GE:132 | **fehlt** | – | ja (#1052) |
| Geschoss mit dem Schlag zerschlagen (Parierschild) | `ProjectileParried` GE:302 | **fehlt** | – | ja |

## 3. Der Spieler: Bewegung, Schaden, Fortschritt

| Aktion | Ereignis / Code | Klang | Urteil | Demo |
|---|---|---|---|---|
| Schritte (ein Satz für jeden Untergrund) | `PlayerStepped` GE:777, SC:704 | `p1-schritt-l1..3`, `-r1..3` | 33er-Probe | ja |
| Schritte je Untergrund (Holz, Gitter, Stroh …) | kein Untergrund im Ereignis | **fehlt** | – | ja |
| Sprung | `PlayerJumped` GE:801, SC:706 | `p1-sprung` | 33er-Probe | ja |
| Landen ab 0,6 m Fallhöhe | `PlayerLanded` GE:815, SC:709 (Schwelle SC:539) | `p1-landung` | 33er-Probe | ja |
| Dash in der Luft | `PlayerDashed` GE:804, SC:707 | `p1-dash` | 33er-Probe | ja |
| Ausweichen am Boden | `PlayerDodged` GE:807, SC:708 | `p1-dash` (derselbe) | 33er-Probe | ja |
| Spieler wird getroffen | `PlayerHit` GE:780, SC:705 | `p1-schmerz` | 33er-Probe | ja |
| Spieler stirbt | `PlayerDied` GE:783 | **fehlt** (nur der Schmerzlaut des letzten Treffers) | – | ja |
| Aschenherz zerbricht statt Tod | `AshenHeartBroke` GE:789 | **fehlt** („No sound yet“) | – | ja |
| Geheilt | `PlayerHealed` GE:444 | **fehlt** (die Phiole klingt beim Aufheben) | – | ja |
| Weihe läuft ab | `ConsecrationEnded` GE:818, SC:710 | `p1-weihe-ende` | 33er-Probe | ja |
| Erfahrung erhalten | `ExperienceGained` GE:393 | **fehlt** | – | ja |
| Levelaufstieg | `LevelUp` GE:396, SC:711 | `levelaufstieg` (Turmglocke) | K1 angenommen 25.12. (#1589) | ja |
| Skillpunkt | `SkillPointGained` GE:438, SC:712 | `skillpunkt-erhalten` | „J-b passt“ 21.12. (#1262) | ja |
| Segen gewählt | `BoonChosen` GE:441 | **fehlt** | – | ja |
| Statuseffekt kommt (Brand, Betäubung, Frost, Markierung, Lebensraub) | `StatusApplied` GE:839 | **fehlt** | – | ja |
| Statuseffekt läuft ab | `StatusEnded` GE:842 | **fehlt** | – | ja |
| Brandschaden je Puls | `BatHit`/`GormHit`/`CrossbowSkeletonHit` (Burn), SC:736, 746, 789 | gewollt still, bis ein eigener Klang gehört ist (#771) | – | ja |
| Mehrfach-Kill | `MultiKill` GE:403 | bewusst ohne | 24.12.: „Ich würd die Kombosounds erst mal raus lassen und schauen, ob wir das visuell lösen können. So bleibt die soundkulisse simpler“ (#1540) | ja |
| Combo: Treffer gezählt, Stufe, Ende, Combo-Kill | `ComboCounted` GE:418, `ComboTierReached` GE:426, `ComboEnded` GE:432, `ComboKill` GE:411 | bewusst ohne (dieselbe Entscheidung; „erst mal“, also widerrufbar) | 24.12. (#1540) | ja |

## 4. Gegner: Ghul, Fledermaus, Übungspuppe

| Aktion | Ereignis / Code | Klang | Urteil | Demo |
|---|---|---|---|---|
| Ghul entdeckt einen Spieler | `GhoulNoticed` GE:821, SC:717 | `p1-ghul-entdecken`, `-2` | **endgültig**: 30.12. „78: Passt doch alles. Wozu ändern?“ (#268) | ja |
| Ghul holt aus | `GhoulWindUp` GE:462, SC:715 | `p1-ghul-ankuendigung` | a angenommen 19.11. (#392); **endgültig**: 30.12. (#268) | ja |
| Ghul stirbt | `GhoulDied` GE:792, SC:716 | `p1-ghul-sterben`, `-2` | **endgültig**: 30.12. (#268) | ja |
| Ghul kündigt Sprung an | `GhoulLeapAnnounced` GE:472, SC:718 | `ghul-sprung-ansage` | „B Rasseln“ 30.12., Abnahme 1843 am 31.12. (#1581) | ja |
| Ghul schlägt zu (Treffer oder daneben) | `GhoulStruck` GE:466 | **fehlt** (ein Treffer löst nur den Schmerzlaut aus) | – | ja |
| Ghul springt ab, landet | `GhoulLeapt` GE:475, `GhoulLeapLanded` GE:484 | **fehlt** | – | ja |
| Ghul bricht den Sprung ab | `GhoulLeapBrokenOff` GE:481, `GhoulLeapSounds.cs` | blendet die Sprung-Ansage aus, kein eigener | – | ja |
| Ghul geht und rennt | kein Ereignis | **fehlt** | – | ja |
| Ghul wird getroffen (Schmerzlaut) | `GhoulHit` GE:263 | **bewusst ohne**; Nahkampf klingt über die Waffe, Schusswaffen siehe Abschnitt 1 | 30.12.: gefragt nach „ein kurzer Schmerzlaut?“, Antwort „Passt doch alles. Wozu ändern?“ (#268) | ja |
| Fledermaus, Flügelschlag (bis 8 m, höchstens alle 0,25 s) | `BatFlapped` GE:828, SC:730 | `p1-fledermaus-flattern-1..2` | a angenommen 19.11.; zweite Spielart 33er-Probe | ja |
| Fledermaus kündigt Spucken an / spuckt | `BatSpitWindUp` GE:447 SC:731, `BatSpat` GE:450 SC:732 | `p1-fledermaus-spuck-ankuendigung`, `-spucken` | angenommen 19.11. | ja |
| Fledermaus kreischt / beißt / stößt ins Leere | `BatScreeched` GE:453 SC:733, `BatBit` GE:456 SC:734, `BatDiveMissed` GE:459 SC:735 | `p1-fledermaus-kreischen`, `-biss`, `-fehlsturz` | angenommen 19.11. | ja |
| Fledermaus getroffen / stirbt | `BatHit` GE:305 SC:736, `BatDied` GE:312 SC:737 | `p1-fledermaus-treffer`, `-sterben` | angenommen 19.11. | ja |
| Geschoss fliegt los | `ProjectileFired` GE:286 | **fehlt** eigener Flugklang (Spucken bzw. Skelett-Schuss klingen beim Abschuss) | – | ja |
| Geschoss schlägt in Wand oder Boden ein | `ProjectileImpact` GE:296 | **fehlt** | – | ja |
| Geschoss trifft den Spieler | `ProjectileHitPlayer` GE:289 | **fehlt** eigener Einschlag (Schmerzlaut kommt über `PlayerHit`) | – | ja |
| Übungspuppe getroffen, fällt, steht auf | `DummyHit` GE:245, `DummyKnockedDown` GE:795, `DummyStoodUp` GE:798 | Klinge, Axt, Peitsche, Pflock, Messer: Treffer der Waffe; Keule, Pistole, Gewehr, Donnerbüchse, Fallen und Aufstehen: **fehlt** | – | offen (nur in Test- und Musterräumen) |

## 5. Gegner: Armbrust-Skelett, Gruftwächter, Gorm

| Aktion | Ereignis / Code | Klang | Urteil | Demo |
|---|---|---|---|---|
| Skelett spannt (Ansage) | `CrossbowSkeletonWindUp` GE:501, SC:787 | `skelett-ansage` | „Skelett A“ 24.12., Abnahme 1776/1781/1778 am 29.12. (#1559) | ja |
| Skelett schießt | `CrossbowSkeletonShot` GE:507, SC:788 | `skelett-schuss` | wie oben | ja |
| Skelett bricht den Schuss ab | `CrossbowSkeletonBrokeOff` GE:504 | beendet den Spannklang, kein eigener | – | ja |
| Skelett geht, dreht zur Flucht | `CrossbowSkeletonStepped` GE:510 SC:790, `CrossbowSkeletonTurnedToFlee` GE:513 SC:791 | `skelett-schritt-1..3`, `skelett-flucht` | wie oben | ja |
| Skelett getroffen, stirbt | `CrossbowSkeletonHit` GE:487 SC:789, `CrossbowSkeletonDied` GE:494 SC:792 | `skelett-treffer-1..3`, `skelett-tod` | wie oben | ja |
| Gruftwächter: Lichtring Ansage, Auslösung, Heilung | `CryptWardenRingWindUp` GE:548 SC:782, `CryptWardenRingReleased` GE:564 SC:783, `CryptWardenRingHealed` GE:567 SC:784 | `lichtring-ankuendigung`, `-ausloesung`, `-heilung` | „Wir nehmen doch A“ 21.12. (#1332) | nein |
| Gruftwächter: Ruf der Ghule | `CryptWardenSummonWindUp` GE:574, SC:796 | `waechter-ruf` | Abnahme 1822 am 30.12. (#1567) | nein |
| Gruftwächter: Tod | `CryptWardenDied` GE:523, SC:793 | `waechter-tod` | „Wächter A“ 24.12. (#1553) | nein |
| Gruftwächter: holt zum Querhieb aus, schlägt | `CryptWardenWindUp` GE:538, `CryptWardenStruck` GE:541 | **fehlt** („sound of its own … issues of their own“) | – | nein |
| Gruftwächter: Ansage abgebrochen, Ghule steigen auf, Beute fällt vom Gürtel | `CryptWardenRingBroken` GE:558, `CryptWardenSummonBroken` GE:584, `CryptWardenSummoned` GE:587, `CryptWardenLootFell` GE:530 | Abbruch beendet den Ansageklang; Aufsteigen und Beute **fehlt** | – | nein |
| Gruftwächter: Schritte | kein Ereignis | **fehlt** | – | nein |
| Gorm: Schritte | `GormStepped` GE:717, SC:740 | `p1-gorm-schritt-1..2` | 33er-Probe | ja |
| Gorm: Ansage Hammer | `GormWindUp` GE:641, SC:741 | `p1-gorm-ankuendigung-hammer` | b angenommen 19.11. | ja |
| Gorm: Ansage Kette, Ansage Wurf | `GormWindUp`, SC:741 | `p1-gorm-ankuendigung-schwung`, `-wurf` | 33er-Probe | ja |
| Gorm: Ansage Sturm | `GormWindUp` (Charge), SC:741 | `p1-gorm-bruellen` (vorläufig, geteilt mit dem Brüllen) | – | ja |
| Gorm: Hammer schlägt auf | `GormSlammed` GE:644, SC:742 | `p1-gorm-aufschlag` | 33er-Probe | ja |
| Gorm: Sturm kracht in die Wand | `GormChargeCrashed` GE:730, SC:752 | `p1-gorm-aufschlag` (vorläufig, geteilt) | – | ja |
| Gorm: Sturm beginnt, trifft | `GormChargeStarted` GE:720, `GormChargeHit` GE:723 | gewollt still: Beginn hört man an den Schritten, Treffer am Schmerzlaut (SC:749–751) | – | ja |
| Gorm: Kette schwingt | `GormSwingStarted` GE:650, SC:743 | `p1-gorm-kette` | 33er-Probe | ja |
| Gorm: Kettenschwung vorbei | `GormSwung` GE:653 | kein eigener (der Kettenklang läuft mit dem Beginn) | – | ja |
| Gorm: Haken wird geworfen, trifft | `GormThrew` GE:675 SC:744, `HookHit` GE:678 SC:745 | `p1-gorm-haken-wurf`, `-haken-treffer` | 33er-Probe | ja |
| Gorm: Ziel rastet ein | `GormHookLocked` GE:672 | **fehlt** („the clack comes later with a listening test“) | – | ja |
| Gorm: Haken prallt an Wand, liegt | `HookStopped` GE:684 | **fehlt** | – | ja |
| Gorm: Keule steckt, kommt frei | `ClubStuck` GE:687, `ClubFreed` GE:690 | **fehlt** | – | ja |
| Gorm: Schockwelle trifft | `ShockwaveHit` GE:647 | **fehlt** eigener (Schmerzlaut über `PlayerHit`) | – | ja |
| Gorm: Brüllen beginnt / Maul offen | `GormRoared` GE:693 / `GormRoarBroke` GE:699, SC:747 | nur bei offenem Maul: `p1-gorm-bruellen` | b angenommen 19.11. | ja |
| Steine von der Decke lösen sich, schlagen auf, treffen | `StoneFalling` GE:702, `StoneLanded` GE:705, `StoneHit` GE:708 | **fehlt** (Treffer: nur Schmerzlaut) | – | ja |
| Gorm getroffen am Körper / am Kopf | `GormHit` GE:634, SC:746 | `p1-gorm-treffer-1..2` / `-kopf` | a angenommen 19.11.; zweite Spielart und Kopf 33er-Probe | ja |
| Gorm stirbt | `GormDied` GE:711, SC:748 | `p1-gorm-sterben` | b angenommen 19.11. | ja |

## 6. Türen, Kisten, Beute

| Aktion | Ereignis / Code | Klang | Urteil | Demo |
|---|---|---|---|---|
| Tür öffnen (Holz, Eisen, Gittertür) | `DoorOpened` GE:600, SC:721 | `p1-tuer-oeffnen` | 33er-Probe; Gittertür: „passt“ 24.12. (#1523) | ja |
| Schlüssel an Tür oder Kiste | `DoorUnlocked` GE:330, `ChestUnlocked` GE:336 | kein eigener; Tür- bzw. Kistenklang folgt im selben Tick | – | ja |
| Verschlossene Tür ohne Schlüssel | kein Ereignis (`GameWorld.Interaction.cs`, `Interact`: nur bei `IsPossible`) | **fehlt** | – | ja |
| Bosstür schließt, öffnet | `DoorSwingStarted` GE:625, SC:757 | `bosstuer-schliessen`, `-oeffnen` | Probe 2 / Probe 1 angenommen 23.11. | ja |
| Fallgitter fällt, hebt sich | `GrateStarted` GE:617, SC:758 | `fallgitter-fallen`, `-heben` | Variante 1 / 2 angenommen 21.11. | ja |
| Kiste öffnen | `ChestOpened` GE:339, SC:722 | `p1-kiste-oeffnen` | 33er-Probe | ja |
| Kiste enthüllt Fund (je Stufe) | `ChestRevealStarted` GE:346, SC:723 | `kiste-enthuellung-1..5-*` | Klang A: „Soundtechnisch passt es“ 31.12. (#1801) | ja |
| Neues Stück freigeschaltet | kein `Core`-Ereignis (`RunTicks.PlayUnlock`, `SoundKind.PieceUnlocked`) | `kiste-freigeschaltet` | F3 angenommen 20.12. (#1310) | ja |
| Kiste steigt aus dem Boden | `ChestRose` GE:333 | **fehlt** (kein erzeugtes Level hat eine mehr, #1568) | – | nein (kommt nicht vor) |
| Ausrüstung mit F nehmen | `EquipmentTaken` GE:380, SC:727 | `p1-aufheben-ausruestung` | 33er-Probe | ja |
| Vampirisches Stück nehmen | `EquipmentTaken`, SC:727 | `p1-aufheben-ausruestung` (derselbe; eigener Klang ist offener Auftrag, `SoundPack.cs` Zeile 103–104) | – | ja |
| Silber aufheben | `SilverTaken` GE:321, SC:724 | `aufheben-silber-1..3` | „1 A ist es“ 25.12. (#1587) | ja |
| Blutphiole, Weihmunition, Schlüssel aufheben | `PickupTaken` GE:368 SC:725, `KeyTaken` GE:327 SC:726 | `p1-aufheben-phiole`, `-weihmunition`, `-schluessel` | 33er-Probe | ja |
| Beute fällt (Silber, Schlüssel, Phiole, Ausrüstung) | `SilverDropped` GE:318, `KeyDropped` GE:324, `PickupDropped` GE:315, `EquipmentDropped` GE:374 | **fehlt** | – | ja |
| Rissige Wand bröckelt, bleibt stehen | `WallCrumbled` GE:597 | **fehlt** („den Bröckelsound machen wir dann mit dem Sounddesign“, Kommentar in #1052) | – | ja |
| Rissige Wand bricht | `WallBroken` GE:590 | **fehlt** (auch kein Türklang, `GameWorld.Combat.cs` `BreakWall`) | – | ja |

## 7. Props, Brunnen, Teleporter, Säulen

| Aktion | Ereignis / Code | Klang | Urteil | Demo |
|---|---|---|---|---|
| Fass, große Kiste, Tisch, Bank zerbrechen | `PropBroken` GE:224, SC:773 | `bruch-holz-gross-1..4` | „Passen so“ 23.12. (#1458) nur für das Fass; große Kiste, Tisch, Bank: Zuordnung vorläufig, ungehört (SC:802–803) | ja |
| Mittlere und kleine Kiste, Stuhl, Eimer | `PropBroken`, SC:773 | `bruch-holz-klein-1..4` | 23.12. für Stuhl und Eimer; die Kisten: Zuordnung vorläufig, ungehört (SC:802–803) | ja |
| Urne, Krug | `PropBroken`, SC:773 | `bruch-ton-1..4` | 23.12. (Urne) | ja |
| Kürbis | `PropBroken`, SC:773 | `bruch-weich-1..4` | 23.12. | ja |
| Sargstapel, Stroh | `PropBroken`, SC:773 | `bruch-sargstapel-1..4`, `bruch-stroh-1..4` | „Sargstapel A, Strohbett B“ 24.12., Abnahme 1719/1740 am 27.12. (#1535) | ja |
| Stein oder Ketten treffen | `PropStruck` GE:232, SC:775 | `treffer-stein-1..4` | „Steintreffer A“ 24.12.; Ketten ohne eigenen Klang, Abnahme 1719/1740 | ja |
| Eisen treffen | `PropStruck`, SC:775 | `treffer-eisen-1..4` | „Eisentreffer A“ 24.12. | ja |
| Strohbett oder Tuch treffen | `PropStruck`, SC:775 | `bruch-stroh-1..4` (geteilt mit dem Zerfallen) | 33er-Probe | ja |
| Tisch oder Bank getroffen, noch nicht zerbrochen: Klinge, Axt, Peitsche | `PropDamaged` GE:214, SC:774 | Treffer der Waffe (Axt und Peitsche: hart) | – | ja |
| Tisch oder Bank getroffen, noch nicht zerbrochen: Pflockarmbrust | `BulletImpact`, SC:701 (`PropDamaged` selbst stumm) | `armbrust-treffer-hart` | – | ja |
| Tisch oder Bank getroffen, noch nicht zerbrochen: Pistole, Gewehr, Donnerbüchse, Keule, Wurfmesser | `PropDamaged`, SC:774; `StrikeKindFor` SC:861 | **fehlt** | – | ja |
| Prop beschädigt durch Dash | `PropDamaged` (ohne Waffe), SC:774 | `bruch-holz-klein-1..4` (geteilt) | 33er-Probe | ja |
| Prop fällt und landet | `PropFalling` GE:236, `PropLanded` GE:239 | **fehlt** (nur wenn dabei etwas zerbricht) | – | ja |
| Brunnen: Wurf, Glück | `WellOfSiriusUsed` GE:354 SC:761, `WellOfSiriusGave` GE:361 SC:762 | `brunnen-wurf`, `brunnen-glueck` | angenommen 20.11. (#438) | nein |
| Brunnen: kein Glück | SC:761–762 | bewusst ohne | 20.11.: kein eigener Laut | nein |
| Brunnen: Wasser läuft | `SoundLoops.cs` Zeile 25 und 72 | `brunnen-wasser` (Schleife) | 20.11. | nein |
| Teleporter freischalten | `TeleporterUnlocked` GE:751, SC:779 | `teleporter-freischalten` | „Passt, so einbauen.“ 20.11. (#476) | ja |
| Teleporter: Abreise, Ankunft | `PlayerTeleported` GE:760 SC:780, `PlayerArrived` GE:768 SC:781 | `teleporter-abreise`, `-ankunft` | 20.11. | ja |
| Teleporter in Ruhe | kein Ereignis, keine Schleife | **fehlt** | – | ja |
| Fackeln, Feuerschalen, Kerzen | kein Ereignis, keine Schleife | **fehlt** | – | ja |
| Säule getroffen (Stufe 1 / 2), bricht | `ColumnHit` GE:660 SC:755, `ColumnBroke` GE:666 SC:756 | `saeule-treffer-stufe1`, `-stufe2`, `saeule-bruch` | angenommen 23.11. (#605) | ja |

## 8. Räume und Ablauf eines Runs

| Aktion | Ereignis / Code | Klang | Urteil | Demo |
|---|---|---|---|---|
| Raum wird zur Arena | `RoomSealed` GE:603 | kein eigener; die Gitter bzw. die Bosstür klingen | – | ja |
| Welle taucht aus Boden und Decke auf | `WaveEmerged` GE:610 | **fehlt** („a new kind of sound needs a listening test first“) | – | ja |
| Raum geräumt | `RoomCleared` GE:628 | kein eigener; die Gitter heben sich | – | ja |
| Bosskampf beginnt, endet | `BossFightStarted` GE:733, `BossFightEnded` GE:739 | Musikwechsel (Abschnitt 10), kein Geräusch | – | ja |
| Treppe fährt hoch | `StairsRose` GE:742 | **fehlt** | – | ja |
| Treppe hinaufsteigen, Run gewonnen | `StairsClimbed` GE:745, `RunWon` GE:631 | **fehlt** | – | ja |
| Run verloren | `RunLost` GE:771 | **fehlt** | – | ja |
| Raumklang ohne Musik (Tropfen, Wind) | keine Schleife außer dem Brunnen | **fehlt**; das erste Ambiente wurde am 16.11. durch Musik ersetzt (PR #272) | 16.11. Nacharbeit am damaligen Ambiente | ja |

## 9. Menüs und Oberfläche

| Aktion | Codestelle | Klang | Urteil | Demo |
|---|---|---|---|---|
| Titel, Pause, Einstellungen, Beenden-Frage, Endbildschirm: Auswahl wechselt, Regler, Knopf | `MenuController.cs` Zeile 152–277, `MenuView.Clicked` | `p1-menue-klick` | 33er-Probe | ja |
| Segenswahl öffnen, wählen (Taste X) | `BoonWindow.cs`, Ereignis `BoonChosen` | **fehlt** (die Musik wird nur gedämpft, `GameLoop.cs` Zeile 207) | – | ja |
| Inventar öffnen, blättern | `InventoryWindow.cs`, kein Aufruf von `PlayMenuClick` | **fehlt** | – | ja |
| Karte öffnen, Reiseziel wählen | `MapView.cs`, `MapTravelChooser.cs` | **fehlt** (die Reise selbst klingt) | – | ja |
| HUD-Meldungen und Hinweise (Levelbanner, Gegenstands-Karte, Freischalt-Hinweis) | Zeichnen in `SilverAndAsh.Game/Rendering` | nur die oben genannten Ereignisklänge | – | ja |

Altar und Skills, die der ADR für die Demo nennt, sind noch nicht im Spiel und haben darum keine Zeile; Händler (#197) und Sprechblasen (#1002) ebenso.

## 10. Musik

| Stück | Wann | Datei | Urteil | Demo |
|---|---|---|---|---|
| Titel | Hauptmenü | `musik-hauptmenue` | „b ist als Theme im Hauptmenü top. Bedarf später noch Überarbeitung.“ 17.11. | ja |
| Katakomben | Räume außerhalb des Bosses | `musik-katakomben` | „Katakomben bleibt.“ 2.12. (#907) | ja |
| Vorraum und Bossraum ohne Kampf | `WorldMusic.cs`, `PieceOfTheRoom` | `musik-boss` | „Das ältere stück sollte auch im vorraum beim teleporter laufen“ 19.12. (#1254) | ja |
| Bosskampf | `WorldMusic.cs` | `musik-boss-r43` | angenommen 2.12., Ablauf „Passt so“ 20.12., „Der Gorm soundtrack passt jetzt.“ 25.12. | ja: das Stück ist im Spiel, obwohl ADR 0013 „der neue Soundtrack (#907, pausiert)“ zum Vollspiel zählt |
| Kampfmusik in normalen Räumen | `CombatWatch` meldet Kämpfe, es gibt keine Kampfspur | bewusst ohne | 30.12.: „Wir lassen erst mal die kampfmusik weg.“ (#1208) | ja |
| Händler | `RunPart.Merchant`, wird von nichts gemeldet (`Music.cs` Zeile 44) | `musik-haendler` liegt bereit, **spielt nie** | als Grundlage behalten 2.12. | offen (#197) |
| Endbildschirm | `SoundBoard.MusicFor`, SC:649–652 | gewollt still | – | ja |

## Fehlende Klänge, nach Häufigkeit

Die Reihenfolge ist eine Schätzung aus dem Code (wie oft das Ereignis in einem Run vorkommt), kein Messwert.

1. Kugel trifft Ghul: Pistole ist die Startwaffe, der Ghul der häufigste Gegner, der Treffer ist stumm (Gruftwächter ebenso, dort nicht in der Demo). Gemeint ist der Einschlag der Waffe, nicht ein Schmerzlaut des Ghuls; den hat der Mensch am 30.12. abgelehnt. Ob ein Einschlag darunter fällt, muss vor der Hörprobe gefragt werden.
2. Kugel trifft Stein: jeder Fehlschuss. Ebenso stumm: Kugel, Keule und Wurfmesser in Tisch oder Bank, solange sie nicht zerbrechen.
3. Keule: Schlag und Treffer, solange man sie trägt.
4. Ghul im Angriff: Hieb, Absprung, Landung, Schritte.
5. Waffe wechseln, Waffe beim Tausch zurücklassen.
6. Nach fast jedem Gegner: Beute fällt, Erfahrung kommt an.
7. Welle taucht auf (je Kampfraum).
8. Konter ausgelöst und angekommen, Taumeln, Aufprall geschleuderter Gegner, Aufladen von Klinge und Keule.
9. Oberfläche: Segenswahl (Segen gewählt), Inventar, Karte.
10. Statuseffekt kommt und läuft ab, Geheilt.
11. Gorm: Steine, Keule steckt und kommt frei, Haken prallt an die Wand, Ziel rastet ein, Schockwelle (einmal je Run, dort aber dicht).
12. Spielertod, Run verloren, Run gewonnen, Treppe fährt hoch und wird erstiegen.
13. Geschoss fliegt, schlägt ein und trifft den Spieler, Parieren, Prop fällt und landet.
14. Rissige Wand bröckelt und bricht, verschlossene Tür, Aschenherz.
15. Dauerklänge und Untergrund: Fackeln, Teleporter in Ruhe, Raumklang, Schritte je Untergrund.
16. Nur im Vollspiel: Gruftwächter Querhieb, Aufsteigen der Ghule, Beute vom Gürtel, Schritte (Kugeltreffer steht in Punkt 1).
17. Im normalen Run nicht zu hören: Übungspuppe fällt und steht auf, Keule und Kugel auf die Puppe (nur Test- und Musterräume), Kiste steigt aus dem Boden (kommt in keinem Level vor).

### Vorschlag für Hörproben

| Probe | Inhalt | Warum zusammen |
|---|---|---|
| A „Treffer“ | Kugel in Fleisch (nach Rückfrage, siehe Punkt 1), Kugel in Stein, Kugel, Keule und Messer in Tisch oder Bank, Keule Schlag und Treffer | dieselbe Klangfamilie, alle gegen Pistolenschuss und Musik abzumischen |
| B „Ghul greift an“ | Hieb, Absprung, Landung, Schritte, Geschoss-Einschlag | Gegner-Warnungen müssen sich voneinander unterscheiden (Audio-Bibel, Regeln zu Ankündigungen) |
| C „Kampfgefühl“ | Taumeln, Konter, Konter kommt an, Aufprall, Aufladen Klinge und Keule, Parieren | gehören in dieselbe Sekunde |
| D „Gorm“ | Steine, Keule steckt und kommt frei, Haken am Stein, Rastklick | ein Kampf, ein Mix mit der Bossmusik |
| E „Raum und Beute“ | Welle taucht auf, Beute fällt, Erfahrung, Geheilt, rissige Wand, Treppe, verschlossene Tür, Aschenherz | Ereignisse nach dem Kampf |
| F „Oberfläche und Ende“ | Waffenwechsel und Zurücklassen, Segenswahl, Inventar, Karte, Tod, verloren, gewonnen | leise, trocken, ohne Welt |
| G „Dauerklänge“ | Fackeln, Teleporter in Ruhe, Raumklang | Schleifen, nur im Spiel beurteilbar |

Statuseffekte brauchen vorher eine Festlegung, ob sie überhaupt klingen sollen; Schritte je Untergrund brauchen zuerst den Untergrund im Ereignis. Gruftwächter (Punkt 16) kommt erst mit dem Vollspiel an die Reihe.

## Klangdateien, die niemand abspielt

| Datei | Warum |
|---|---|
| `pistole.wav`, `klinge-1.wav` bis `klinge-3.wav`, `schritt-1.wav` bis `schritt-4.wav`, `ghul-ankuendigung.wav` | nur im alten Klangpaket (`SoundPack.Old`); das Spiel lädt allein `SoundPack.Default` (`SoundBoard.GameFiles`, SC:589). Aufräumen ist #1651. |
| `ambiente-katakomben.ogg` | `SoundBoard.Ambience` (SC:460) steht nur noch in der Gesamtliste der Dateien (SC:639), nichts spielt sie. |
| `musik-haendler.ogg` | kein Auslöser, bis der Händler gebaut ist (#197). |

## Klänge, die für mehrere Dinge stehen

| Klang | steht für |
|---|---|
| `p1-aufheben-ausruestung` | Ausrüstung jeder Stufe, auch vampirische |
| `p1-dash` | Dash in der Luft und Ausweichen am Boden |
| `p1-nachladen-start`, `-bereit` | Pistole, Gewehr, Donnerbüchse, Wurfmesser |
| `p1-tuer-oeffnen` | Holz-, Eisen- und Gittertür |
| `p1-gorm-bruellen` | Brüllen der zweiten Phase und Ansage des Sturms (vorläufig) |
| `p1-gorm-aufschlag` | Hammerschlag und Sturm in die Wand (vorläufig) |
| `wurfmesser-treffer-stein` | Messer steckt im Stein, Messer prallt ab, jeder Angriff, der an einem Ziel abprallt, das gerade nichts annimmt |
| `bruch-stroh-*` | Stroh zerfällt, Strohbett oder Tuch wird getroffen |
| `bruch-holz-klein-*` | kleine Holzstücke zerbrechen, Dash beschädigt ein Prop (auch Tisch und Bank) |
| `bruch-holz-gross-*` | Fass, große Kiste, Tisch, Bank |
| `bruch-ton-*` | Urne und Krug |
| `treffer-stein-*` | Stein und Ketten |
| `armbrust-treffer-hart` | Pflock endet in Stein oder in einem Prop (auch Tisch und Bank), Pflock trifft die Übungspuppe |
| `axt-treffer-hart`, `peitsche-treffer-hart` | Übungspuppe und Props |
| Treffer von Klinge, Axt, Peitsche | Gegner und Props |
