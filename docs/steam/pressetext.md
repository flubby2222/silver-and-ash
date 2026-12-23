# Pressetext und Anschreiben (Entwurf, #965)

**Stand:** Entwurf vom 2026-12-23, vom Menschen noch nicht abgenommen. Nichts wurde verschickt; verschicken tut nur der Mensch. Empfänger stehen in [streamer-liste.md](streamer-liste.md).

**Vor dem Versand:** Platzhalter füllen, „planned“ gegen den wirklichen Stand prüfen (Termine nach [ADR 0013](../entscheidungen/0013-steam-fahrplan-demo-und-vollspiel.md)) und den KI-Absatz mit der dann gültigen Fassung der Inhaltsbefragung (#960) abgleichen. Die Spielaussagen folgen dem Beleg-Verzeichnis im Store-Text-Entwurf (#959, PR 1396).

| Platzhalter | Inhalt |
|---|---|
| `[DEVELOPER NAME]` | Name oder Künstlername, den der Mensch nennen will |
| `[PRESS CONTACT]` | eigene Adresse für das Projekt |
| `[CITY, DATE]` | Ort (kann entfallen) und Versandtag |
| `[STEAM LINK]`, `[DEMO LINK]` | Shopseite und Demo |
| `[PRESS KIT LINK]` | Ordner oder Seite mit Bildern, nicht im Repository |

## Pressetext

<!-- press:start -->
**Silver & Ash**
*A gothic first-person action roguelike with a PS1-inspired low-poly look*

**[CITY, DATE]**: Silver & Ash is a single-player action roguelike in gothic catacombs, developed by [DEVELOPER NAME] for Windows. A free demo is planned for mid-May 2027 and will take part in Steam Next Fest (June 14–21, 2027). The full game is planned as a paid release after the festival; the date is open.

**Two hands, one fight.** Melee and ranged weapons sit on their own buttons. Hit an enemy with one, follow up quickly with the other, and the second hit lands as a critical. It works both ways: cut and then shoot, or shoot and then close in. Hold the attack to charge a strike, aim for the head, and dodge to break off a reload. Jumping, dashing and dodging cost stamina, and most enemy attacks announce themselves.

**A new layout every run.** Rooms are built by hand and put together differently each time. Combat rooms seal behind iron gates. Treasure rooms need a key, some walls hide more than stone, and teleporters save you the way back. Every level up offers a choice of boons, and death takes your level, weapons and items.

**What waits down there.** Blade, club, hunting axe or a whip that drags lighter enemies in; pistol, rifle, blunderbuss, stake crossbow or throwing knives. Ghouls crawl out of the dark, bats dive and spit blood, and the demo ends with Gorm, the Chained: a troll with club and chain who breaks the columns you hide behind.

**Planned for the full game:** a hub between runs with permanent unlocks, a tutorial and more skills.

**How it is made.** The game's content is AI-generated: AI tools wrote the code and in-game text and created models, textures, animations, interface, sound, music and store art through scripts. A human directs the project, reviews art and sound and decides what ships. No third-party art was copied or traced; one ambient sound file uses a processed recording from a CC0 library. Nothing is generated while you play.

**Fact sheet**
Developer: [DEVELOPER NAME] · Platform: Windows · Players: 1 · Language: English · Controls: keyboard and mouse
Steam: [STEAM LINK] · Demo: [DEMO LINK] · Images: [PRESS KIT LINK] · Contact: [PRESS CONTACT]
<!-- press:end -->

**Wenn die CC0-Datei entfernt ist** (Variante B in #960): den Halbsatz „one ambient sound file …“ streichen und den Satz ersetzen durch „The game includes no downloaded art or audio, and no third-party art was copied or traced.“

**Bewusst nicht im Text:** „einzigartig“ oder Ähnliches zum Nah- und Fernkampf (laut Marktanalyse gibt es Ähnliches), Vampire (es gibt noch keinen Vampir-Gegner), Spieldauer (siehe Offene Punkte), Koop, Controller, Preis, Altar und Fähigkeit „Ash Nova“ (für die Demo beschlossen, noch nicht gebaut).

## Anschreiben

Höchstens 120 Wörter. Der erste Satz muss zum Empfänger passen, sonst lieber nicht senden. Die Demo ist kostenlos, darum braucht es keinen Schlüssel.

### Englisch

<!-- mail:start -->
Subject: Silver & Ash: gothic first-person roguelike, free demo

Hi [NAME],

I saw your video "[VIDEO TITLE]" and thought this might fit. Silver & Ash is a single-player action roguelike in gothic catacombs with a PS1-inspired look. Hit an enemy with melee, follow up quickly with a shot (or the other way round), and the second hit is critical.

The free demo [is live / goes live on DATE]: [DEMO LINK]
Press text and images: [PRESS KIT LINK]

To be upfront: code, art and audio are AI-generated under human direction. If that rules it out for you, no problem, and thanks for reading.

Best,
[DEVELOPER NAME]
[PRESS CONTACT]
<!-- mail:end -->

### Deutsch (für die deutschsprachigen Kanäle)

<!-- mail-de:start -->
Betreff: Silver & Ash: Gothic-Roguelike aus der Ego-Sicht, kostenlose Demo

Hallo [NAME],

ich habe dein Video „[VIDEOTITEL]“ gesehen, vielleicht passt das: Silver & Ash ist ein Action-Roguelike für Einzelspieler in gotischen Katakomben, im PS1-nahen Stil. Triffst du einen Gegner mit der Nahkampfwaffe und setzt schnell einen Schuss nach (oder umgekehrt), ist der zweite Treffer kritisch.

Die kostenlose Demo [ist da / kommt am DATUM]: [DEMO LINK]
Pressetext und Bilder: [PRESS KIT LINK] (Texte und Spiel sind englisch)

Ganz offen: Code, Bild und Ton sind KI-erzeugt, ein Mensch führt Regie. Wenn das für dich nicht passt, kein Problem, danke fürs Lesen.

Viele Grüße
[DEVELOPER NAME]
[PRESS CONTACT]
<!-- mail-de:end -->

## Bilder und GIFs

### Schon vorhanden (`store/steam/`, abgenommen in #937)

| Datei | Maße | Wofür im Pressepaket |
|---|---|---|
| `header_capsule.png`, dazu `.mp4`/`.webm` (12 s) | 920 × 430 | Titelbild in Artikeln und E-Mails |
| `main_capsule.png`, dazu `.mp4`/`.webm` | 1232 × 706 | großes Titelbild |
| `vertical_capsule.png` | 748 × 896 | Hochformat |
| `library_capsule.png` | 600 × 900 | Hochformat, soziale Netze |
| `library_hero.png` (ohne Logo) | 3840 × 1240 | Banner |
| `library_logo.png` (freigestellt) | 1280 × 172 | Logo auf eigenen Vorschaubildern |
| `page_background.png` (ohne Logo) | 1438 × 810 | Hintergrund |
| `small_capsule.png` | 462 × 174 | nur für Listen |

Das sind gerenderte Bilder (Key-Art), keine Bilder aus dem Spiel. Im Pressepaket so benennen.

### Fehlt

| Was | Menge und Maße | Stand |
|---|---|---|
| Screenshots aus dem Spiel | mindestens 5, 1920 × 1080 (16:9), nur Spielgeschehen (Steamworks-Vorgabe, geprüft am 2026-12-23) | #957, offen |
| GIFs aus dem Spiel, ohne HUD | 4 kurze: Kombo (Hieb, dann Schuss), Gorm zerbricht eine Säule, Peitsche zieht einen Gegner, Gitter schließen den Kampfraum | Aufnahme mit F9 ist gebaut, für die Werbung noch keines ausgesucht |
| Trailer | 1 | #958, offen |
| 2 Ankündigungs-GIFs aus der Key-Art mit Spielname und Demo-Start bzw. Erscheinungsdatum | Wunsch des Menschen in #958 | nicht gebaut |
| Kurzes Spielvideo ohne Kommentar, 30 bis 60 s | für Seiten und Kanäle als Material (Vorschlag) | nicht gebaut |
| Pressepaket (alles oben als Ordner zum Herunterladen) | 1 | Ablageort offen |

## Offene Punkte für Freitag (25.12.)

1. **KI:** Zwei passende große Kanäle lehnen KI-Spiele ab ([Liste](streamer-liste.md)). Bleibt der offene Satz im Anschreiben (mein Vorschlag: ja)?
2. **Absender:** Unter welchem Namen und mit welcher Adresse tritt das Projekt auf? Zeigt sich jemand in Videos?
3. **Pressepaket:** Wo liegt es? Links ins Repository taugen nicht, sobald es privat ist (#968).
4. **Spieldauer:** ADR 0013 nennt 20 bis 30 Minuten, gemessen sind etwa 11 bis 12 je Durchlauf (#967). Bis zu einem Messwert nennt der Text keine Zahl.
5. **Jäger-Wort:** „vampire hunter“ als Genre-Signal erst, wenn ein Vampir im Spiel ist?
