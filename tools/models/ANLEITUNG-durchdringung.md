# Anleitung: Durchstiche einer Mantelbewegung finden und beheben

Für den flexiblen Mantel des Jägers (Issue #1074), übertragbar auf jede Bewegung, die mit `durchdringung_check.py` geprüft wird.
Geschrieben nach Runde 5 so, dass eine Sitzung ohne Vorwissen jeden Schritt ausführen kann. Alle Befehle aus dem Wurzelordner
des Repositories (oder des Worktrees) in Git Bash.

## 0. Vorbereitung

```
B="/d/Program Files/Blender Foundation/Blender 5.3/blender.exe"          # Blender
PY="/d/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe"   # Python mit numpy (für mantel_vergleich.py)
C=<Ordner>/cache                                                           # Ordner für gerechnete Mantelfolgen (wird geteilt)
```

- Ein Szenario braucht in Blender 3 bis 4 Minuten (Simulation plus Check über alle Bilder). Mehrere Läufe dürfen parallel laufen
  (je ein eigener Befehl im Hintergrund), drei gleichzeitig gehen gut. Warteschleifen immer mit `timeout`.
- `--cache $C` speichert jede gerechnete Folge als `<szenario>_<symmetrie>_<hash>.npy`. Der Hash enthält alle Parameter und
  `GRENZEN_VERSION`; der Prüfer schreibt ihn in die Fortschrittszeilen (`lauf_rechts_1b8a75 0 / 264`). Wer die Rechnung ändert,
  ohne dass sich ein Parameter ändert, erhöht `GRENZEN_VERSION` in `mantel_lib.py`, sonst liest der Prüfer eine alte Folge.
- Die Szenarien: `ruhe`, `wind_leicht`, `wind_mittel`, `wind_stark`, `lauf`, `drehung` (abgenommen werden diese sechs),
  dazu `boeig`, `wind_vorn/hinten/links/rechts`.
- `--ohne-durchdringungs-check` ist tabu. Der Check darf nur schärfer oder richtiger werden, nie bequemer.

## 1. Ausgangslage messen

```
"$B" --background --python tools/models/mantel_pruefen.py -- assets/models/hunter.glb --szenarien lauf,drehung --cache "$C" > aus.txt 2>&1
grep "^DURCHDRINGUNG" aus.txt | grep -v ausnahme
```

Die letzte Zeile je Szenario sagt `GRUEN` oder `ROT` und `mit_treffer=<rote Bilder>`. Die Zeilen davor fassen je Teil, Gegner und
Art zusammen: `art` ist `UEBERLAPP` (Dreiecke schneiden sich), `INNEN` (Punkt liegt im anderen Teil, `tiefe_mm` = wie tief) oder
`ABSTAND` (näher als 2 mm, flimmert). `erstes_bild` ist das erste rote Bild; `ort` ist der Mittelwert aller Trefferpunkte dieses
Bildes, liegt also bei zwei getrennten Treffern zwischen ihnen (dann mit Schritt 3 je Punkt messen).

## 2. Den Check absichern (vor jeder Änderung am Check, und wenn ein Treffer verdächtig aussieht)

**Gegenprobe gegen einen bekannt roten Stand:** Der Mantel aus Runde 2 durchsticht Stiefel und Hose sichtbar. Ein Check, der das
nicht mehr findet, ist kaputt.

```
git show <runde-2-commit>:tools/models/mantel_lib.py > <scratch>/r2/mantel_lib.py
"$B" --background --python tools/models/mantel_gegenprobe.py -- assets/models/hunter.glb --lib <scratch>/r2/mantel_lib.py --szenarien ruhe --cache "$C"
```

Erwartet: `ROT`, dabei `boot_l` (etwa 16 mm) und `leg_hose` (etwa 15 mm). Stand Runde 5: 90 von 90 Bildern rot.
Umgekehrt `--check <alter_check.py>` gegen die aktuelle Bewegung: so sieht man, welche Treffer eine Änderung am Check wegnimmt.

**Zweitmessung (Fehlalarm oder echt?):**

```
"$B" --background --python tools/models/mantel_gegenprobe.py -- assets/models/hunter.glb --szenarien lauf --cache "$C" --zweitmessung
grep "^ZWEIT" aus.txt
```

Je INNEN-Treffer eine Zeile `ZWEIT ... parity=<0..1> profil_mm=<mm> urteil=<ECHT|FEHLALARM|UNKLAR>`:

| Messung | Bedeutung | Lesart |
|---|---|---|
| `parity` | Anteil von 16 waagerechten Strahlen, die das Zielnetz ungerade oft kreuzen | 1,0 = sicher innen, 0,0 = sicher außen |
| `profil_mm` | Abstand zur Hosen-/Stiefelfläche aus dem Beinprofil, negativ = innen | nur für `leg_hose`, `boot_*`; grob (3 cm × 15 Grad, nach außen gerundet) |

Urteil `ECHT`, sobald eine der beiden innen sagt; `FEHLALARM` nur, wenn beide außen sagen; `UNKLAR` ohne Profil (Hand,
Manschette) bei parity außen: dann das Trefferbild ansehen (`--bilder ordner`). Parity allein reicht nicht: Beim hohlen
Stiefelschaft kreuzt ein Strahl Innen- und Außenwand und zählt gerade, obwohl der Punkt in der Wand steckt.

Beispiel Runde 5: Der alte Check (vor Runde 4) meldete im Lauf INNEN 49 mm (coat_l) und 60 mm (coat_r); Zweitmessung: parity
0,00, Profil +5 bis +52 mm, also Fehlalarm. Der Check seit Runde 4 meldet sie nicht mehr; alle 26 verbliebenen INNEN-Treffer
sind ECHT. Eine Änderung am Check kommt nur mit dieser Gegenprobe in die LIESMICH.

## 3. Die Ursache messen

```
"$B" --background --python tools/models/mantel_diagnose.py -- assets/models/hunter.glb --szenario lauf --naechste 2 \
    --ort 57:-0.195,0.573,-0.133 [--ort bild:x,y,z ...] [--param k=v,...]
```

Für jeden Ort die Mantel-Dreiecke, die ihm im fertigen Bild am nächsten liegen, und je Ecke die Lage nach jeder Stufe:
`roh` (Verschiebungs-Haut ohne Grenzen), `kapsel` (Profil- und Kapselprojektion, das, was das Spiel rechnen würde), `fein`
(Feinschliff gegen die echten Netze), `ende` (nach dem Nachschliff, das sieht der Check).

So liest man es:
- `abstand_mm` des Dreiecks zum Ort über 2 mm: falsches Dreieck, `--naechste` erhöhen oder `ort` aus einer ZWEIT-Zeile nehmen.
- `l_mm`/`r_mm` negativ: Ecke (die ersten drei Werte) oder Schwerpunkt (vierter Wert) liegt im Profil des linken/rechten Beins.
- `winkel_l_grad` der drei Ecken weit auseinander (mehr als 90 Grad): Das Dreieck spannt sich über das Bein. Alle Ecken sind
  draußen, aber der Schwerpunkt ist drin. Das war in Runde 5 die Hauptursache.
- `schub_mm` in `kapsel` von über 100 mm: Die Projektion schiebt eine Ecke auf die falsche Seite oder die Stützpunkte schieben
  sie Durchlauf um Durchlauf weiter (Spur je Durchlauf: siehe unten).
- `schub_mm` in `ende` gleich bei allen drei Ecken (etwa 48 oder 56 mm): Der Nachschliff ist bis an seine Grenze gelaufen
  (12 Pässe × 4 mm), hat den Fall also nicht gelöst. Die Ursache liegt davor.
- `fest_fak` 0 und `handzone=True`: Die Ecke hängt an der Hand fest und wird nicht bewegt; Treffer dort kommen vom Bein, das
  sich an die Tasche heranbewegt, oder von beweglichen Nachbarn, die die Tasche über das Bein ziehen.

**Spuren und Sprünge:** `mantel_vergleich.py` liest zwei Folgen aus dem Cache:

```
"$PY" tools/models/mantel_vergleich.py "$C/lauf_rechts_<neu>.npy" --bezug "$C/lauf_rechts_<alt>.npy"
```

`SPRUNG` ist der größte Weg einer Ecke von einem Tick zum nächsten (ein Sprung über etwa 30 mm ist im Clip ein Ruck),
`BEZUG` die größte Abweichung von der alten Folge (0,0 mm = Bewegung unverändert; damit belegt man, dass Ruhe und Wind
gleich bleiben).

## 4. Die Bewegung ändern

Neue Werte kommen als Eintrag in `PARAM` in `tools/models/mantel_lib.py` (mit Kommentar: was, warum, Runde), nicht als feste Zahl im
Code. Ausprobieren ohne Codeänderung mit `--param name=wert,name=wert` (Prüfer, Film, Diagnose, Gegenprobe nehmen es gleich an).

| Parameter | Wirkt auf | Stand | Wirkung gemessen (rote Bilder von 264) |
|---|---|---|---|
| `bein_luft` | Mindestluft Ecke-Bein, sobald das Bein sich bewegt (skaliert mit der Beinbewegung `s`) | 0,006 m (Runde 4) | Lauf 28 auf 26; Runde 5 mit 0,009: Lauf 3 auf 2 (nicht übernommen, nur ABSTAND verschoben) |
| `bein_richtung_ruhe` | tief im Bein liegende Ecken in ihrer Ruherichtung um die Beinachse statt radial hinausschieben; Gewicht 1 - r/need | 1,0 (Runde 5) | Lauf 25 auf 6, Drehung 10 auf 10 (Beine stehen dort) |
| `bein_richtung_stand` | Anteil davon bei stehendem Bein (Drehung, Wind) | 1,0 (Runde 5) | Drehung 10 auf 2; allein Wind stark 4 auf 28 (ABSTAND) |
| `bein_richtung_flach` | Mindestgewicht der Ruherichtung auch für flach im Bein liegende Ecken, nur bei bewegtem Bein | 0 (nicht übernommen) | 1,0: Lauf 3 auf 5 (Bild 57 weg, dafür ABSTAND an der Hand), Sprünge 14 auf 87 Ticks über 100 mm; 0,25: Lauf 5, 47 Ticks |
| `hand_blend` | Breite der Zone um Hand, Manschette, Rüschen, in der der Mantel festgehalten wird (`fest_fak`) | 0,14 m (Runde 5, vorher 0,05) | Lauf 6 auf 5, Drehung 10 auf 5 (allein); mit `bein_richtung_stand=1` Drehung 0, Wind stark 0 |
| `iter_ecke` | Durchläufe der Ecken-Projektion je Tick | 12 | 30: Lauf 6 auf 15 (schlechter, Gürtel) |
| `rand_ecke` | Mindestabstand Ecke-Kapseloberfläche | 0,04 m | nicht geändert |
| `bein_bis_y` | oberhalb dieser Ruhehöhe keine Beinkollision (Gürtel) | 0,97 m | nicht geändert |

Reihenfolge, die sich bewährt hat: erst die Ursache mit Schritt 3 benennen, dann genau einen Parameter ändern, Lauf und Drehung
prüfen (Schritt 1), dann sofort Ruhe und alle drei Windstärken, weil eine Grenze, die bei stehendem Bein wirkt, auch den Wind
verändert. Eine Änderung, die bei abgenommenen Szenarien etwas verändert, mit `mantel_vergleich.py --bezug` belegen und in der
LIESMICH nennen.

## 5. Alle Szenarien neu prüfen und abgeben

```
"$B" --background --python tools/models/mantel_pruefen.py -- assets/models/hunter.glb --szenarien ruhe,wind_leicht,wind_mittel,wind_stark --cache "$C" > pruefung/runde-N/ruhe_wind.txt 2>&1
"$B" --background --python tools/models/mantel_pruefen.py -- assets/models/hunter.glb --szenarien lauf,drehung --cache "$C" > pruefung/runde-N/lauf_drehung.txt 2>&1
```

Erst wenn alle sechs `GRUEN` melden: Clips (der Film bricht bei rotem Check ab).

```
"$B" --background --python tools/models/mantel_film.py -- assets/models/hunter.glb <bilder> --szenario lauf,drehung --ansicht vorn,links --cache "$C"
"$B" --background --python tools/models/mantel_film.py -- assets/models/hunter.glb <bilder> --szenario lauf,drehung --ansicht vorn,links --nah --mitte 0.82 --bildhoehe 0.55 --marke huefte --cache "$C"
python tools/models/mantel_kodieren.py <bilder> <clips>
python tools/models/mantel_raster.py <bilder> <clips>/raster.png --zeilen lauf,drehung --spalten vorn,links
```

## 6. Sackgassen (nicht wiederholen)

| Versuch | Runde | Warum verworfen |
|---|---|---|
| mehr Nachschliff-Pässe, Nachschliff-Grenze 0,12 m | 4 | keine Änderung: Der Nachschliff schiebt waagerecht von der Mitte der Hose weg und kann ein Dreieck, das sich über das Bein spannt, nicht auflösen. |
| reiner Normalentest für INNEN | 4 | Fehltreffer überall, wo Teile dicht liegen (die nächste Fläche ist oft die falsche). |
| Urteil nur über parity | 5 | versagt beim hohlen Stiefelschaft (gerade Kreuzungszahl trotz Punkt in der Wand). |
| Diagnose über den nächsten Dreiecks-Schwerpunkt | 5 | zeigte Dreiecke 10 bis 20 mm neben dem Treffer; der Check misst an Ecken, Schwerpunkt und Kantenmitten, die Diagnose jetzt auch. |
| `iter_ecke=30` | 5 | Lauf 6 auf 15 rote Bilder: Mehr Durchläufe schieben Ecken über die Stützpunkte immer weiter (Spur: eine Saumecke wandert 15 cm nach außen) und an den Gürtel. |
| `bein_richtung_stand=1` allein | 5 | Drehung fast grün, aber Wind stark 28 rote Bilder ab Bild 0: An der Tasche liegen Ecken in Ruhe im Profil und werden jetzt anders hinausgeschoben. Nur zusammen mit `hand_blend` brauchbar. |
| `hand_blend=0.14` allein | 4, 5 | halbiert die roten Bilder, Wind stark bleibt rot. |
| Grenzen größer machen (Profile, Kapseln) | 3, 4 | erzeugt neue Durchstiche am Stiefel. |
| `bein_richtung_flach` 0,25 bis 1, `bein_luft` 0,009, beides zusammen | 5 | Lauf bleibt bei 2 bis 5 roten Bildern; der Treffer wandert nur zwischen Bild 36-38, 57 und 73 an der Handtasche hin und her, die Sprünge nehmen zu. Notbremse. |

## 7. Wann der Grafikdesigner gebraucht wird

- Wenn die Diagnose ein Dreieck zeigt, das schon in Ruhe über mehr als die halbe Beinbreite reicht (eine Kante länger als etwa
  8 cm am Bein) und die Ecken nicht auf eine Seite zu bringen sind: Das Netz braucht dort mehr Unterteilung.
- Wenn Hand, Manschette oder Rüschen in Ruhe näher als etwa 5 mm an der Hose liegen: Das ist ein Modellbestand, kein Fehler der Bewegung.
- Wenn ein Treffer schon in Ruhe da ist und nicht unter die Ruhe-Ausnahme fällt (`RUHE_AUSNAHME` in `mantel_lib.py`).
- Nicht für: Treffer, die erst in der Bewegung entstehen und deren Dreiecke in Ruhe frei liegen. Das ist Sache der Bewegung.

Die Leitung entscheidet; der Animationsdesigner meldet mit Beleg (DIAG-Zeilen, Trefferbild).
