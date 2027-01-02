# Glossar

Die eigenen Wörter des Projekts, je einmal festgelegt. Wer in Issues, Pull Requests, Doku oder Aufträgen einen dieser Begriffe verwendet, meint genau das hier. Neue Begriffe kommen dazu, sobald sie zum zweiten Mal gebraucht werden; die Regeln selbst stehen in [CLAUDE.md](../CLAUDE.md) und in den [Entscheidungen](entscheidungen/).

## Rollen

| Begriff | Bedeutung |
| --- | --- |
| **Mensch** | Der Auftraggeber. Gibt die Richtung vor, urteilt über Stil und Ton, merged Leitplanken-PRs und löst Releases aus. |
| **Leitung** | Die Hauptsitzung der KI. Plant, schreibt Issues, vergibt Aufgaben, prüft Ergebnisse, urteilt über Bild. Schreibt möglichst keinen Spielcode. |
| **Arbeits-Sitzung** | Eine Sitzung, die genau ein Issue umsetzt: Code, Grafikdesigner, Audiodesigner oder Animationsdesigner. Rollen: [.claude/agents/](../.claude/agents/). |
| **Reviewer** | Frische Sitzung, die einen Pull Request liest und den Commit-Status `review` setzt. Schreibt keinen Code. |
| **Tester** | Frische Sitzung, die einen Pull Request gegen die Abnahmekriterien prüft und den Commit-Status `tester` setzt. Schreibt keinen Spielcode. |
| **Skill** | Eine Arbeitsanleitung in [.claude/skills/](../.claude/skills/), die eine Sitzung per `/name` lädt. `/to-spec` macht aus einem Vorhaben eine Spezifikation als Issue, `/to-tickets` zerlegt sie in Arbeits-Issues. |
| **Frische Sitzung** | Eine Sitzung ohne Vorwissen aus der Arbeit, die sie prüft. Nur so ist die Prüfung unabhängig. |

## Ablauf

| Begriff | Bedeutung |
| --- | --- |
| **Abnahmekriterien** | Die Liste im Issue, an der sich entscheidet, ob es fertig ist. |
| **Freigabe** | Einer der drei Punkte, die ein Pull Request zum Merge braucht: CI grün, Status `review`, Status `tester`. Wer den PR geschrieben hat, vergibt keine davon. |
| **Auto-Merge** | GitHub merged von selbst, sobald alle drei Freigaben da sind ([ADR 0009](entscheidungen/0009-leitung-designer-auto-merge.md)). |
| **Leitplanke** | Datei, die die Arbeitsweise selbst festlegt: `CLAUDE.md`, `.claude/**`, `.github/**`, `docs/entscheidungen/**`. |
| **Leitplanken-PR** | Pull Request, der eine Leitplanke ändert. Merged nur der Mensch. |
| **Test-Wächter** | Hook `.claude/hooks/test-waechter.ps1`: Ändert oder entfernt eine Sitzung eine bestehende Prüfung in `tests/**/*.cs`, lässt er eine unabhängige Sitzung (`claude -p`, Sonnet, nur lesend) beurteilen, ob der Test einer bewusst geänderten Regel folgt. Neue Tests und zusätzliche Prüfungen gehen ohne Prüfer durch; bei Ablehnung oder Ausfall des Prüfers wird blockiert. Er vergleicht Prüf-Anweisungen, `[InlineData]` und Literal-Konstanten oder -Variablen, die eine Prüfung benutzt (Variablen nur im selben Test); Hilfsmethoden, Test-Aufbau (Schleifengrenze, frühes `return`) und auskommentierte `[Fact]` sieht er nicht. Das Gegenstück für die Shell ist `tools/test-aenderungen.ps1`. |
| **Gegenprobe** | Der Beleg im PR, dass eine Änderung wirklich greift: Der neue Test wird rot, wenn man die geprüfte Stelle kaputt macht. |
| **Tests verbiegen** | Tests löschen, abschwächen oder überspringen, damit sie grün werden. Verboten. |
| **Notbremse** | Nach etwa drei gescheiterten Versuchen am selben Fehler aufhören und die Leitung fragen. |
| **Nachziehen** | Offene Pull Requests nach einem Merge auf den neuesten `main` bringen (`tools/pr-nachziehen.ps1`). Das Skript überträgt vorhandene Freigaben, vergibt aber nie neue. |
| **Board** | Die Projekttafel auf GitHub mit den Spalten für den Stand jedes Issues. |
| **Label `später`** | Kennzeichnet alles, was nicht in 1.0 gehört. |
| **Worktree** | Eigener Arbeitsordner einer Sitzung auf eigenem Branch (Git-Funktion), damit sich Sitzungen nicht in die Quere kommen. |
| **Lernnotiz** („Gelerntes“) | Notiz je Rolle außerhalb des Repositorys. Jede Sitzung liest sie vor der Aufgabe und ergänzt höchstens fünf Zeilen. |
| **Retro** | Rückblick am Ende eines Meilensteins. |

## Design

| Begriff | Bedeutung |
| --- | --- |
| **Art-Bible / Audio-Bible** | Die Stil-Dokumente für Bild ([art-bible.md](design/art-bible.md)) und Klang ([audio-bible.md](design/audio-bible.md)). Jede Ablehnung wird dort zur Regel. |
| **Probestück** | Ein Entwurf außerhalb des Spiels (Modell, HUD-Teil, Klang), an dem der Stil geprüft wird, bevor etwas eingebaut wird. |
| **Probenblatt** | Ein Bild, das ein Probestück oder mehrere Fassungen nebeneinander zeigt, meist bei 854 × 480 und 1920 × 1080. Liegt unter `design/proben/`. |
| **Fassung** | Eine von mehreren Varianten eines Probestücks (a, b, c …), aus denen gewählt wird. |
| **Hörprobe** | Klänge, die der Mensch anhört und beurteilt. Pflicht vor der ersten Integration jeder neuen Geräusch-Kategorie – die Leitung kann nicht hören. |
| **Layout-Art** | Grundform eines Raums: symmetrisch, konzentrisch, Knoten oder Feld ([levelbaukasten.md](design/levelbaukasten.md)). |
| **Sperre** | Alles, was in einer begehbaren Fläche wirklich blockiert (Wandzelle, Säule, großer Prop). Deko ohne Kollision ist keine. |
| **Konzept** | Ein Satz je Raumvorlage, was den Raum spielerisch besonders macht, etwa ein Rundweg um einen Block („Der Ring“). |
| **Prop-Zone** | Von Hand gesetzter Platz für einen Gegenstand: Deckungszonen sind immer gefüllt, Zierzonen dürfen leer bleiben. |
| **Urteil** | Die Entscheidung über ein Probestück. Über Bild urteilt die Leitung, über Ton nur der Mensch. |
| **Vorläufig** | Kennzeichnung für ein Urteil der Leitung, das der Mensch im nächsten Spieltest bestätigt oder ändert. |
| **Einbau** | Der Schritt, in dem ein abgenommenes Probestück ins Spiel kommt – ein eigenes Issue nach der Probe. |
| **Herkunft** | [assets/HERKUNFT.md](../assets/HERKUNFT.md): Jede Asset-Datei steht dort mit Skript und Datum. Alles ist per Skript erzeugt, nichts heruntergeladen. |
| **Bitgleich** | Zwei Läufe desselben Skripts ergeben Byte für Byte dieselbe Datei. Geprüft über die Prüfsummen-Dateien (`*.sha256`). |
| **Rundum geschlossen** | Ein 3D-Modell ohne offene Kanten, fehlende Flächen oder Lücken zwischen seinen Teilen. |
| **Atlas** | Ein Bild, das viele kleine Bildteile (HUD, Menü) enthält. Der **x2-Atlas** hat doppelte Auflösung. |
| **Musterraum** (auch **Schauraum**, im Code *showroom*) | Ein Raum, der alle Bauteile des Spiels nebeneinander zeigt ([musterraum.md](musterraum.md)). |
| **Foto** | Ein Bildschirmfoto, das das Spiel selbst per Skript erzeugt ([foto-skript.md](foto-skript.md)). |

## Spiel und Technik

| Begriff | Bedeutung |
| --- | --- |
| **Core** | `SilverAndAsh.Core`: gesamte Spiellogik und Physik, ohne Raylib. |
| **Game** | `SilverAndAsh.Game`: Fenster, Eingabe, Darstellung, Klang. Keine Spielregeln. |
| **Tick** | Ein fester Zeitschritt der Simulation, 60 je Sekunde. Tests treiben das Spiel tickweise, ohne Fenster. |
| **Ereignis** | Eine Meldung aus `Core` (z. B. „Schlag ausgeführt“), auf die `Game` mit Klang und Effekten reagiert. |
| **Ein Spieler** | In `Core` nie „der Spieler“ – so bleibt Online-Coop möglich ([ADR 0003](entscheidungen/0003-online-coop-offenhalten.md)). |
| **Seed** | Die Startzahl des Zufalls. Sie liegt im Spielzustand, damit ein Durchlauf wiederholbar ist. |
| **Zelle** | Ein Feld im Raster eines Levels, mit Boden- und Deckenhöhe ([level-format.md](level-format.md)). |
| **Brunnen** („Sirius' Relief“, im Code *WellOfSirius*) | Der achteckige Steinbrunnen (Becken, eine Schale auf dem Pfeiler, Quellstein-Spitze, vier Speier), der in einem ruhigen Raum je Ebene stehen kann; man benutzt ihn mit F. Bis #716 hieß er im Spiel „Well of Sirius“; Klassen, Ereignis und Modelldateien tragen noch den alten Namen. |
| **Statuseffekt** (im Code *StatusKind*) | Ein Zustand, den ein Gegner eine Weile trägt, z. B. *Marked* (nimmt mehr Schaden), *Cleansing Flame* (brennt in Schadenspulsen), *Grave Chill* (verlangsamt Laufen und Fliegen) oder *Stun* (Gegner steht still und greift nicht an; Gorm steht nicht still, sondern geht nur langsamer, siehe *Stun*). Erneutes Auslösen setzt ihn auf die volle Dauer zurück, wenn weniger übrig ist (eine längere Restzeit bleibt); er stapelt nicht. Ausnahme *Stun* bei allen außer Gorm: Er wird nie erneuert und hat eine *Schonzeit*. Gefundene Waffen können einen tragen. Ausnahme *Leech*: Er sitzt nie am Gegner, sondern heilt beim Auslösen sofort den Spieler, der getroffen hat, um einen Anteil des Schadens. |
| **Seltenheitsstufe** (Stufe, Güte, im Code *ItemTier*) | Wie selten ein Ausrüstungsstück ist, von unten nach oben: Common (grün), Rare (blau), Epic (lila), Legendary (orange), Vampiric (rot). Bis #1305 hießen die Stufen Worn, Forged, Royal und Vampiric. Legendary hat seit #1799 genau ein Stück, die Peitsche. Eine Stufe, aus der es nichts mehr gibt, heißt **leer** (etwa Legendary, wenn die Peitsche gezogen ist); eine Ziehung ab dieser Stufe geht zur nächsten darüber ([Beute und Boni](wiki/beute.md)). Eine Truhe hat seit #1306 keine eigene Art mehr (bis dahin *ChestTier*: Beggar, Guard, King, Vampire): Die Stufe ihres Inhalts würfeln Ort und Schloss, Vampiric nur aus verschlossenen Truhen. |
| **Trefferzustand** | Alles, was eine Figur nach einem Treffer bremst, unterbricht, wegschiebt oder festhält (Stun, Zurückschleudern, Gezogenwerden), samt Dauer, Unterbrechung und Verhalten beim erneuten Treffer. Bestand und Entwurf: [trefferzustaende.md](design/trefferzustaende.md). |
| **Taumeln** (Stagger) | Ein kurzer Trefferzustand (0,3 s, Gorm 0,2 s, vorläufig, `stagger` in `balance.json`; Issue #1086), in dem ein Gegner stehen bleibt und nichts Neues beginnt. Er kommt aus aufgeladenen Nahkampfschlägen, nicht aus der *Combo*: Die Chance ist die Aufladung des Schlags (ohne 0 %, voll 100 %), gewürfelt mit dem Seed im Spielzustand; ein Boon soll sie erhöhen (#1595). Danach gilt eine *Schonzeit*. Fürs Ausholen siehe *Konter*. Stand der Dinge: [Wiki Trefferzustände](wiki/trefferzustaende.md). |
| **Gewichtsklasse** (im Code *WeightClass*) | Wie schwer ein Gegner für Treffer ist: leicht (Ghul, Fledermaus), schwer (Ghul-Variante, Armbrust-Skelett, Gruftwächter), Boss (Gorm). Bestimmt Dauer und Schonzeit des *Taumelns*. Nicht die Klasse des Lebensbalkens (*EnemyClass*). |
| **Zurückschleudern** (im Code *Knockback*) | Ein Gegner gleitet kurz ein Stück weg und tut währenddessen nichts. Heute die Keule (1,5 m, aufgeladen 6 m, mal Faktor je Gegner `knockbackFactor`) bei Ghul, Fledermaus und der Ghul-Variante, dazu jede Nahkampfwaffe beim *Konter*. Der Gruftwächter und das Armbrust-Skelett gleiten nur beim Konter, Gorm steht immer fest; die Peitsche zieht mit derselben Klasse heran (auch das Armbrust-Skelett, nicht den Gruftwächter), nach einem Konter erst, wenn der Flug vorbei ist. |
| **Niederwurf** | Vom Menschen abgelehnt am 2026-12-09, kommt nicht: ein Gegner läge etwa eine Sekunde am Boden und stünde dann auf. Die Übungspuppe stirbt nicht: Bei 0 Leben liegt sie 3 s (`dummy.downTime`) und steht mit vollem Leben wieder auf. |
| **Parade (Parry)** | Idee des Menschen vom 2026-12-09 („Wie wäre stattdessen eine Parry mechanik?“). Im Grilling vom 2026-12-14 (Issue #1086) durch den *Konter* ersetzt; der Stun als Zufallseffekt bleibt. Nicht zu verwechseln mit dem Ausrüstungsstück *BladeParry* (Anzeigename „Parry Shield“, Issues #196, #1348), das Blutbolzen zerschlägt. |
| **Hit-Stop** | Beim Nahkampftreffer hält das Bild kurz an (Issue #1019). Nur Darstellung, die Spielzeit läuft weiter; in den Einstellungen regelbar (Issue #1030). Stand der Dinge: [Wiki Trefferzustände](wiki/trefferzustaende.md). |
| **Kamerawackeln** | Die Kamera wackelt kurz nach einem Treffer, je nach Trefferklasse; erlittene Treffer viel schwächer als ausgeteilte (Issue #1021). Nur Darstellung, in den Einstellungen regelbar. Stand der Dinge: [Wiki Trefferzustände](wiki/trefferzustaende.md). |
| **Stun** | Betäubung: ein Statuseffekt, den ein zufälliger Waffeneffekt auslöst (1,5 s, `statusEffects.stun.seconds`, vorläufig, #1594; damit deutlich stärker als das *Taumeln*). Der Gegner steht still und greift nicht an, ein Ausholen bricht ab. Gorm bleibt nicht stehen, sondern geht 20 % langsamer (`statusEffects.stun.gormSlow`); seine Angriffe laufen weiter. Trifft ihn zugleich *Grave Chill*, gilt die stärkere Verlangsamung. Siehe auch *Statuseffekt* und [Wiki Trefferzustände](wiki/trefferzustaende.md). |
| **Konter** | Ein mindestens halb aufgeladener Nahkampfschlag im letzten Augenblick (0,4 s) vor einem angekündigten Angriff bricht ihn ab und schleudert den Gegner zurück, ohne Zufall und ohne *Schonzeit* (Issue #1087; `counter` in `balance.json`, vorläufig; [Wiki](wiki/trefferzustaende.md)). Wann es so weit ist, zeigt ein kurzer Blitz in jedem Auge des Gegners. Die Peitsche zieht den Weggeschleuderten danach heran. Schwere Gegner fliegen höchstens ein Viertel so weit. Gorm taumelt nur, sein Angriff läuft weiter. Zurückschleudern allein bricht keinen Angriff ab. |
| **Schonzeit** (Abklingzeit nach Taumeln und Stun) | Kurze Zeit nach einem Trefferzustand, in der kein gleicher oder niedrigerer Zustand wirkt, damit niemand dauerhaft festgehalten wird. Im Spiel gibt es sie nach dem *Taumeln* (Issue #1086, Mensch am 2026-12-24: „taumeln sollte bei gegnern eine abklingzeit haben, damit es nicht loopt“): 1,5 s für normale Gegner, 5 s für Gorm (`graceSeconds` in `balance.json`); ein *Konter* gelingt auch in dieser Zeit. Nach dem *Stun* gibt es sie seit #1088 bei jedem Gegner, den er festhält, nicht bei Gorm, den er nur verlangsamt: 1,5 s, vorläufig (`statusEffects.stun.graceSeconds`, [balancing.md](balancing.md)); ein laufender Stun wird dabei nie erneuert. Siehe [Wiki](wiki/trefferzustaende.md). |
| **Combo** (im Code *HandCombo*) | Jeder Treffer mit der jeweils anderen Hand (Nahkampf, Schusswaffe) zählt eins hoch, über alle Gegner hinweg; ab 3, 6 und 10 Treffern (*Stufen*) macht jeder Treffer 10, 20 und 30 % mehr Schaden, auch schon der, der die Stufe erreicht (#1797). Ein Schalter (`combo.bonusIsDamage`) stellt stattdessen auf 25, 50 und 75 % mehr EP je Kill um. Zweimal dieselbe Hand oder abgelaufene Zeit beendet sie, ein eingesteckter Treffer nicht. Je Spieler eine eigene. Alle Regeln: [waffen.md](wiki/waffen.md#kombo-beider-hände-ist-so). |
| **Mehrfach-Kill** (im Code *MultiKill*) | Ein Angriff tötet mehrere Gegner; 2 Kills geben 25 %, 3 und 4 geben 50 %, ab 5 gibt es 75 % mehr EP. Mit dem EP-Bonus der *Combo* (nur bei umgestelltem Schalter) wird nicht addiert, der höhere gilt. |
| **Passiver Schaden** | Schaden, der ohne eigenen Treffer weiterläuft, heute nur die *Cleansing Flame*. Er zählt nicht für die Combo, bricht sie nicht ab und macht durch sie nie mehr Schaden; nur bei auf EP umgestelltem Schalter bekommt sein Kill den EP-Bonus der laufenden Stufe. |
| **Puls** | Ein einzelner Schadensschlag eines Effekts über Zeit; die Cleansing Flame pulst alle `tickSeconds`. Nicht zu verwechseln mit dem Tick der Simulation. |
| **Balancing-Werte** | Die Zahlen des Spiels (Schaden, Kosten, Zeiten) in `assets/balance.json`. Tests rechnen mit `Balance.Default`. |

## Release und Qualität

| Begriff | Bedeutung |
| --- | --- |
| **Spieltest** | Der Mensch spielt einmal je Release und bekommt dazu die Liste der offenen Urteile samt Startbefehl. |
| **Prüfstrecke** (im Code *test course*) | Ein von Hand gebautes Level mit allen offenen Urteilen eines Releases als Stationen auf einem geraden Weg, nach den echten Spielregeln; Start mit `--course` ([pruefstrecke.md](pruefstrecke.md)). |
| **Balancing-Runde** | Vor jedem Release: Werte prüfen und anpassen, Ergebnis in [balancing.md](balancing.md). |
| **Balance-Report** | Die Auswertung mit Vorher/Nachher, die eine Balancing-Runde belegt. |
| **Bot-Durchlauf** | Ein Durchlauf, in dem ein Programm statt eines Menschen spielt; liefert Zahlen für Tester und Balancing. |
| **CRAP-Bericht** | Bericht je Meilenstein, der zeigt, wo `Core` riskant zu ändern ist ([qualitaet/](qualitaet/)). Eine Landkarte, keine Schranke. |
| **Architektur-Durchsicht** | Blick einer frischen Sitzung auf Doppelungen und Abweichungen von den ADRs, am Ende eines Meilensteins und in jeder großen QC-Runde nach Kalender. |
| **ADR** | *Architecture Decision Record*: kurzes Protokoll einer Entscheidung, in [entscheidungen/](entscheidungen/). |
| **Meilenstein** | Ein Arbeitsabschnitt bis zu einem Release; endet mit Retro, CRAP-Bericht und Architektur-Durchsicht. |
