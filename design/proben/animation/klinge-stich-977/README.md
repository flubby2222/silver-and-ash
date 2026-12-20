# Standardklinge: Stichanimation (Probestück zu #977)

Probe außerhalb des Spiels: nur Entwurf, kein Spielcode, kein PR. Alles aus dem echten Spiel gefilmt
(Foto-Szene `blade-probe` mit örtlichem Hilfs-Patch, `skripte/probe-tabelle.patch`; nicht eingecheckt, nur Probenwerkzeug).

## Dateien
- `blatt-heute.png`: der heutige Hieb (Tick 0 = Tastendruck, 18 Ticks).
- `blatt-A.png`, `blatt-B.png`, `blatt-A-neben-B.png`: je 18 Ticks in gleichem Abstand.
- `clip-heute.gif`, `clip-stich-A.gif`, `clip-stich-B.gif`: stumm, 20 Bilder/s bei 60 Ticks/s Quelle, also **dreifach verlangsamt** (Echtzeit wäre 0,3 s).
- `tabellen/tabelle-A.csv`, `tabelle-B.csv`: Haltung je 0,1 Tick (roll, kipp, gier, Verschiebung x/y/z); `messung-*.txt`: Spitzenpixel und Abstand je Tick.
- `skripte/`: `entwurf.py` (Fassungen, erzeugt die Tabellen), `haltung.py` (gleiche Rechnung wie `WeaponPose.Blade`), `glb.py`, `blatt.ps1` (Bildblatt), `probe-tabelle.patch` (Tabelle ins Spiel laden, Umgebungsvariable `STICH_TABELLE`).

## Heute
Hieb über 0,28 s = 16,8 Ticks: Schlag 0 bis 4 Ticks, Halten mit 6 % Überschwung bis etwa Tick 6,7, Rückweg mit Beruhigung. Gier 50 Grad, Roll plus 8, Nicken 12; die Klinge fegt waagerecht durchs Bild.

## Gemeinsame Zeit beider Stiche (Summe 16,8 Ticks wie heute)
| Phase | Ticks | Verlauf |
|---|---|---|
| Ausholen | 0 bis 3,4 | Kosinus, sanft an- und auslaufend; Hand zieht zurück |
| Anspannung | 3,4 bis 4,2 | Kriechen, 3 % weiter, fast Stillstand |
| Stoß | 4,2 bis 6,8 | beschleunigt (u hoch 2,4), schnell am Ende |
| Treffer-Halt | 6,8 bis 8,4 | 4 % Überschwung, abklingend |
| Rückholen | 8,4 bis 16,8 | 0,75 Smoothstep + 0,25 doppelter Smoothstep |

Ruhe-Roll 20 Grad bleibt in der Nähe (Ausholen 24, Stoß 22): Daumenseite und Manschette bleiben wie heute, es gibt keine Hand.

- **A, gerader Stoß aus der Hüfte:** Hand zieht tief links und nah an den Körper (Verschiebung -0,040 / -0,012 / -0,085 m), Spitze zeigt dabei flach nach vorn rechts (Pixel 300/300); Stoß zur Hand (0,010 / -0,030 / 0,095), Spitze im Fadenkreuz (427/238).
- **B, Stoß von oben über die Schulter:** Hand hoch und zurück (-0,010 / 0,085 / -0,055), Klinge steht hoch im Bild (Spitze 395/95); Stoß in einem Bogen nach vorn unten in dasselbe Ziel (Hand 0,010 / -0,035 / 0,095).

Geprüft: größter Spitzenabstand 0,272 m (A) und 0,271 m (B) nach dem Schrumpfen, Grenze 0,30 m; Spitze zeigt Tick 7 bis 9 auf das Fadenkreuz; Rückweg Ruhe wieder bei Tick 17. Alle Phasen an den gefilmten Bildern angesehen (kein Durchstich, keine dunkle Kappenfläche sichtbar, Hand und Klinge im Bild, Manschette in A Tick 4 bis 5 am linken Rand nur anliegend).

## Vorschlag Trefferfläche (nur Vorschlag, `balance.json` unverändert)
Der Stoß braucht eine schmale, lange Fläche: etwa Reichweite 3,0 m (heute 2,5 m Klinge, Stich reicht weiter) bei Breite/Winkel etwa 30 Grad statt 90. A und B gleich, da die Spitze beide Male im Fadenkreuz endet. Bleibt der Hieb daneben bestehen, behält er 2,5 m und 90 Grad.

## Zeitpunkt des Treffers
Das Spiel löst den Treffer heute beim Tastendruck aus (Ereignis `MeleeSwung`). Der sichtbare Stoß trifft bei A und B um Tick 6 bis 7. Die Treffer-Zeit müsste sich bei der Einbau-Aufgabe nach hinten verschieben; ich habe nichts daran geändert.

## Offene Frage an den Menschen
Ersetzt der Stoß den Hieb der Standardklinge oder kommt er als zweite Bewegung dazu (etwa Hieb und Stoß im Wechsel, oder Stoß auf die zweite Taste)?

## Empfehlung
**B.** Das Ausholen hoch über der Schulter ist schon im ersten Bild klar als Ausholen lesbar und die Klinge ist die ganze Zeit groß zu sehen; A bleibt im Ausholen näher an der Ruhe, sein Stoß ist weniger deutlich vom Ruhebild zu unterscheiden.

## Was noch schwach ist (ehrlich)
- Der Stoß selbst (Tick 6 bis 8) ist in beiden Fassungen der kürzeste Abschnitt und kommt als Sprung an: Der Weg nach vorn ist durch die Reichweitengrenze (Spitze maximal 0,30 m) auf wenige Zentimeter beschränkt; die Wirkung kommt aus dem Ausholen.
- In beiden Fassungen sieht die Stoß-Endstellung fast wie die Ruhehaltung aus (Spitze nur etwas näher zur Mitte). Mehr Vorwärtsweg bräuchte ein größeres Limit oder eine Hand tiefer im Bild.
- B Tick 4 bis 6: Die Manschette ist groß und belegt die linke obere Ecke; ein kleines graues Teil (Parierstange) sticht unter der Manschette heraus. Bitte im Spiel ansehen.
- Gemessen sind Klinge und Manschette; der Unterarm ist nur an den Bildern geprüft, nicht gemessen.
- Kein Ton, keine Nachschwingen der Schulter, kein Kamerawackeln.

## Gegenüber dem letzten Stück besser / Nächstes
Besser: erst die Bahn in Python mit der Spiel-Rechnung ausgelegt und gemessen (Spitzenpixel, Abstand) und dann gefilmt, statt Winkel zu raten; zweite Runde nach dem ersten Blatt (Stoß sichtbar gemacht, Manschette im Bild gehalten). Nächstes: den Stoß selbst länger und mit Nachfedern des Unterarms entwerfen und mit der Leitung ein größeres Limit abstimmen.
