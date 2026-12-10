# 0013 – Steam-Fahrplan: Demo zum Next Fest im Juni 2027, 1.0 ist das Vollspiel danach

- **Status:** angenommen (am 2026-12-08 mit dem Merge von PR 956 durch den Menschen)
- **Datum:** 2026-12-08
- **Löst ab:**
  - in [0011](0011-umfang-von-1-0.md): „Es gibt keinen festen Termin mehr“ – für die Demo gibt es jetzt feste Termine; 1.0 selbst bleibt ohne Datum, kommt aber nach dem Fest;
  - in [0011](0011-umfang-von-1-0.md): den Meilensteinplan ab v0.13, soweit er der Demo im Weg steht (siehe *Folgearbeit*).
- **Bleibt:** Der Pflichtumfang von 1.0 aus 0011. Online-Coop nach 1.0, aber offen gehalten ([0003](0003-online-coop-offenhalten.md)). Alles per Skript erzeugt (0009). Key-Art und Rolle „Steam-Seite“ ([0012](0012-store-auftritt-key-art.md)).

## Kontext

Silver & Ash soll auf Steam erscheinen. Steam bietet dafür einen eingespielten Ablauf: zuerst eine Shopseite, auf der Spieler das Spiel auf ihre **Wunschliste** setzen, dann eine kostenlose **Demo**, dann das **Steam Next Fest** (eine Woche, in der Steam Demos kommender Spiele bewirbt), danach das Vollspiel. Jedes Spiel darf nur an einem Next Fest teilnehmen, und das Vollspiel darf erst nach dem Fest erscheinen.

Das Fest im Februar 2027 ist abgesagt. Das nächste läuft vom 14. bis 21. Juni 2027; das übernächste ist für Oktober 2027 geplant, ohne Datum (Steamworks-Doku, gelesen am 2026-12-08). Die Termine und Quellen stehen in Issue #955.

Der Mensch hat entschieden, wörtlich:

- 2026-12-08, Termin: „Dann nehmen wir nextfest Juni mit und releasen danach.“
- 2026-12-08, was 1.0 heißt: „vollspiel ohne Koop“
- 2026-12-08, Umfang der Demo: „Ausschnitt, dafür poliert (Recommended)“
- 2026-12-08, nach der Demo: „Vollspiel zum Kauf, Termin offen (Recommended)“
- 2026-12-08, zum Umfang: „Das scope soll sich nicht zeitlich, sondern qualitativ ändern, wobei ersteres unter umständen nicht ausgeschlossen ist.“

Die Aussage vom 2026-12-04 („Ja, 1.0 = Steam-Demo (Recommended)“) ist damit abgelöst.

## Entscheidung

### Zwei Ziele statt einem

| Ziel | Was | Wann |
|---|---|---|
| **Demo** (Version 0.x) | ein polierter Ausschnitt, kostenlos, 20 bis 30 Minuten | öffentlich Mitte Mai 2027, Next Fest 14.–21. Juni 2027 |
| **1.0** | das Vollspiel zum Kauf, ohne Online-Coop, mit dem Pflichtumfang aus 0011 | nach dem Fest, Termin offen |

### Feste Termine der Demo

| Datum | Was |
|---|---|
| 26. April 2027 | Anmeldeschluss für das Fest; die Shopseite ist öffentlich |
| 10. Mai 2027 | Demo-Build und Shopseite sind zur Prüfung eingereicht |
| 24. Mai 2027 | letzte Frist von Steam für die Prüfung |
| 14.–21. Juni 2027 | Steam Next Fest |

### Schwelle zum 26. April 2027

Die Anmeldung zum Juni-Fest gilt nur, wenn am 26. April 2027 alle drei Punkte erfüllt sind:

1. Die Shopseite ist öffentlich.
2. Die Median-Spielzeit im Playtest liegt bei mindestens 18 Minuten.
3. Die Bot-Läufe des Testers enden ohne Absturz.

Wird die Schwelle verfehlt, entscheidet der Mensch, ob die Demo auf das Fest im Oktober 2027 wartet. Die Zahl 18 Minuten ist ein Richtwert von howtomarketagame.com, keine Angabe von Steam.

### Was in die Demo gehört (vorläufig, Vorschlag der Leitung)

Maßstab ist nicht die Menge, sondern dass jeder gezeigte Teil fertig aussieht und fehlerfrei läuft.

- **Drin:** alles, was bis 0.13 gebaut ist; ein Altar mit Effektwahl und den ersten Skills (#511–#514); ein neuer Gegner (#334); HUD und Menü in Richtung A (#342, #397); Props und mehr Texturen, so weit, dass Räume auf Screenshots verschieden aussehen (#214, #244); die abgenommene Fackel-Flamme (#855).
- **Erst im Vollspiel:** die übrigen Skills (#515–#520), Gruftwächter (#335), Zwischenboss-Räume (#337), Brunnen (#438), das überarbeitete Raumdesign im Ganzen (#215, #282, #284), der neue Soundtrack (#907, pausiert).
- **Offen:** wo die Demo endet (vor Gorm oder mit Gorm). Das entscheidet der Mensch, sobald die Spielzeit eines Durchlaufs gemessen ist.

### Wer was macht

- **Alles im Steamworks-Konto macht der Mensch:** Anmeldung mit Ausweis, Steuer- und Bankdaten, Gebühr, Hochladen, Einreichen, Veröffentlichen (wie schon in 0012).
- Die Leitung liefert Dateien, Texte, Builds und die Antworten für die Inhaltsbefragung als Entwurf.

### Messung

Der Fortschritt wird in jeder Retro an drei Zahlen gezeigt: Wunschlisten je Woche (liest der Mensch in Steamworks ab), Median-Spielzeit der Demo, Abstürze in Bot-Läufen. Dazu kommt die Zahl der offenen Issues je Zeile des Fahrplans in #955.

## Konsequenzen

- **Positiv:** Es gibt wieder einen Termin, der zum Streichen zwingt. Die Demo ist ein kleines, prüfbares Ziel. Der Pflichtumfang von 1.0 bleibt erhalten.
- **Negativ:** Bis Mai 2027 geht Arbeit in Dinge, die kein Spielinhalt sind: Shopseite, Trailer, Screenshots, Prüfungen. Steam braucht für Prüfungen Wochen, und diese Wartezeit lässt sich nicht verkürzen. Nach dem Fest wächst der Druck, das Vollspiel bald zu liefern.
- **Offen, nicht Teil dieser Entscheidung:** die KI-Offenlegung in Steams Inhaltsbefragung, die Altersfreigabe für Deutschland, Gewerbe und Steuern (Frage für einen Steuerberater), der Umgang mit dem öffentlichen Repository bei einem Kaufspiel, der Preis.
- **Folgearbeit:** Meilensteine auf GitHub neu schneiden (ein Meilenstein „Demo“ mit Fälligkeit 26. April 2027, die bisherigen v0.13 bis v0.16 aufteilen in Demo und Vollspiel); je Zeile des Fahrplans in #955 ein Issue; Schätzung für das Vollspiel in der nächsten Retro.
