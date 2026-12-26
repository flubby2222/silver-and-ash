# Hand an eine Waffe setzen (Ich-Sicht)

Anleitung aus den zwölf Runden von Issue #1064 (Axt mit Faust). Sie soll der nächsten Waffe (Keule, Peitsche, Pistole) ein bis zwei Runden statt zwölf kosten. Alle Zahlen sind gemessen oder aus dem Code gelesen (Stand 2026-12-10); wo etwas nur für die Axt gilt, steht es im letzten Abschnitt.

**Im Spiel seit #1541:** `FistGrip` ([FistGrip.cs](../../src/SilverAndAsh.Core/Presentation/FistGrip.cs)) zeichnet Faust (`melee_fist.glb`), den Ärmel und die Waffe darin; welchen Ärmel, nennt der Eintrag der Waffe in `WeaponPose` (Axt: der gerade `fist_sleeve.glb`, Keule und Peitsche: `club_hand.glb`); die Skripte dazu sind `tools/models/melee_fist.py` und `fist_sleeve.py`. Keule und Peitsche sitzen seit #1379 in derselben Faust; ihr Arm bleibt starr und schlägt als Ganzes aus der Schulter (`ArmSwing`, `ClubStrike`, `WhipStrike`). Eine weitere Waffe mit rundem Stiel entlang z braucht dafür dreierlei: im Eintrag der Waffe in `WeaponPose` die Dateien der Faust und `FistTurnDegrees` (Drehung um den Stiel), eine eigene Ruhehaltung und einen eigenen Schlag als Folge von `FistPose` (Vorbild `AxeStrike`) oder `ArmSwing`, und die Prüfungen aus `AxeInFistTests` für sie. Handgelenk und Unterarm folgen von selbst und halten an ihren Grenzen an.

## 1. Vorher klären (Checkliste für die Leitung)

Die Axt brauchte elf Runden, weil diese Fragen erst durch Ablehnungen beantwortet wurden. Vor dem Auftrag mit dem Menschen anhand eines Bildes klären:

1. **Woher kommt der Arm?** Ein Spielbild nennen (Commit-Stand vor dem Issue, nicht der heutige `main`). Runde 11 scheiterte, weil der heutige `main` als Arm-Vorbild galt; der Mensch meinte den Stand davor. Bild von `git worktree` auf dem alten Stand per Foto-Skript machen (siehe `docs/foto-skript.md`), dem Menschen zeigen, Antwort festhalten.
2. **Wohin zeigt der Arm?** In Kamera-Koordinaten benennen (x rechts, y oben, z nach vorn). Die Axt: Manschettenachse im Ruhestand (0, 0, 1) = geradeaus; Unterarm Richtung Schulter (-0,28, -0,87, -0,41) = nach links unten hinten.
3. **Wie steht die Waffe in der Faust?** Ein Satz wie „Stiel senkrecht wie ein Hammer, Kopf oben“, plus erlaubte Neigung in Grad. Ohne Satz bauen Sie das Falsche (Runde 11: 45 Grad gekippt, abgelehnt).
4. **Welche Hand?** Linke Hand = gespiegeltes Netz (`AXT_SPIEGEL=1`), nicht eine gedrehte rechte.
5. **Wo liegt der Daumen?** Seite des Griffs fest vorgeben (Standard `plus_z`, siehe unten), nicht von der Kamera ableiten lassen.
6. **Folgt die Hand dem Hieb?** Ja/nein. Bei der Axt: Faust und Axt sind eine starre Einheit an der Manschette; sie bewegt sich mit dem Ärmel (`halte = huelle_starr`).
7. **Was bleibt frei im Bild?** Bildmitte und Waffenkopf voll sichtbar.

## 2. Reihenfolge der Schritte

1. **Spielbild der heutigen Haltung holen** (Foto-Skript, Ruhe und ein Schwunggang) und den Alt-Stand, falls anderer Arm gemeint ist: `git show <commit>:src/SilverAndAsh.Core/Presentation/WeaponPose.cs`.
2. **Pose nachrechnen:** `design/proben/grafik/axt-faust-1064/axt_haltung.py` (Zeilenvektoren wie System.Numerics, `A @ B` = erst A, dann B). `pruefe_gegen_code(wurzel)` bricht ab, wenn die abgeschriebenen Konstanten vom Code abweichen. Für den Alt-Stand `griff(swing, wind)` allein nehmen (Ärmel = plain Blade, keine Biegung, keine Ruhedrehung).
3. **Achsen ausgeben und im Bericht nennen:** Manschettenachse und Unterarm in Kamera-Koordinaten (Beispielskript siehe Abschnitt 4, `richtung(G, ...)`).
4. **Faust bauen:** `axt_faust2.py` (Hand, Bruecke zur Manschette, Waffe in einer Datei). Aufruf aus dem Wurzelverzeichnis:
   `AXT_HALTUNG=alt blender --background --python design/proben/grafik/axt-faust-1064/axt_faust2.py -- final <ausgabeordner>`
5. **Bilder:** Ich-Sicht bei Schwung 0, 0,5, 1 und Rundum:
   `blender --background --python design/proben/grafik/axt-faust-1064/ansicht.py -- <ordner>/axt_faust_final.glb <ordner> ich --ich --swing 0.5` (analog `--rund`).
   Jedes Bild ansehen und gegen das Spielbild aus Schritt 1 legen; Abweichungen ehrlich benennen.
6. **Messen (Regel 30):** `blender --background --python design/proben/grafik/axt-faust-1064/messen.py -- <glb> <swing>` bei 0/0,5/1. Soll: „Axt mit Faust“ 0 Schnittpaare, „Gegenprobe Faust 40 mm ins Handgelenk geschoben“ größer 0 (Axt-Stand: 47). Ohne positive Gegenprobe ist die Messung wertlos.
7. **`haltung.json`** schreibt das Bauskript (Abschnitt 5) für den Einbau.
8. Beim Einbau: `tools/waffenhaltung_pruefen.py` an den `rest-*`-Fotos.

## 3. Achsen und Bezeichnungen

- **Kamera (Spiel):** x rechts, y oben, z nach vorn. Der Blickpunkt liegt im Ursprung; ein Punkt mit z = +0,19 liegt vor dem Auge, die Schulter mit z = -0,20 dahinter.
- **Datei-Achsen:** wie Spiel; Blender-Skripte wandeln mit `C = ((1,0,0),(0,0,-1),(0,1,0))` (Spiel y = Blender Z, Spiel z = Blender -Y). Die Ich-Kamera in Blender blickt entlang -Y (`rotation_euler = (90°, 0, 180°)`, 70° senkrecht, 854 x 480) und ist **gespiegelt wie das Spiel** (linkshändig).
- **Hand lokal** (`hand_bausteine.py`, Meter, Ursprung Handgelenkmitte): x zur Daumenseite, y zu den Fingern, z zur Handfläche. Das Netz ist in diesen Achsen eine rechte Hand; `spiegeln=True` liefert die linke.
- **Ärmel-Raum:** Mund der Manschette im Ursprung, Manschettenachse (0, 0, 1), Manschette reicht nach -z (Datei `club_hand.glb`: bis z = -0,17 in Dateimaß).
- **Maßstab:** Ärmel- und Axtdatei haben `S = 1,8` eingebacken; die Axt kommt zusätzlich mit `Scale 0,835`. In Skripten „Meter“ und „Dateimaß“ nicht mischen.
- **Rundum-Bilder** (`ansicht.py --rund`): die sechs Namen sind **Kamerastandorte** 1,2 m vom Griffpunkt entfernt, in Spielachsen: `vorn (0,0,1)` (Kamera steht vor der Waffe und blickt zum Spieler zurück), `seite (1,0,0)` (Kamera rechts, Blick nach links), `hinten (0,0,-1)` (Blick wie der Spieler, nach vorn), `oben (0,1,0.001)`, `schraeg_oben (0.6,0.7,0.8)`, `schraeg_unten (-0.6,-0.5,0.8)`. „Vorn“ ist also **nicht** die Vorderseite der Waffe; im Bild ist oben jeweils Spiel-y (bei `oben` fast senkrechte Draufsicht). Alle Bilder sind gespiegelt wie das Spiel. Der Zielpunkt kommt aus `axt_im_huellenraum` (Neustand); bei `huelle_starr` sitzt die Hand deshalb nicht immer in der Bildmitte.

### Stolpersteine

1. **Linke Hand spiegeln, nicht drehen.** Eine um 180° gedrehte rechte Hand hat den Daumen auf der falschen Seite (Runde 8 behob das mit `spiegeln=True`).
2. **Daumenseite fest vorgeben.** `AXT_DAUMEN_SEITE=plus_z` (Daumen auf der Außenseite +z des Griffs); aus der Kamera abgeleitet, sprang der Daumen zwischen Runden 9 und 10.
3. **Arm zuerst gegen ein Spielbild prüfen** (Abschnitt 1, Punkt 1).
4. **Der Stiel liegt nie im Ärmel** und die Kamera nie in Ärmel oder Hand (Regel 30, `messen.py`).
5. **Rotation aus zwei Vektorpaaren mit `np.linalg.solve(A, B)`**, nicht `A.T @ B`. Die Spalten sind nicht orthonormal; die Transponierte schert das Netz (die Brücke verschwand in der Seitenansicht).
6. **Hand starr:** Der Stiel steht 75° zur Handachse (`acos(0,259)`, aus dem Handbaustein). Wer die Waffe senkrecht will, kippt nicht die Hand, sondern wählt die Rollung um die Manschettenachse.
7. **Alt-Stand ≠ heutiger Stand:** Seit #1097 folgt der Ärmel Biegung und Ruhedrehung der Axt. `axt_haltung.huelle_nach_kamera` ist der neue Stand; für den Alt-Stand `griff`.

## 4. Stellschrauben und Werkzeuge

### Umgebungsvariablen von `axt_faust2.py` (Standardwert aus dem Code)

| Variable | Standard | Bedeutung |
|---|---|---|
| `AXT_HALTUNG` | leer | `alt`: Ärmel wie Stand 0c9440f1, Einheit starr in der Manschette, Handachse = Manschettenachse, Einheit um sie gedreht bis der Stiel senkrecht im Bild steht. Schreibt `halte = huelle_starr`. |
| `AXT_STIEL_DREH` | 0 | Drehung nur des Axtmodells um die Stielachse (Grad, Blender -Y = Datei-z); Hand, Brücke, Ärmel und Lage des Stiels bleiben. 0 = Runde 12; +30 (Runde 13): Schneide wandert im Ich-Bild nach rechts, das Blatt erscheint breiter, der Haken nach links; -30 dreht das Blatt nach links. Der Stiel ist rund, Wicklung und Ringe sehen gleich aus; bei großen Winkeln Kopf und Haken gegen die Finger prüfen. |
| `AXT_KNICK` | 0 | Knick (Grad) zwischen Handachse und Manschettenachse; nur Runde 11. 0 = kein Knick. |
| `AXT_KIPP_SEITE` | 1 | Vorzeichen der Kipprichtung bei `AXT_KNICK`. |
| `AXT_SPIEGEL` | 1 | 1 = echte linke Hand (gespiegeltes Netz). |
| `AXT_K` | 0,60 | Handgröße gegenüber der natürlichen Handschuhhand. |
| `AXT_STULPE` | 0,022 | Länge des Handschuhschafts (m). |
| `AXT_HOCH` | 0,012 | Handgelenk über dem Schaft (m); Handgelenk liegt bei z = `STULPE + HOCH` = 0,034. |
| `AXT_ARMROLL` | 180 | Rollung der Handfläche um die Unterarmachse (Grad). |
| `AXT_PG` | `0,0.065,0.05` | Stielpunkt in lokalen Handachsen (m). |
| `AXT_NEIGUNG` | 15 | Neigung des Stiels in der Handfläche (Grad). |
| `AXT_AXT_DREH` | 180 | Drehung der Axt um den Stiel (Grad); `AXT_KLINGE_DREH` (0) kommt dazu, `AXT_KLINGE` (1) wählt die Schneidenseite. |
| `AXT_VERSCHUB` | -0,005 | Verschiebung der Faust am Stiel (m). |
| `AXT_DAUMEN` | `stiel` | Daumenplaner: `stiel` (Standard, `daumen_stiel.py`), `kuppe`, `bogen` (ältere Versuche). |
| `AXT_DAUMEN_GLIEDER` | 2 | Glieder des Daumennetzes: 2 = ohne Endglied, Kuppe schließt am IP-Gelenk (Runde 14); 3 = Runde 13. Geplant wird weiter die Bahn mit drei Gliedern, nur das Netz kürzt (`hand_bausteine.daumen_netzkette`, `DAUMEN_GLIEDER`, `DAUMEN_R_KAPPE`). |
| `AXT_DAUMEN_SEITE` | `plus_z` | Seite des Griffs, auf der der Daumen greift. |
| `AXT_DAUMEN_UMFANG` | 130 | Zielumfang des Daumenbogens (mm). |
| `AXT_DAUMEN_AUF` | 0,017 | Abstand der Daumenkuppe vom Stiel (m). |
| `AXT_DAUMEN_LMAX` | 1,15 | größte Daumenlänge gegenüber der natürlichen. |
| `AXT_DAUMEN_KAM` | 0,01 | Gewicht der Kamera-Sichtbarkeit im Planer. |
| `AXT_DAUMEN_CMC` | 10 | größte Verschiebung des Sattelgelenks (mm). |
| `AXT_DAUMEN_VERSUCHE` / `_SEED` | 160 / 7 | Suche des Planers; Seed macht den Lauf wiederholbar. |
| `AXT_FREI` | 0,0004 | Mindestluft zwischen Faust und Stiel beim Schließen (m). |
| `AXT_DEBUG`, `AXT_LOKAL_JSON` | aus | Diagnose: Zusatzausgabe, Geometrie in Handachsen als JSON. |

Ohne gesetzte Variablen baut das Skript den Stand von Runde 10 (`halte = axt`).

### Skripte

- `design/proben/grafik/axt-faust-1064/axt_haltung.py` – Pose-Mathematik der Axt aus `WeaponPose.cs`; `python design/proben/grafik/axt-faust-1064/axt_haltung.py` druckt Griff, Stiel und Manschettenmund bei Schwung 0/0,5/1.
- `tools/models/hand_bausteine.py` – Handschuhhand, Fingerwinkel, Anlegen an einen Gegenstand.
- `tools/models/daumen_stiel.py` – Daumen um einen Stiel planen (`daumen_um_stiel`).
- `tools/models/gehalten_nah.py` – Nahansicht Hand-an-Gegenstand aus vier Richtungen (ursprünglich Pistole).
- `tools/models/durchdringung_pruefen.py` – Dreiecksdurchdringung zweier Teile eines Modells.
- `tools/models/achsen.py` – prüft, dass Stiel und Kopf einer Waffe ohne Hand auf einer Achse liegen (Regel 21).
- `tools/models/drehfilm.py` – Drehscheibenfilm eines Modells.
- `tools/waffenhaltung_pruefen.py` – Messwerte der Ruhehaltung an den `rest-*`-Fotos (nach dem Einbau).
- Probe-Skripte unter `design/proben/grafik/axt-faust-1064/`: `axt_faust2.py` (Bau), `ansicht.py` (Bilder), `messen.py` (Regel 30).

Beispiel Achsen im Kamerastand (Ruhe):

```python
G = axt_haltung.griff(0.0, 0.0)           # Ärmel-Datei -> Kamera (Alt-Stand)
c = axt_haltung.richtung(G, (0, 0, 1))    # Manschettenachse: (0, 0, 1) im Ruhestand
```

## 5. `haltung.json` und Einbau

Das Bauskript schreibt in den Ausgabeordner `haltung.json`. Bei `halte = huelle_starr` (Runde 12):

- `axt_im_aermel`: 4x4-Matrix, Zeilenvektoren, Dateimaß; Axt-Datei -> Ärmel-Datei.
- Ärmel in Kamera: `Blade(swing, windUp, tremble)` des Alt-Stands (`axt_haltung.griff`), **ohne** Biegung und Ruhedrehung.
- Axt in Kamera: `axt_im_aermel @ Ärmelmatrix` (starr, ohne eigene Biegung); die Axt-Datei hat den Maßstab 1,8 eingebacken, `Scale 0,835` steckt in der Matrix.
- Weitere Felder (`aermel_versatz`, `axt_dreh`) sind Reste der Runden 10/11 und werden bei `huelle_starr` nicht gebraucht.

Beim Einbau liest der Spielcode die Matrix und zeichnet Ärmel und Waffe mit ihr; die Spielregeln bleiben in `Core` unberührt (Darstellung in `SilverAndAsh.Game/Rendering`).

## 6. Was an die Axt gebunden ist (Verallgemeinerung)

Ehrlich, mit Aufwandsschätzung (Schätzungen, nicht gemessen):

- **Pose-Mathematik:** `axt_haltung.py` enthält Axt-Konstanten (`SCALE_AXT`, `BLADE_GRIP`, `BEND_PIVOT`, Ruhedrehungswerte). Für Keule/Peitsche: je Waffe ein Block Konstanten und eigene `*_nach_kamera`-Funktion; etwa eine halbe Stunde pro Waffe, wenn `pruefe_gegen_code` mitgezogen wird.
- **Name `AXT_*`:** irreführend, die Variablen sind handbezogen (`AXT_DAUMEN_*`, `AXT_K`) oder axtbezogen (`AXT_PG`, `AXT_NEIGUNG`). Nicht umbenannt (nur dokumentiert).
- **`axt_faust2.py`:** enthält Axtgeometrie (Stielgerade, Schneidenseite `AXT_KLINGE`, Griffpunkt `AXT_PG`). Eine Waffe mit gerader Achse (Keule) braucht nur andere Griffpunkte; eine Pistole (Griff schräg zum Lauf, Finger am Abzug) braucht einen neuen Faustplaner, denn der Daumenplaner geht von einer runden Stielfaust aus. Aufwand: Keule klein, Pistole eine eigene Aufgabe.
- **`messen.py`:** prüft nur `arm_cuff*`/`arm_forearm*` aus `club_hand.glb`; für Waffen mit eigenem Ärmel die Namen anpassen.
- **Rundum-Bezeichnungen** (`vorn`, `oben`…): meinen Spielachsen, nicht Waffenseiten (Abschnitt 3); nicht umbenannt.
- **Alt-/Neustand:** Wer den heutigen Ärmel will, braucht die `huelle_nach_kamera`-Funktionen; wer den alten will, `griff`. Der Unterschied muss in jedem Auftrag benannt sein (Abschnitt 1).
