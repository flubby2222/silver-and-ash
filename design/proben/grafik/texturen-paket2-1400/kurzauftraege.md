# Kurzaufträge für die Akzente (#1400, Runde 4)

## Stand der Abnahme (Urteil des Menschen zu Runde 4: „Texturen übernehmen“, 22.12.2026)

- **Angenommen** (Kacheln unter `texturen/`): die ruhigen Grundkacheln (Wand E, F, G; Boden G, I; Decke G, H, I), Pilaster, Trittstein, zugemauerter Durchgang, Grabplatte, Gebeine; dazu die gesetzten Flecken (Schicht B: Wasserläufe und Ruß, `tools/textures/fleckenschicht.py` mit `staerke=2`, als Rechnung, nicht als Kachel).
- **Gebeine nur dort, wo man nah vorbeiläuft** (aus 10 m ist es nur ein dunkles Loch).
- **Durchgang, Grabplatte und gesetzte Flecken sind sparsame, begründete Akzente**, nie flächig und nie so dicht, dass sie ein Muster bilden.
- **Schicht A (Weltflecken) entfällt.**
- **Nicht angenommen** (bleiben als Option in den Skripten, ohne Kachel im Ordner): Kalkfahne und Salzausblühung (`sinter()`, `salz()` in `runde4.py`), Moos (`moos()` in `runde3.py`). Ebenfalls nicht übernommen sind die Kacheln aus Runde 1 und 2, die nur in `texturen.py` stehen (Wand H und I, Boden F und H).
- **Einbau** nach dem 27.12. als eigene Issues; bis dahin ist nichts davon im Spiel.


Akzente liegen nie flächig: je Raum einzeln, an einer Stelle mit Grund, in ihrer Grundkachel. Seit Runde 4 sind sie zwei Kacheln groß (Urteil: „Akzente vergrößern“); das Moos ist gestrichen (in Steinfarben liest es sich als Ruß).

## Gebeine (`catacomb_floor_i_bones_2x2`, 2 x 2 m; Grundkachel Pflaster `floor_i`)
- Was: Das Pflaster ist eingebrochen, in der Erde liegen Knochen kreuz und quer, halb verschüttet, ein Schädel; einzelne sind aufs Pflaster verschleppt.
- Wo: In einer toten Ecke am Wandfuß, nicht auf dem Laufweg.
- Wer: Das Pflaster legte die Bruderschaft über ältere Gräber; niemand hat die Stelle je geflickt.
- Alter: Jahrhunderte; Kanten der Steine abgebrochen. Stimmung: Hier liegt mehr darunter.

## Kalkfahne – nicht angenommen (`catacomb_wall_f_sinter_1x2`, 1 x 2 m; Grundkachel feuchte Wand `wall_f`)
- Was: Flacher, heller Kalk in drei Zungen aus einer Fuge, Fugen scheinen durch, ringsum nasser Stein, unten eine Kruste.
- Wo: Unter einer undichten Stelle, am besten unter einem Wasserlauf der zweiten Schicht.
- Wer: Niemand, das Wasser. Alter: Jahrzehnte. Stimmung: Es tropft noch.

## Salzausblühung – nicht angenommen (`catacomb_wall_f_salt_2x1`, 2 x 1 m; Grundkachel `wall_f`)
- Was: Dunkler, feuchter Sockel, darüber eine zackige helle Salzlinie, Salz in den Fugen, Krümel am Boden.
- Wo: Wandfuß nahe einer feuchten Ecke oder neben den Gebeinen.
- Wer: Niemand, aufsteigende Feuchte. Alter: Jahre. Stimmung: Die Mauer zieht Wasser.

## Grabplatte (`catacomb_floor_i_grave_1x2`, 1 x 2 m; Grundkachel Pflaster `floor_i`)
- Was: Grab in Körpergröße; die Platte mit Kreuz und unlesbarer Schrift ist zur Seite geschoben, links klafft ein Spalt.
- Wo: In der Mittelachse vor einer Wand, immer allein.
- Wer: Ein Steinmetz der Bruderschaft für einen der Ihren; jemand hat es seither geöffnet.
- Alter: sehr alt, gesprungen. Stimmung: Ist da noch jemand drin?

## Zugemauerter Durchgang (`catacomb_wall_f_arch_2x2`, 2 x 2 m; Grundkachel `wall_f`)
- Was: Rundbogen mit Keilsteinen, Kämpfern und Schwelle, die Öffnung (1,2 m breit, 1,7 m hoch) mit Bruchstein zugesetzt, ein Loch.
- Wo: Rückwand am Ende einer Blickachse, höchstens einmal je Raum.
- Wer: Der Durchgang führte zu den ersten Gräbern; zugemauert hat ihn später jemand in Eile.
- Alter: Bogen verwittert, Füllung jünger und unsauber. Stimmung: Etwas sollte nicht heraus.
- Rundbogen statt Spitzbogen: Spitzbögen gehören laut Art-Bible nur Rahmen, Deckenbogen und Nische, nie der Wandfläche.

## Übergänge (Entscheidung Runde 3)

- **Ein Pilaster für alle Wandpaare** (`catacomb_wall_pilaster`): beide Ränder sind eine Fuge, die Lagerfugen liegen auf 0,25 m. Eine Kachel statt je einer verzahnten je Paar (bei drei Wandsorten drei).
- **Ein Trittstein für alle Bodenpaare** (`catacomb_floor_sill`): schmale Kleinsteinlagen an beiden Seiten schließen an Platten wie an Pflaster an. Für die andere Richtung wird die Kachel gedreht.
- Decken bekommen keinen Übergang: Sie liegen im Dunkeln (Stufe 2), eine Sorte je Raum.
