# Spieltest-Liste – Feedback zu jeder Änderung

Diese Liste sorgt dafür, dass keine Änderung ohne Urteil des Menschen durchrutscht (Issue #1151). Auftrag vom 2026-12-14, wörtlich: „Beginne eine Liste zu führen, die Feedback zu änderungen trackt. Sie soll vor Playtests aufgerufen werden. Jedes Feature soll abgefragt werden. so rutscht keine änderung durch und bei problemen kann direkt gehandelt werden.“

## So wird die Liste geführt

1. **Jede sichtbare Änderung bekommt eine Zeile.** Maßstab ist `CHANGELOG.md` unter *Unveröffentlicht*: Was dort steht, steht auch hier. Die Leitung trägt die Zeile nach dem Merge ein, nicht die Sitzung, die den PR geschrieben hat.
2. **Vor jedem Spieltest** legt die Leitung dem Menschen alle Zeilen mit Urteil *offen* im Chat vor, samt Startbefehl. Vorher gleicht sie die Liste mit dem Changelog ab; fehlt eine Änderung, wird sie nachgetragen.
3. **Nach dem Spieltest** fragt die Leitung jede offene Zeile einzeln ab. Auch „nicht bemerkt“ oder „nicht gespielt“ ist eine Antwort und wird eingetragen; die Zeile bleibt dann offen für den nächsten Spieltest.
4. **Das Urteil steht wörtlich in der Zeile**, mit Datum. Mögliche Ergebnisse: *passt*, *ändern*, *weg*, *offen*.
5. **Bei einem Problem wird sofort gehandelt:** Aus *ändern* oder *weg* macht die Leitung noch am selben Tag ein Issue (oder einen Kommentar am bestehenden) und trägt die Nummer in die Spalte *Folge* ein.
6. **Erledigte Zeilen** (Urteil *passt*, oder Folge-Issue gemergt und erneut abgefragt) wandern beim Release in den Abschnitt *Erledigt* am Ende.

Die Liste ersetzt nichts: Stil-Urteile zu Probestücken stehen weiter in [design/abnahmen.md](design/abnahmen.md), die Stationen zum Ausprobieren in der [Prüfstrecke](pruefstrecke.md), Zahlen in [balancing.md](balancing.md).

**Startbefehle** (Debug-Fassung, aus dem Ordner des Repositorys):

- Spiel: `dotnet run --project src/SilverAndAsh.Game`
- Prüfstrecke: `dotnet run --project src/SilverAndAsh.Game -- --course`
- Ausstellungsraum: `dotnet run --project src/SilverAndAsh.Game -- --showroom`

## Offen (Stand 2026-12-14)

„Vorläufig“ heißt: Die Zahl hat die Leitung oder eine Sitzung gewählt, das Urteil des Menschen fehlt noch.

### Kampf und Bewegung

| Nr | Änderung | Issue | Wo ausprobieren | Frage | Urteil | Folge |
|---|---|---|---|---|---|---|
| 1 | Fernwaffe: Die Wartezeit nach dem Schuss läuft nur noch in der Hand. Wegstecken in den letzten 20 % zählt als abgewartet (vorläufig). | #1146 | Spiel, zwei Fernwaffen, schießen und sofort wechseln | Fühlt sich das Wechseln fair an? Ist der Puffer von 20 % richtig? | offen | |
| 2 | Wucht je Gegner: Die Keule stößt den Ghul 1,5 m zurück, die Fledermaus weiter, die starke Ghul-Variante kaum (vorläufig). | #1023 | Spiel, Keule | Erreicht der zweite Schlag den Ghul noch? Stimmen die Weiten je Gegner? | offen | |
| 3 | Hit-Stop: Waffe und getroffener Ghul halten beim Nahkampf-Treffer kurz an (0,06 s leicht, 0,115 s schwer, vorläufig). | #1019 | Spiel, alle Nahkampfwaffen | Spürt man den Treffer besser? Zu lang, zu kurz? Wie wirkt die Peitsche? | offen | |
| 4 | Angriff vormerken: Ein Tastendruck bis 0,2 s vor Ende der Erholung geht nicht mehr verloren (vorläufig). | #1024 | Spiel, schnelle Schlagfolgen | Kommen die Schläge, wenn du sie erwartest? Fenster zu groß oder zu klein? | offen | |
| 5 | Ausweichen oder Dash bricht die Erholung nach einem Schlag und das Nachladen ab. | #1025 | Spiel, Axt, Keule, Peitsche | Fühlt sich das Abbrechen richtig an, oder wird Ausweichen zu stark? | offen | |
| 6 | Luft-Dash nach hinten (S + Shift in der Luft) folgt dem Blick. | #994 | Spiel, springen, nach oben oder unten sehen | Passt die Richtung? | offen | |
| 7 | Tempo-Versuch: Schalter `--speed 1.25` lässt das Spiel schneller laufen. | #1032 | `dotnet run --project src/SilverAndAsh.Game -- --speed 1.25` | Fühlt sich das Spiel so besser an? Welcher Wert? | offen | |
| 8 | Gegner tauchen nicht mehr direkt vor einem Spieler auf, der in den Raum läuft. | #987 | Spiel, in Kampfräume hineinlaufen | Taucht noch ein Gegner zu nah auf? Stört das Umsetzen im Bild? | offen | |
| 9a | Bossmusik: Ab 60 % von Gorms Gesundheit schwillt der Chor an; Gorm brüllt und geht in Phase 2 erst mit dem Einsatz der vollen Musik, nicht mehr bei der Hälfte (seit #1226, vorläufig). | #1207, #1226 | Spiel, Bosskampf | Passt die Schwelle von 60 %? | ändern (2026-12-17): „Da gorm wartet, richtet man in der zwischen zeit viel schaden an. Vllt. lässt sich Phase 2 etwas früher einläuten.“ | #1229 (gemergt, siehe Zeile 9e) |
| 9e | Bosskampf: Der Chor schwillt schon an, wenn Gorm auf 75 % seiner Gesundheit gefallen ist (bisher 60 %); Phase 2 beginnt weiter 16 s später mit dem Einsatz der vollen Musik. Die Bossmusik ist etwa 3 dB lauter (vorläufig). | #1229 | Spiel, Bosskampf | Kommt Phase 2 jetzt früh genug? Bringt die lautere Musik mehr Spannung? Klingt es bei Gorms Ansagen oder Schüssen kratzig (übersteuert)? | ändern (2026-12-19): „Gorms 2te phase kommt zu früh“; „Boss musik Lauter“. Auf Rückfrage der Leitung: Schwelle „Mitte: 65–70 %“, Lautstärke „Noch lauter“. | #1251 (67 %, vorläufig; weitere etwa 3 dB) |
| 9f | Gorm, Sturmangriff in Phase 2 (vorläufig): Direkt nach seinem Brüllen zum Phasenwechsel stürmt Gorm einmal los, danach immer, wenn ein Spieler 12 bis 20 m entfernt steht und Gorm ihn sieht, frühestens 10 s nach dem letzten Ansturm. Er kündigt 0,8 s lang an und rennt dann mit 16 m/s; dabei lenkt er nur wenig nach. Ein Treffer kostet 30 Gesundheit und stößt 4 m weg; wer seitlich ausweicht, lässt ihn vorbeirennen. Wand oder Säule beenden den Lauf, danach steht er 2 s außer Atem. Seit #1239 gelten Wartezeit und Warnung aus Zeile 9h, seit #1232 brechen Säulen (Zeile 9g), seit #1241 hat er eine eigene Bewegung (Zeile 9i). | #1231 | Spiel, Bosskampf, Phase 2, auf Abstand gehen | Kann man ausweichen, ohne dass es zu leicht wird? Passen Warnzeit und Tempo? Kontert der Ansturm das Weglaufen? Stört der erste Ansturm, wenn man beim Brüllen nah an Gorm steht? | ändern (2026-12-19): „Gorms Charge: Hitbox sollte die Arme beinhalten“; „Gorm: Einschlagsanimation wenn er in wand rennt. > löstschockwelle wie bei schlag aus, aber mit kleinerem radius (2-3m)“ | #1250, #1253 |
| 9g | Gorm stürmt durch Säulen: Eine Säule bricht beim ersten Kontakt mit Bruch-Geräusch und Trümmern, Gorm rennt ohne Tempoverlust weiter; wer dahinter auf seiner Bahn steht, wird getroffen. Wände beenden den Lauf weiter (vorläufig). | #1232 | Spiel, Bosskampf, Phase 2, hinter einer Säule auf Abstand gehen | Ist der Bruch gut lesbar? Ist es fair, dass Säulen gegen den Ansturm nicht schützen? Fehlen danach zu viele Deckungen? | passt (2026-12-19): „Alles passt“ (Antwort auf die Rückfrage der Leitung zu Brüll-Bewegung, Ringen mit Beben, Sturm-Bewegung, Anstürmen ohne Ankündigung alle 5 s und brechenden Säulen) |  |
| 9h | Gorm, spätere Anstürme: Gebrüllt wird nur beim Phasenwechsel. Jeder Ansturm nach dem ersten kommt ohne Ankündigung, sobald ein Spieler 12 bis 20 m entfernt und sichtbar ist; die Wartezeit dazwischen sinkt von 10 auf 5 s (beides vorläufig). | #1239 | Spiel, Bosskampf, Phase 2, immer wieder auf Abstand gehen | Kann man einem Ansturm ohne Ankündigung noch ausweichen? Sind 5 s Wartezeit zu kurz oder zu lang? Bestraft er das Weglaufen, ohne unfair zu wirken? | passt (2026-12-19): „Alles passt“ (Antwort auf die Rückfrage der Leitung zu Brüll-Bewegung, Ringen mit Beben, Sturm-Bewegung, Anstürmen ohne Ankündigung alle 5 s und brechenden Säulen) |  |
| 9i | Gorm, neue Bewegungen: Zum Phasenwechsel duckt er sich, reißt die Arme zum breiten Y hoch und brüllt 2,0 s lang mit weit offenem Kiefer (bisher 1,5 s); das Brüll-Geräusch setzt erst bei offenem Maul ein. Der Ansturm hat eine eigene Bewegung: aufrichten, fixieren, ducken, tiefer Sprint mit kurzen Flugphasen, am Ende kurz aufgehalten (Treffer) oder Abbremsen mit Schnaufen (vorläufig). | #1241 | Spiel, Bosskampf, Phase 2 | Wirken Brüllen und Sturm schwer genug? Ist die Ankündigung vor dem ersten Ansturm lesbar? Springt seine Haltung, wenn man beim Brüllen direkt vor ihm steht? | passt (2026-12-19): „Alles passt“ (Antwort auf die Rückfrage der Leitung zu Brüll-Bewegung, Ringen mit Beben, Sturm-Bewegung, Anstürmen ohne Ankündigung alle 5 s und brechenden Säulen) |  |
| 9j | Brüll-Effekt zum Phasenwechsel: Acht dünne, grau-weiße Ringe laufen von Gorms Maul auf den Spieler zu und weiten sich; Säulen und Wände verdecken sie, die Waffe liegt darüber. Dazu Staub von der Decke, zwei Staubringe am Boden und ein abklingendes Beben der Kamera (vorläufig). | #1240, #1245 | Spiel, Bosskampf, Übergang in Phase 2, von vorn und von der Seite ansehen | Kommen die Ringe sichtbar aus dem Maul? Ist das Beben zu stark oder zu schwach? Stört der Effekt beim Ausweichen des ersten Ansturms? | passt (2026-12-19): „Alles passt“ (Antwort auf die Rückfrage der Leitung zu Brüll-Bewegung, Ringen mit Beben, Sturm-Bewegung, Anstürmen ohne Ankündigung alle 5 s und brechenden Säulen) |  |
| 9b | Musik über den eigenen Mischer: Hörbar ist die Überblendung von den Katakomben in die Bossmusik über einen Takt, ohne dass der Strom stehen bleibt, und der Wechsel Titel, Lauf, Endbild und Esc-Menü ohne Neustart des laufenden Stücks (das Stück blendet an seiner Stelle aus). Den Drop auf Gorms Brüllen hört man seit #1226 (Zeile 9c). | #1205 | Spiel, Bosskampf; Titel, Lauf, Tod, Esc zum Titel | Ist die Überblendung weich? Springt oder beginnt ein Stück neu, wenn man stirbt oder zum Titel geht? Klickt oder springt etwas? | offen | |
| 9c | *Ersetzt durch 9k, soweit es die Wiederholung ab dem dritten Takt betrifft (jetzt im Wechsel mit der Percussion); Riser und Drop gelten weiter.* Neue Bossmusik (#1226, #1206): Die erste Phase des abgenommenen Boss-Stücks läuft einmal ganz (16 s) und wiederholt sich dann ab dem dritten Takt, bis Gorm auf 75 % fällt (bis #1229 waren es 60 %, siehe Zeile 9e). Ab 75 % von Gorms Gesundheit schwillt der Chor 16 s lang an, Gorm kämpft dabei weiter; mit dem Einsatz der vollen Musik brüllt er und geht in Phase 2 (vorläufig). Stirbt er vorher, folgt gleich der Ausklang. | #1226 | Spiel, Bosskampf; einmal langsam kämpfen, einmal Gorm schnell (vor dem Drop) besiegen | Fühlen sich die 16 s Anlauf bis Phase 2 richtig an? Hört man die Wiederholung ab Takt 3 oder in Phase 2 als Naht? Klingt der Ausklang nach einem Tod im Anlauf passend? | ändern (2026-12-19): „2ter teil der Phase 2 musik (percussion) kommt nur kurz mit riser, wenn phase 2 eingeläutet wird > sollte im wechsel in phase 1 laufen“; „Tick oder so ist im stück noch zu dominant (alle samples vorlegen lassen zum identifizieren) > etwas runter schrauben“ | #1254, #1255 |
| 9d | *Ersetzt durch 9k, soweit es die Stille nach dem Ausklang betrifft (jetzt spielt das ältere Boss-Stück); die Rückkehr der Katakomben-Musik gilt weiter, siehe 9k.* Musik nach dem Bosskampf (#1219, #1226): Nach Gorms Tod spielt der Ausklang, danach ist es im Bossraum wirklich still. Wer den Raum verlässt, hört die Katakomben-Musik zurückkommen, über einen Takt überblendet (vorläufig). | #1219, #1226 | Spiel, Gorm besiegen, im Raum bleiben, dann hinausgehen | Ist es nach dem Ausklang still? Kehrt die Katakomben-Musik beim Hinausgehen zurück, und ist die Überblendung weich? | ändern (2026-12-19): „nach der Bossmusik sollte die vorraummusik (erstes Bosstück) übernehmen“; auf Rückfrage: „Das ältere Boss-Stück“; Nachtrag: „Das ältere stück sollte auch im vorraum beim teleporter laufen“ | #1254 |
| 9k | Bossmusik-Ablauf (#1254): In Phase 1 wechseln sich Phase-1-Abschnitt (16 s, dann 12 s) und Percussion (16 s) ab, bis der Riser kommt; nach dem Ausklang spielt im Bossraum das ältere Boss-Stück, im Vorraum beim Teleporter ebenfalls (vorläufig). | #1254 | Spiel, Katakomben → Vorraum → Bossraum, Phase 1 eine Minute laufen lassen, Gorm besiegen, im Raum bleiben, dann hinausgehen | Klingt der Wechsel Phase 1 ↔ Percussion rund (Naht, Pegel der Percussion)? Kommt der Riser aus beiden Abschnitten sauber? Läuft das ältere Stück im Vorraum und nach dem Ausklang, und sind die Überblendungen weich? | offen | |
| 9 | Gruftwächter als neuer Gegner in den Räumen kurz vor Gorm: langsam, von vorn fast unverwundbar, breiter Schlag. | #940 | Spiel, letzte Räume vor dem Boss | Ist er lesbar und fair? Passt die Schwierigkeit? | offen | |
| 10 | Ghul kriecht auf Händen und Füßen, Hüfte um 0,57 m, Ellbogen nach hinten (vorläufig). Anlaufen 10, Auslaufen 12 Ticks, Schritt 1,5 m. | #1293 | Spiel, jeder Ghul im Lauf, von vorn und von der Seite | Sieht es nach Kriechen aus? Stimmt die Höhe? Wirken die Arme steif (gestreckt)? Rutschen die Zehen? | offen | |

**Neu aus dem Spieltest vom 2026-12-19** (keine Zeile der Liste, eigene Issues): „Gorms hitbox stimmt nicht, nachdem er die schockwelle ausgelöst hat (sitzt in der hocke) - ist von der seite invincible“ → #1249; „kann man über gorms kettenschwung springen? - Sollte man.“ → #1252. Zu den übrigen offenen Zeilen gab es an diesem Tag kein Urteil; sie bleiben offen.

### Beute und Räume

| Nr | Änderung | Issue | Wo ausprobieren | Frage | Urteil | Folge |
|---|---|---|---|---|---|---|
| 10 | Silber fliegt zum Spieler, sobald der Raum geräumt ist (0,5 s Verzögerung, 12 m/s, vorläufig). | #1041 | Spiel | Fühlt sich das Einsammeln gut an? Tempo und Verzögerung? | offen | |
| 11 | Jede Ebene gibt sicher eine Waffe und einen Gegenstand; notfalls springt Gorm ein (vorläufig). | #1042 | Spiel, mehrere Ebenen | Reicht die Beute je Ebene? | offen | |
| 12 | Kisten: weniger Kisten, gute seltener, dafür gibt jede gute sicher ein Stück (vorläufig). | #975 | Spiel | Sind Kisten jetzt lohnend, oder zu selten? Fehlt Silber? | offen | |
| 13 | Beute je Ebene nach festen Regeln: 2 bis 4 Stücke, Gorm gibt die fehlende Waffe, für jedes Schloss fällt sicher ein Schlüssel. | #974 | Spiel | Stimmt die Menge? Fehlten dir Schlüssel? | offen | |
| 14 | Geheimraum: Die rissige Wand bröckelt im Kampf nur und stürzt ein, wenn der Raum geräumt ist. | #985 | Spiel, rissige Wand mit aufgeladenem Schlag | Versteht man das Bröckeln ohne Geräusch? | offen | |
| 15 | Rissige Wand bricht nur noch bei freier Linie zum Schlag. | #1072 | Spiel | Fällt etwas auf (Wand bricht nicht, obwohl sie sollte)? | offen | |
| 16 | Die Wendeltreppe im Bossraum ist ein fester Körper. | #1001 | Spiel, Bossraum nach dem Sieg | Stört sie beim Laufen oder Schießen? | offen | |
| 17 | Treppengeländer ohne fehlendes Stück, Endpfosten oben. | #988 | Spiel, Bossraum; Ausstellungsraum | Sieht das Geländer richtig aus? | offen | |
| 18 | Rissige Wand: Platte sitzt ohne Rand. | #278 | Spiel | Sieht man noch einen Sprung in den Fugen? | offen | |

### Ich-Sicht, HUD und Modelle

| Nr | Änderung | Issue | Wo ausprobieren | Frage | Urteil | Folge |
|---|---|---|---|---|---|---|
| 19 | Jägeraxt: neue Ruhehaltung, aufrecht in der Faust, Fadenkreuz frei; Manschette und Unterarm folgen der Axt. | #986, #1097 | Spiel, Axt | Passt die Haltung im Lauf und im Schlag? | offen | |
| 20 | Keule und Peitsche in Ruhe höher und weiter außen gehalten. | #1069 | Spiel | Passt die Haltung? | offen | |
| 21 | Nachlade-Bewegung von Gewehr und Donnerbüchse in der Hand. | #926 | Spiel; `--clip rifle-reload`, `--clip blunderbuss-reload` | Liest sich das Nachladen? Passt das Tempo zur Ladezeit? | offen | |
| 22 | Lebensbalken: Ein Teilstrich steht für 25 HP, jeder vierte ist lang (vorläufig). | #972 | Spiel, mit Gesundheits-Stärkungen | Kannst du die HP daran ablesen? | offen | |
| 23 | Lebensbalken: wächst mit jeder Stärkung weniger, höchstens 205 Spalten; Nieten unter dem mittleren Strich (vorläufig). | #973, #1058 | Spiel, viele Stärkungen, Bosskampf | Passt die Länge? Sitzt der Bossbalken richtig? | offen | |
| 24 | Jäger: Gürtel in Gurtfarbe und flach; Schatten der Mantelschöße nur am Saum; Jäger steht als ganze Figur im Ausstellungsraum. | #938, #1074, #948 | Ausstellungsraum | Stimmt die Figur neben den Gegnern (Größe, Farben)? | offen | |
| 25 | Musik: `music.bossVolume` (1,99) wirkt jetzt im Spiel; die Bossmusik ist etwa 6 dB lauter als bisher (bis hierher lief sie wegen eines Fehlers mit Lautstärke 1; die Anhebungen aus #1229 und #1251 kamen nie an) (vorläufig). | #1294 | Spiel, Bosskampf und zurück in den Vorraum | Ist die Bossmusik jetzt laut genug, zu laut oder kratzig? Springt die Lautstärke beim Wechsel von Katakomben, Vorraum und Bosskampf, oder geht sie weich über? | offen | |

### Ohne Frage (nichts zu spielen)

Diese Änderungen stehen im Changelog, haben aber kein Spielgefühl, das ein Spieltest prüfen könnte. Sie stehen hier, damit der Abgleich mit dem Changelog aufgeht.

| Änderung | Issue | Warum ohne Frage |
|---|---|---|
| Eigene Zufallsströme für Gegner, Welt und nächsten Lauf; Fotoszene `room-corridor` | #484 | Gleiche Mittelwerte, nur andere Würfe je Seed |
| Spielzeit messen (`runs.log`, `tools/spielzeit.ps1`) | #963 | Werkzeug; liefert Zahlen aus dem Spieltest |
| Steam-Grafiken unter `store/steam/` | #937 | Vom Menschen schon angenommen, nicht im Spiel |
| Waffenhaltungs-Check und Richtlinien für die Ich-Sicht | #1067, #1077 | Werkzeug und Doku |
| `--give` bricht in der Release-Version mit Meldung ab | #1177 | Startoption für Entwickler; im Spiel ändert sich nichts |
| Datensicherung: Abbruch bei Ziel in der Quelle, strengere Bereinigung | #1184 | Werkzeug außerhalb des Spiels |

## Erledigt

Noch keine Einträge.
