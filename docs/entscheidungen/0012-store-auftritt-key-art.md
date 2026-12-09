# 0012 – Store-Auftritt: Key-Art aus Blender und eine eigene Rolle für die Steam-Seite

- **Status:** angenommen; Bildsprache am 2026-12-06 nachgetragen
- **Datum:** 2026-12-06
- **Ergänzt:** [0009](0009-leitung-designer-auto-merge.md) um eine weitere Designer-Rolle; [0010](0010-stil-ps1-nah-texturen.md) um eine Ausnahme für die Key-Art.
- **Bleibt:** Alles wird per Skript erzeugt, nichts heruntergeladen (0009). Eigene Welt, eigene Figuren (0001).

## Kontext

Silver & Ash bekommt eine Steam-Seite. Steam zeigt ein Spiel vor allem über **Capsules**: Werbebilder in festen Formaten, vom kleinen Listenbild bis zum breiten Bild über der Bibliothek. Der Mensch wünscht dafür **eine richtige Illustration, keinen Screenshot**.

Zur Wahl standen drei Wege:

1. **Key-Art aus Blender:** eine eigene Szene mit den Modellen aus dem Spiel, hoch aufgelöst gerendert und per Skript nachbearbeitet.
2. **Ein Illustrator gegen Bezahlung:** die stärkste Wirkung, aber eine Ausnahme von „alles per Skript“.
3. **KI-Bildgenerator:** ein neues Werkzeug von außen; Steam verlangt dann eine Offenlegung im Store.

Der Mensch hat am 2026-12-06 **Weg 1** gewählt.

## Entscheidung

### Key-Art

- Es gibt **ein großes Motiv** (mindestens 3840 Pixel breit). Ein Skript schneidet daraus alle Steam-Formate und setzt das Logo.
- Szene, Licht, Nachbearbeitung, Logo und Zuschnitt entstehen per Skript (Blender-Python), wie alle Assets.
- **Ausnahme von 0010, nur für die Key-Art:** Die Grenzen für Dreiecke, Texturgröße, Farbzahl und das 15-Bit-Punktmuster gelten hier nicht zwingend. Ein Bild in Store-Größe darf genauer sein als das Spiel in 854 × 480. Die Welt muss aber erkennbar dieselbe bleiben: dieselben Figuren, Gegner, Räume und dieselbe Palette.
- **Bildsprache (entschieden am 2026-12-06, #934):** Die Key-Art ist **genau**, nicht spielnah: glatt gerendert, ohne 15-Bit-Punktmuster, mit vollem Licht und Tiefe. Die spielnahe Fassung machte den Blutmond fleckig.
- **Motiv (Vorgabe des Menschen, #934):** der Jäger von hinten, nur mit der Pistole, Ärmel wie im Spiel; er blickt auf ein großes Vampirschloss vor dem Blutmond; dazwischen Wälder und Hügel; genug ruhiger Platz für den Spielnamen. Gewählt ist die Komposition **„Titan“** (Skizze B): Jäger groß links im Vordergrund, das Schloss steht vor dem Mond, der Name unten rechts. **Der Jäger steht auf einem Hügel**, damit perspektivisch mehr vom Schloss ins Bild passt (Nachtrag des Menschen am selben Tag).
- Auf Capsules stehen nur Bild und Logo. Das verlangt Steam ohnehin.

### Rolle „Steam-Seite“

- Eine neue Rolle [`steamseite`](../../.claude/agents/steamseite.md) verantwortet Key-Art, Capsules, Logo, Store-Texte und die Auswahl der Screenshots. Sie läuft auf Sonnet wie die anderen Designer.
- Sie baut Bühne, Kamera, Licht und Zuschnitt. **Modelle baut weiter der Grafikdesigner**: Fehlt eine Figur (etwa der Jäger, den das Spiel aus der Ich-Sicht nie zeigt), beauftragt die Leitung ihn.
- Probestücke liegen unter `design/proben/steam/`, freigegebene Grafiken unter `store/steam/`, jede Datei mit Zeile in `assets/HERKUNFT.md`.
- Wie bei allen Designern: Probestücke zuerst, der Mensch nimmt den Stil ab, jedes Urteil steht in `docs/design/abnahmen.md`. Probestücke außerhalb des Spiels zählen nicht zu den drei Code-Sitzungen.
- **Hochladen auf Steam und alles im Steamworks-Konto macht der Mensch.** Die Rolle liefert Dateien und Texte.

## Konsequenzen

- **Der Jäger braucht ein Modell.** Bisher gibt es ihn nur als Arm und Waffe in der Ich-Sicht. Für die Key-Art baut der Grafikdesigner eine ganze Figur; sie kann später auch für Coop, Menüs oder den Trailer dienen.
- **Die Key-Art wirkt weniger gemalt** als die Arbeit eines Illustrators. Dafür bleibt die Herkunft jeder Datei eindeutig, und die Capsule verspricht nichts, was das Spiel nicht zeigt.
- **Das Logo entsteht ebenfalls per Skript** ohne fremde Schriften. Das kostet mehr Arbeit als eine fertige Schrift.
- Ein Trailer und weitere Store-Arbeit sind nicht Teil dieser Entscheidung; sie bekommen bei Bedarf eigene Issues.
