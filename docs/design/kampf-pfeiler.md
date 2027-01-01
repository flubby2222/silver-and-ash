# Pfeiler des Kampfgefühls

Ein Pfeiler ist ein Leitsatz, an dem jede Kampf-Entscheidung gemessen wird. Passt eine Idee zu keinem Pfeiler oder widerspricht sie einem, kommt sie nicht ins Spiel.

- **Stand:** vom Menschen am 2026-12-10 bestätigt („Stimmt alles ganz gut.“), mit einem Vorbehalt zu Pfeiler 4 (Wortlaut in [#1018](https://github.com/flubby2222/silver-and-ash/issues/1018)).
- **Ergänzt am 2026-12-24** nach der Combo-Fragerunde (Wortlaut an [#1017](https://github.com/flubby2222/silver-and-ash/issues/1017)): die Sätze zu Taumeln und Stun, zur Combo und zum Festhalten. Die Entscheidungen sind vom Menschen, die Formulierungen und Begründungen von der Leitung. Im Spiel sind davon die Combo (#1593) sowie der längere Stun samt Gorms Verlangsamung (#1594), noch nicht das Taumeln (#1086); den heutigen Stand zeigt das [Wiki](../wiki/trefferzustaende.md).
- **Vorlage:** GDC-Vortrag „Dreamscaper: Killer Combat on an Indie Budget“, vom Menschen als Grundlage genannt. Die Übertragung auf Silver & Ash und die Beispiele stammen von der Leitung.
- **Verwandt:** [trefferzustaende.md](trefferzustaende.md), [ADR 0003](../entscheidungen/0003-online-coop-offenhalten.md).

## 1 Hart, aber fair

Jeder Tod ist für den Spieler erklärbar. Gegner kündigen ihre Angriffe sichtbar und hörbar an, und es gibt immer eine Antwort darauf (ausweichen, Abstand, unterbrechen).

- Keine Treffer von außerhalb des Bildes ohne Vorwarnung.
- Ausholbewegungen sind klar zu lesen.
- Bosse sind schwer, aber lernbar: Mehrere Anläufe sind gewollt.

## 2 Jeder Treffer hat Gewicht

Ein Treffer ist zu sehen, zu hören und am Gegner abzulesen.

- Taumeln (kurz, durch aufgeladene Schläge oder einen Boon, #1595) und Stun (deutlich länger, durch Waffeneffekte) sind klar zu unterscheiden; Treffer-Effekte, kurzes Anhalten beim Einschlag (nur in der Darstellung), Trefferklang je Waffe.
- Gilt in beide Richtungen: Auch Schaden an einem Spieler ist deutlich zu sehen und zu hören; die Steuerung behält er dabei (siehe [trefferzustaende.md](trefferzustaende.md)).

## 3 Klinge und Schusswaffe greifen ineinander

Keine Waffe ist allein die beste Lösung. Nahkampf und Fernkampf öffnen einander Gelegenheiten.

- Die **Combo** belohnt den Wechsel (Entscheidung vom 2026-12-24, Issue #1593): Abwechselnde Treffer beider Hände geben mehr EP je Kill. Sie gibt keinen Extraschaden, damit sie Können belohnt und die Gegner nicht zu leicht macht.
  - **Nachtrag 2027-01-01 (#1797), ersetzt die zwei Sätze davor:** Nach dem Ausprobieren beider Fassungen gibt die Combo mehr Schaden statt mehr EP, ab 3, 6 und 10 Treffern je 10, 20 und 30 %. Wortlaut: „Die damage combo ist es. Der schaden sollte mict jeder stufe direkt, auch innerhalb der combo, verteilt werden.“
- Starke, aufgeladene Schläge dürfen die Combo nicht bestrafen: Beim Aufladen steht ihre Zeit still.
- Beispiel: Ein aufgeladener Hieb lässt den Gegner taumeln, der Schuss nutzt das Fenster.
- Waffen werden nach ihrer Rolle im Zusammenspiel ausbalanciert, nicht nur nach Schaden pro Sekunde.
- Improvisation gehört hierher: Ein Spieler löst eine Lage mit dem, was gerade da ist.

## 4 Überlegt statt hektisch

Der Kampf belohnt Stellung, Timing und die Wahl des Ziels, nicht schnelles Tastenhämmern.

- Munition und Heilung sind knapp genug, dass man sie einteilt.
- Das Tempo bleibt flott; gemeint ist Entscheiden, nicht Warten.
- **Vorbehalt (Wortlaut des Menschen)** zu einer Mechanik, bei der ein Spieler beim Ausholen nicht sofort ausweichen kann: „Diese Option sollte dann sehr gut gebalanced sein.“, „Die Mechanik ausweichen durch eine weitere mechanik zu sperren resultiert darin, dass diese ggf. unbeliebt und nicht verwendet wird.“ und „Die mechanik muss gut geplant sein, damit sie keinen Frust auslöst.“
- **Deutung der Leitung (nicht seine Worte):** Das Ausweichen wird nicht nebenbei durch eine andere Mechanik gesperrt. Eine Mechanik, die es sperrt oder einschränkt, kommt nur als eigenes, geplantes und ausbalanciertes Issue ins Spiel und wird dem Menschen vorher vorgelegt.
- **Kein Gegner lässt sich dauerhaft festhalten.** Taumeln hat eine Schonzeit; Gorm bleibt auch gegen starke Effekte beweglich (Mensch, 2026-12-24: „ich bin für eine verlangsamung. Dadurch bleibt gorm agil, auch bei OP Kombos.“).

## 5 Allein und zu zweit gleich gut

Nichts im Kampf setzt voraus, dass es genau einen Spieler gibt (Wortlaut des Menschen: „Muss Koop-Kompatibel bleiben“).

- Kein Anhalten der Zeit für alle, keine Zeitlupe in der Simulation.
- Gegner wählen ihr Ziel unter mehreren Spielern.
- Effekte wie Taumeln gelten für jeden, der zuschlägt; die Combo zählt je Spieler.
- Für 1.0 ohne Koop heißt das: nichts einbauen, was Koop später verbaut.
