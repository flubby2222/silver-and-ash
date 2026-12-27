# Werkzeuge für Figuren

Diese Werkzeuge sind beim Jäger der Key-Art entstanden (Issue #938) und für jede weitere Figur gedacht. Keines von ihnen kennt den Jäger. Namen, Maße und Pfade werden als Parameter übergeben.

Blender steht unter `D:/Program Files/Blender Foundation/Blender 5.3/blender.exe`. Unten heißt es kurz `blender`.

Achsen: Die Modelle stehen in Spielachsen bzw. glTF-Achsen. x zeigt nach rechts, y nach oben, z nach vorn, gemessen wird in Metern. Blender rechnet mit (x, -z, y).

## Überblick

| Werkzeug | Zweck | Aufruf |
|---|---|---|
| `figur_bausteine.py` | Python-Modul mit Bausteinen für Figuren: Haarsträhne als Band mit S-Welle und Locke, Scheitel-Streifen per Strahl, Gürtel mit Senke vorn und Schnalle, Kleidung unter dem Gürtel einschnüren, Faltenkanten, Finger um einen Griff, gerades Handgelenk | `import figur_bausteine as FB` (siehe unten) |
| `schloss/` | Bausteine und Entwürfe a bis g des Key-Art-Schlosses (g angenommen, die übrigen als Option); siehe `schloss/README.md` | `blender --background --python design/proben/grafik/schloss-key-art/schloss_render.py -- g export` |
| `../png_schlank.py` | Verkleinert PNGs verlustfrei (Alpha weglassen, wenn überall deckend; Palette bei höchstens 256 Farben; zlib 9), nur zlib und struct; vergleicht vorher und nachher Pixel für Pixel und bricht bei Abweichung ab | `python tools/png_schlank.py <datei-oder-ordner> [...]` |
| `sdf_netz.py` | Distanzfeld → geschlossenes Netz (Surface Nets). Für organische Grundformen wie Körper, Kopf und Stiefel, ohne Blender lauffähig | `verts, quads = mesh_sdf(fn, lo, hi, h)` |
| `durchdringung_pruefen.py` | Findet Dreiecke zweier Teile, die einander schneiden | `blender --background --python tools/models/durchdringung_pruefen.py -- figur.glb hair collar,coat` |
| `abstand_pruefen.py` | Prüft den kleinsten Abstand zweier Teile im Raum und in der Silhouette aus 16 Blickrichtungen | `blender --background --python tools/models/abstand_pruefen.py -- figur.glb pistol hat_brim --rand 0.01` |
| `figur_pruefen.ps1` | Führt alle Prüfungen einer Figur auf einmal aus, mit einer Liste von Teile-Paaren, und gibt eine Tabelle aus. Exit 0 bedeutet, dass alle Paare frei sind. `-Gehalten "hand_r:stock,barrel"` prüft eine Hand gegen ihren Gegenstand; erlaubt sind nur Schnitte in den Kontaktflächen aus `<modell>.kontakt.json` | siehe *Ablauf*, Schritt 4 |
| `gehalten_nah.py` | Rendert Hand und gehaltenen Gegenstand allein aus Richtungen des Griffs (vorn, außen, hinten, innen, oben; `--richtungen`), Bildmitte verschiebbar (`--versatz s,u,v`), optional alt über neu | `blender --background --python tools/models/gehalten_nah.py -- figur.glb hand.png --rahmen figur.kontakt.json --vergleich alt.glb`; Daumen nah: `--richtungen innen,oben --teile hand_r,stock,fittings,cock,trigger --ausschnitt 0.16` |
| `dreiecke_zaehlen.py` | Zählt die Dreiecke je Teil und je Gruppe nach dem Namensanfang | `blender --background --python tools/models/dreiecke_zaehlen.py -- figur.glb hair hand` |
| `../rundum-blatt.py` | Rendert ein Rundum-Blatt aus 8 Richtungen. Es kann auch eigene Ansichten zeigen, eine Körperstelle aus der Nähe (`--ziel`, `--ausschnitt`, `--tiefe`) und alt neben neu (`--vergleich alt.glb`, mehrere Varianten mit Komma getrennt je eine Zeile, Runde 22). `--ohne coat_,pelerine` blendet Teile nach Namensanfang aus (Hose ohne Mantel) | siehe Docstring im Skript |
| `textur_bausteine.py` | Python-Modul für Texturatlanten (Runde 16): UVs aller Teile in einen Atlas packen, Kopf als Kugelabwicklung, Oberflächenpunkte je Texel backen, Pinsel (Rauschen, Streifen, Verläufe, Abstand zu Nähten), gebackene Schattierung (Runde 17: Ambient Occlusion, Schlagschatten, Lichtkanten in Palettenstufen), Farben auf Palettenreihen runden, Ausbluten, Speichern, UV-Layout als Bild | `import textur_bausteine as TB` (siehe unten) |
| `ausruestung_bausteine.py` | Python-Modul für Ausrüstung auf einer Figur (Runde 18): Punkte per Strahl auf die Oberfläche legen und Lücken überbrücken, Riemen und Bandeliere als flaches Band (offen oder als Ring), Überwurf mit Saumkante (Pelerine, Umhang), Riemen mit `band_anlegen` per Strahl straff auf die Oberfläche legen (Runde 20), Bandmittellinie glätten (`ausreisser_glaetten`) und Band dreiecksgenau aus mehreren Körpern schieben (`band_frei_dreiecke`, Runde 21), Beutel mit Klappe, Strang mit beliebigem Querschnitt, Dolch mit Scheide, Beschlägen, Parierstange und Lederschlaufen (`schlaufe_um` auch für andere Stäbe), Objekt aus Netz mit nach außen gerichteten Normalen | `import ausruestung_bausteine as AB`, Beispiel: `design/proben/grafik/jaeger-key-art/runde-18/jaeger18.py` |
| `hand_bausteine.py` | Python-Modul für eine anatomische Low-Poly-Hand im Handschuh mit Stulpe (Runde 20): Mittelhand mit Daumenballen, drei Glieder je Finger, Daumen am Sattelgelenk; benannte Haltungen (`haltung("offen"|"haengend"|"faust"|"pistole"|"pistole_abzug"|"klinge")`), Netz in zwei Stufen (`netz(h, "key")` etwa 490 Dreiecke, `"spiel"` etwa 280), `rahmen` legt die Hand in die Welt, `anlegen` schließt Finger bis auf eine kleine Luft an einen Griff, `daumen_zielen` und `finger_zielen` suchen Gelenkwinkel zu Zielpunkten ohne Durchdringung, `abstand_aus_objekten` baut die Abstandsfunktion des Griffs. Seit Runde 21 Standard am Griff: `daumen_ruhig` (Daumen als ruhige Linie über `daumen_bahn`, Knick höchstens `DAUMEN_RUHIG["knick"]`), `finger_flach` (gestreckter Zeigefinger neben dem Abzugsbügel), `schwimmhaut_frei` (schiebt die Schwimmhaut aus dem Griff), `knoechel_punkte`/`knoechel_licht` (helle Knöchelkanten für die gebackene Schattierung). Ohne Blender lauffähig bis auf `abstand_aus_objekten` | `import hand_bausteine as HB`, Beispiele: `design/proben/grafik/jaeger-key-art/runde-21/jaeger21.py` (`haende21`), `runde-21/hand_blatt.py` (alle Haltungen) |
| `schlauchhand.py` | Python-Modul für Hände aus geschlossenen Schläuchen (#1411): `pistolenhand` legt die Finger auf Bahnen um den Griff der Reiterpistole, `haengende_hand` baut die entspannte Hand. `freischieben` hält Abstand zu Gegenständen, `entschneiden` löst danach die restlichen Schnitte Dreieck gegen Dreieck (beide Diagonalen der Vierecke, weil der Export eine andere wählen kann) | `import schlauchhand as SH` (Aufruf in Blender); Beispiel: `design/proben/grafik/jaeger-1411/jaeger_1411.py`, `tausche_haende` |
| `kleidung_bausteine.py` | Python-Modul für Kleidung (Runde 22): `hose_mit_schritt` baut Becken und beide Beine als ein geschlossenes Netz mit Schrittpunkt unter der Hüfte (Beine trennen sich sichtbar), Reithosen-Weite außen, Sitz, Zugfalten zur Innenseite und Stoffstau über einem Stiefelrand; liefert je Ecke das Teil (Becken/Bein) und die Achsen für die Bemalung. Reines numpy | `import kleidung_bausteine as KB`, Beispiel: `design/proben/grafik/jaeger-key-art/runde-22/jaeger22.py` (`build_legs22`) |
| `stiefel_bausteine.py` | Python-Modul für Schaftstiefel (Runde 22): Fuß mit Zehen- und Fersenkappe, eigene Sohle mit Rahmen und Absatzkante, Schaft mit Knöchelfalten, Rand als Stulpe (`variante="A"`) oder Rollrand mit zwei Schaftriemen (`"B"`) oder hohem Rand mit Knieriemen (`"C"`); Riemen mit Schnalle straff um den fertigen Schaft gelegt. Liefert Netz, Materialien (Leder, Sohle, Stulpe, Riemen, Eisen) und Rand, Fuß- und Schaftrahmen für Bemalung und Hose | `import stiefel_bausteine as SB`, Beispiel: `runde-22/jaeger22.py` (`build_boots22`) |
| `schulter_bausteine.py` | Python-Modul für den Übergang Arm–Schulter–Rumpf (Runde 23): `aermel` baut einen Ärmel, der in einem Armloch auf dem Rumpf ansetzt (Ellipse per Strahl auf die Rumpfoberfläche gelegt), mit Ärmelnaht als kleinem Grat, gerundeter Schulterkugel ohne Knick (`wolbung`, `delta`), Andeutung des Deltamuskels und je Arm eigener Spannung: `spannung=1` (gehobener Arm) spannt den Stoff über der Schulter und staucht ihn in Rippen in der Achsel, `0` (hängender Arm) lässt ihn ruhig fallen. `rumpf_falten` liefert Zugfalten von der Achsel zu Brust und Rücken, `schulter_malen` die gebackene Schattierung dazu (Verdeckung in der Achsel, dunkle Naht mit Lichtgrat, Lichtkante oben auf der Schulter, Faltenstriche nur im großen Atlas). Reines numpy | `import schulter_bausteine as SCH`, Beispiel: `design/proben/grafik/jaeger-key-art/runde-23/jaeger23.py` (`build_arms23`, `schattierung23`) |
| `gesicht_bausteine.py` | Python-Modul für ein Gesicht mit Form statt Aufdruck (Runde 24): `kopf_zeilen(rows, stil)` baut die Kopfringe dichter (21 Ringe, vorn Spalten an Augenmitte, Nasenflanke und Jochbein) und verschiebt sie entlang der Normale: Brauenwulst, Augenhöhlen, Jochbeine, eingefallene Wangen, Nasenrücken als Keil mit Flügeln, Lippen, Kinn, Kieferwinkel. `grundform` ersetzt die unteren Zeilen der Grundform (schmaler, weniger kastig). Stile in `STILE`: `hager` (kantig, Standard) und `weich` (älter, Tränensäcke, tiefe Falten). `scharfe_kanten` setzt harte Kanten nur vorn, `bemalen` liefert Reihe und Stufe je Texel: Lichtkanten auf Nasenrücken, Jochbein und Brauen, halbe Höhlenverdeckung, Mund als Flächen, Bartschatten als Fläche ohne Körnung, Augen ohne Weiß mit Glanzpunkt (128: dunkler Schlitz). Seit Runde 25 `bemalen(..., augen="etwas"|"mehr", ruhig=True)`: Augapfel in gebrochenem Weiß (Knochen 6 oder 7) mit Lidschatten nur am oberen Rand, kleine Iris mit Pupille (128: Schlitz, außen Knochen 6); `ruhig` legt die Schatten um Nase und Mund als zusammenhängende Flächen (Bogen unter der Nase, Bart mit gekrümmter Oberkante). Vorgabe bleibt `augen="dunkel"`, `ruhig=False` (Runde 24). Reines numpy bis auf `scharfe_kanten` | `import gesicht_bausteine as GB`, Beispiel: `design/proben/grafik/jaeger-key-art/runde-24/jaeger24.py` (`build_head24`, `kopf24`; `JAEGER_GESICHT_FORM=alt` gibt den Kopf von Runde 23); helle Augen: `runde-25/jaeger25.py` |
| `hals_bausteine.py` | Python-Modul für den Übergang von Kopf zu Hals (#1411), baut auf `gesicht_bausteine.py` auf: Kieferlinie vom Kinn über den Kieferwinkel zum Ohr, fast waagerechte Kinnunterseite, schmaler Hals, dazu Bemalung in Hautstufen (`hals_malen`), Halsbinde (`halsbinde`, rundum geschlossen) und Knoten (`halsknoten`). Das Gesicht ab dem Mundwinkel bleibt Punkt für Punkt gleich | `import hals_bausteine as HAB`, siehe `design/proben/grafik/jaeger-1411/jaeger_1411.py` |
| `spielbild.py` | Zeigt ein oder mehrere `.glb` unter Spielbedingungen, ohne das Spiel zu starten: Steingang, Laterne, Nebel, Bayer-Körnung, 854 × 480, dazu der Kneif-Test (auf 1/8 verkleinert und zurück). Mehrere Modelle geben je eine Zeile mit gleicher Kamera | `blender --background --python tools/models/spielbild.py -- <aus.png> alt.glb neu.glb --abstand 2,4,10 --kneif 8` |
| `drehfilm.py` | Drehfilm eines GLB-Modells (Runde 23): die Figur dreht sich einmal auf einer Drehscheibe, Licht und Kamera (Brusthöhe, Hochformat) stehen fest. `--licht studio` (wie die Rundum-Blätter), `himmelrot` (Gegenlicht-Probe vor hellem rotem Himmel, mit `--winkel 180,135,90,0` für Standbilder nach Drehwinkel), `blutmond` (Key-Art: blutrotes Gegenlicht hinten oben, schwaches kühles Fülllicht, Nachthimmel, leichter Nebel), `dunkel` (Waffen-Proben: einheitlich dunkler Hintergrund ohne Boden, gedaempftes Licht; mit `--mittig` dreht sich das Modell um die Mitte seiner Huellbox, damit der Lauf nicht aus dem Bild schwenkt), `fackel` (Spiel: warmes flackerndes Punktlicht tief an der Seite, Nebelfarbe der Palette). `--format mp4` über Blenders eingebautes FFmpeg (H.264), `--format gif` kodiert das Skript selbst (Median-Schnitt-Palette, LZW, nur numpy und Standardbibliothek). `--standbild 1,61` rendert nur Einzelbilder zum Prüfen. Seit Runde 24 Nahaufnahme mit `--ziel x,y,z` (glTF-Achsen) und `--ausschnitt` (sichtbare Bildhöhe in m), Kamera leicht von unten | `blender --background --python tools/models/drehfilm.py -- figur.glb filme/drehung_blutmond --licht blutmond --sekunden 6 --format mp4` |
| `mantel_lib.py`, `mantel_pruefen.py`, `mantel_film.py`, `mantel_kodieren.py`, `mantel_raster.py` | Flexibler Mantelsaum (Issue #1074): Verlet-Bahnen mit Kapsel- und Beinprofil-Grenzen, Prüfer (0 Durchstiche je Tick, `--ohne-grenzen` als Gegenprobe, `--nur-form`/`--nur-symmetrie` prüfen immer die Datei unverändert (`--symmetrie` wird dafür auf `alt` gesetzt), `--szenarien`, `--param`), Film aus dem Modell (vorn/hinten/links/rechts, `--symmetrie alt|rechts`), Symmetrie-Prüfung in Ruhe (`--nur-symmetrie`), Raster (Stärke x Ansicht) und ffmpeg-Verpackung zu MP4, GIF und Bildstreifen | `blender --background --python tools/models/mantel_pruefen.py -- assets/models/hunter.glb --szenarien lauf,drehung` |
| `mantel_gegenprobe.py` | Gegenprobe und Zweitmessung zum Durchdringungs-Check (Issue #1074): prüft eine Mantelbewegung eines alten Bibliotheksstands mit wählbarem Stand des Checks und gegenprüft jeden INNEN-Treffer mit Parität und Beinprofil (Urteil ECHT, FEHLALARM, UNKLAR) | `blender --background --python tools/models/mantel_gegenprobe.py -- hunter.glb --lib <mantel_lib.py> --check <durchdringung_check.py> --szenarien lauf --zweitmessung` (Optionen siehe Kopf des Skripts) |
| `mantel_diagnose.py` | Misst, welche Stufe der Mantelrechnung (roh, Kapsel, fein, Nachschliff) einen Durchstich ins Bein legt; je Ecke Profilabstand, Winkel und Verschiebung gegen die Stufe davor | `blender --background --python tools/models/mantel_diagnose.py -- ...` (Optionen siehe Kopf des Skripts) |
| `mantel_vergleich.py` | Vergleicht Mantelfolgen aus dem Cache: größter Sprung einer Ecke von Tick zu Tick und Abstand zu einer Bezugsfolge (0,0 mm = gleiches Bild); reines Python mit numpy, kein Blender | `python tools/models/mantel_vergleich.py <folge.npy> [--bezug <alte_folge.npy>] [--top 5] [--ticks 60]` |
| `mantel_spiegeln.py` | Schreibt `coat_l` als exaktes Spiegelbild von `coat_r` (oder umgekehrt) in eine GLB-Kopie (Issue #1134): Ecken und Normalen x → −x, UV von der Quelle, Dreiecks-Umlauf vertauscht, Quelle bleibt unverändert. `--pruefen` prüft ein Modell auf Spiegelgleichheit (Exit 1 sonst), `--verschiebe` verschiebt das Ziel absichtlich (Gegenprobe). Reines Python | `python tools/models/mantel_spiegeln.py assets/models/hunter.glb aus.glb [--quelle coat_r --ziel coat_l]` |
| `mantel_ausweichen.py` | Läßt eine (gespiegelte) Mantelhälfte örtlich nach außen ausweichen, wo sie in Ruhelage im Bein oder Stiefel steckt (Issue #1134): Rechnung je Knoten (Ecken am selben Ort verschweißt, Nähte bleiben zu); Parameter `--abstand`, `--radius`, `--glaetten`, `--bis-y`, `--lauf`; Hose und Stiefel bleiben unverändert; druckt größte und mittlere Abweichung. Aufruf: `blender --background --python tools/models/mantel_ausweichen.py -- ein.glb aus.glb`. Die Ausgangsform prüft `mantel_pruefen.py --nur-form` und die Nähte (Gegenprobe: das reine Spiegelbild ist rot). |
| `mantel_bitvergleich.py` | Bitgleich-Gegenprobe der Mantel-Rechnung zweier `mantel_lib`-Fassungen (main und Branch), je Szenario per md5; `--symmetrie rechts\|links`, `--szenarien` zum Verteilen auf mehrere Prozesse (Laufzeit je Szenario etwa 5 Minuten) | siehe Kopf des Skripts |
| `schatten_verlauf.py` | Schattenstärke mit Höhenverlauf für bewegliche Stoffteile (`Staerke(oben, unten, auslauf)`, `faktor`, `mischen`, aus Umgebung lesbar): gebackene Schattierung oben schwächer, nach unten auslaufend (Mantelschöße, Issue #1074) | `MANTEL_SCHATTEN_OBEN=0.15 JAEGER_AUFL=128 blender --background --python design/proben/grafik/jaeger-key-art/runde-27-mantel-schatten/jaeger27_mantel_schatten.py` |
| `durchdringung_check.py` | **Harter Durchdringungs-Check für bewegte Teile** (Issue #1074, Runde 3): prüft Mantel, Umhang, Haare, Riemen oder jedes nach dem Bau bewegte Netz Bild für Bild gegen die **echten Netze** aller übrigen Teile (nicht gegen Ersatzkörper): Dreiecks-Überlappung, Eckpunkt im Inneren (Stiefelrand, Manschette), Abstand unter Toleranz. Exit-Code 1 bei Treffer, Teil/Bild/Ort in der Ausgabe, Trefferbild je Teilepaar (`--bild`). Aus Python `pruefe(...)`; allein `blender --background --python tools/models/durchdringung_check.py -- <glb> <bewegung.npz> --bewegt a,b [--gegen] [--ausser] [--ruhe-ausnahme] [--ausnahme-ab-y] [--toleranz] [--jeden] [--bild]`. `mantel_film.py` und `mantel_pruefen.py` rufen ihn ohne Zutun auf (Abschalten nur mit `--ohne-durchdringungs-check`, im Bericht nennen); neue Bewegungs-Werkzeuge müssen das auch tun. |
| `haltung_bausteine.py` | Haltungen des Waffenarms (Runde 26): `HALTUNGEN` mit `erhoben` (unverändert) und `gesenkt` (Pistole am Oberschenkel); `anwenden(J11, spannung, name)` setzt Handgelenk, Zielrichtung, Ellbogen-Pol und Ärmelspannung. Beispiel: `runde-26/jaeger26.py` | `import haltung_bausteine as HB` |
| `bauteil_kit.py`, `gewoelbe_bausteine.py` | Bauteile für Räume im 1/16-m-Raster (Issue #1401): Formen, die sich gegenseitig tragen (Gewölbe, Säulen, Emporen, Treppen, Geländer), dazu gemeinsamer Atlas und gebackene Schattierung. Farbfassungen über `kit.HOLZ[0]` und `kit.EISEN[0]`. Probestück, nichts davon im Spiel | `blender -b -t 2 --python design/proben/grafik/gewoelbe-paket3-1401/modelle_bauen.py -- [Namen]` |
| `anschluss_pruefen.py` | Prüft eine Aufstellung aus einzelnen Bauteilen an den fertigen GLB: Auflager, Tragweg bis zum Boden, Standfläche von Pfosten, Durchdringung, Flimmern, Laufwege, Anschluss von Treppe an Ebene; `--gegenprobe` verschiebt Teile und erwartet Fehler; `~<szene>:<Modellanfang>` misst die lichte Höhe darunter. Exit 1 bei Fehler | `blender -b -t 2 --python-exit-code 1 --python tools/models/anschluss_pruefen.py -- <szenen.py> <modellordner> <szene>` |
| `glb_vergleichen.py` | Vergleicht zwei GLB geometrisch (Binärteil Byte für Byte, JSON ohne Bildnamen); belegt, dass eine neue Option die Vorgabe nicht ändert. Ohne Blender | `python tools/models/glb_vergleichen.py a.glb b.glb` |
| `textur_pruefen.py` | Prüft ein Textur-PNG ohne Blender: Größe, Farbzahl, jede Farbe in `assets/palette/hauptpalette.json` (bei Waffen: nur in `waffenpalette.json`) oder in einer gemeldeten Extra-Liste. Exit 1 bei Verstoß. Zusatzreihen (vom Menschen angenommen, noch nicht in der JSON, z. B. Haarbraun) zählen als Palette; mit `--waffe` gilt nur die Waffenpalette (Art Bible, Farben, Regel 10), mit `--karte` (Kartenbild einer Waffe) dazu der Umriss (150, 153, 158), durchsichtige Punkte zählen nicht | `python tools/models/textur_pruefen.py atlas.png --groesse 128 --max-farben 32 --extra "58,36,40;98,64,60"` |
| `bestand.py` | Prüft alle Modelle unter `assets/models/` gegen die messbaren Punkte der Prüflisten (Dreiecke, Textur, Farben, fremde Farben – Waffen und ihre Beute gegen die Waffenpalette –, geschlossen, HERKUNFT) und gibt eine Markdown-Tabelle aus; Richtwerte, Exit 0; ohne Blender | `python tools/models/bestand.py --out docs/qualitaet/modelle-<datum>.md` |
| `texeldichte.py` | Misst Pixel je Meter je Modell (flächengewichtet: P10, Median, P90, höchster Wert, Anteil einfarbig, Belegung) für die Art Bible Regel 36; `--teile` je Knoten, `--massstab name=faktor` für vergrößert gezeichnete Modelle, `--selbsttest` mit Fällen bekannter Antwort; ohne Blender | `python tools/models/texeldichte.py assets/models/chest.glb --teile` |
| `kartenbild.py`, `kartenbild_blatt.py` | Kartenbilder (Issue #1345): Front-, Seiten- oder Draufsicht eines Stücks aus seinem GLB für das Bildfenster der Gegenstandskarte (126 x 44), harte Pixel, nur Palettenfarben, ein Pixel Umriss, durchsichtiger Grund. Tabelle `TABELLE` im Skript (Modell, Ansicht, Drehung, Ausschnitt), `--faktor 2` für den x2-Atlas; das Blatt montiert heutiges HUD-Zeichen, neues Bild und die Karte aus einem Foto | `blender --background --python tools/models/kartenbild.py -- --out <ordner>`, dann `python tools/models/kartenbild_blatt.py --bilder <ordner> --foto <equipment-rifle-screen.png> --out blatt.png` |
| `gegenstaende.py` bis `gegenstaende6.py`, `gegenstaende_bauen.sh`, `gegenstandsblatt.py`, `silhouetten.py`, `herz_blatt.py` | Modelle der Gegenstaende ohne Vorlage (Issue #1345 Teil 2): Erzeuger je `ItemKind` (Stiefel, Flasche, Rosenkranz, Holster, ...) mit gebackener Schattierung; das Blatt zeigt Modell schraeg, Kartenbild in der Karte und heutiges HUD-Zeichen | `blender --background --python tools/models/gegenstaende.py -- <ordner> [Name...]`, alle acht Gegenstände mit Kartenbildern in einem Lauf: `BLENDER=<blender> tools/models/gegenstaende_bauen.sh <ordner>`; sonst `kartenbild.py --modelle <ordner>/modelle` und `python tools/models/gegenstandsblatt.py --bilder ... --gross ... --foto ... --stuecke Name:icon_teil:stufe,...` |
| `psx.py`, `achsen.py` | Ältere Werkzeuge für Waffen und Requisiten: PS1-Look, gerade Achsen | Docstring im jeweiligen Skript |
| `check_closed.py` | Prüft, ob jedes Netz rundum geschlossen ist (Art Bible, Regel 21): einzelne `.glb`, alle `.glb` eines Ordners (ohne Unterordner) oder ohne Angabe `assets/models/`. Exit 1 bei offener Kante, 2 bei einem Ordner ohne `.glb`; ohne Blender | `python tools/models/check_closed.py <ordner-oder-datei> [...]` |
| `../blender-start.py` | Startet Blender ohne Fenster, mit niedrigem Vorrang, TEMP/TMP im genannten Ordner; reicht den Rückgabewert durch, ein Python-Fehler im Skript ergibt 1 (Blender allein endet dann mit 0). Pfade mit Leerzeichen gehen | `python tools/blender-start.py --temp tmp/t <skript.py> [--threads 2] [--blend datei.blend] [-- Argumente]` |
| `../zwei-lauf-vergleich.py` | Führt einen Erzeuger (Modell, Textur, Klang) zweimal aus und vergleicht die SHA-256 aller Ausgabedateien; Exit 0 bitgleich, 1 Unterschied, 2 nichts verglichen (Lauf gescheitert oder ohne Ausgabe). `--arbeit` mit `'{aus}'` (in PowerShell nur mit Anführungszeichen) für Erzeuger mit Ausgabeordner, `--ausgabe` für festes Ziel, `--ohne "*.blend"` nimmt Dateien aus (gerenderte PNGs tragen Datum und Renderzeit) | `python tools/zwei-lauf-vergleich.py --arbeit tmp/zl -- python tools/blender-start.py --temp tmp/t tools/models/gegenstaende.py -- '{aus}'` |

## figur_bausteine.py einbinden

Blender findet Module aus `tools/` nicht von selbst. Das Erzeuger-Skript hängt den Ordner deshalb selbst an den Suchpfad:

```python
import os, sys
sys.path.insert(0, os.path.join(REPO, "tools", "models"))
import figur_bausteine as FB

# Haarsträhne: Mittellinie P (n x 3) wellen, Spitze nach außen drehen, als Band ins Netz schreiben
aussen, quer = FB.richtungen(phi_grad)
P = FB.welle_mit_locke(P, aussen, quer, amp=1.0, phase=0.3, eindrehen=+1)
FB.band_entlang(netz, P, aussen, breite=0.012, verdrehung=1)          # Rautenquerschnitt, runde Spitze

# Flaches Haarband (Runde 15): Linsenquerschnitt mit Woelbung, Ende in 1-3 Zacken, zur Seite `hoch` gekippt (Dachziegel).
# Liefert je Flaeche die Lage entlang des Bandes (0 = Wurzel, 1 = Spitze), z. B. fuer einen dunkleren Ansatz als 2. Material.
lage = FB.band_flach(netz, P, aussen, breite=0.018, neigung=0.24, hoch=quer, zacken=3)

# Gürtel um eine beliebige Körperform: radius(th, y) liefert den Körperradius
ringe = FB.guertel_ringe(28, y_mitte=1.07, halbe_hoehe=0.023, senke=0.016, radius=koerper_r, abstand=0.025)
netz.grid([[tuple(q) for q in r] for r in ringe], wrap=True)
FB.schnalle_rahmen(schnallen_netz, ringe, guertel_dicke=0.006)

# Mantel unter dem Gürtel einschnüren, dann Faltenkanten aufwerfen
P = FB.radial_ziehen(P, gewicht, lambda th, y: koerper_r(th, y) + 0.018)
P = FB.radial_heraus(P, 0.022 * FB.faltenkanten(th, (1.05, 1.75, 2.45)))
```

`netz` ist `FB.Netz()` oder ein gleich gebautes Objekt mit `add`, `grid`, `v` und `f`, etwa `M` aus den Jäger-Skripten. In Blender-Objekte und GLB wandelt das Erzeuger-Skript selbst um.

## textur_bausteine.py einbinden

Gleicher Suchpfad wie oben, Aufruf innerhalb von Blender. Ein vollständiges Beispiel ist `design/proben/grafik/jaeger-key-art/runde-16/jaeger16.py` (Funktionen `uvs`, `malen`, `export16`).

```python
import textur_bausteine as TB

# 1) UVs: jedes Teil per Material getrennt abwickeln (Materialgrenzen werden Inselkanten), zu kleine oder schmale Inseln
#    auf einen Punkt der naechsten grossen Flaeche einklappen, dann alles gemeinsam packen (nur 90-Grad-Drehungen, damit
#    die Pixel nicht schraeg stehen). gewichte vergroessert Teile, die mehr Texel brauchen; eigene ersetzt die Abwicklung.
anteil = TB.uv_atlas(objs, gewichte={"head": 2.6, "hand_l": 1.35}, rand=0.008,
                     eigene={"head": lambda ob: TB.kugel_uv(ob, mitte, blick, vorn=0.65, band=(y_kinn, y_stirn, 0.35))})
#    kugel_uv: Kugelabwicklung um mitte; vorn > 0 dehnt die Blickrichtung (mehr Texel fuers Gesicht),
#    band staucht alles ausserhalb des Gesichtsbandes um den Faktor.  anteil[name] = Flaechenanteil am Atlas.

# 2) Backen: je Texel der 3D-Punkt, die Normale und das Teil (Dreiecke unter einem Texel schreiben ihren Schwerpunkt)
daten = TB.backen(objs, 128)          # Felder obj (-1 = leer), flaeche, P, N je Texel; px[obj] = Meter je Texel
P, belegt = daten["P"][maske], daten["obj"] >= 0

# 3) Malen mit den Pinseln, alles in Metern auf der Oberflaeche, nicht in Pixeln:
n = TB.rauschen3(P, frequenz=1 / 0.02, seed=3, oktaven=2)        # Stoffkoernung, Staub, Holzmaserung (gestreckt)
s = TB.streifen(TB.ring_winkel(P, mitte, achse) * r, periode=0.01, breite=0.002)   # Strähnen, Falten, Lochreihe
d = TB.abstand_zu_kanten(P, TB.kanten(ob))                       # Abstand zur Naht: Steppnaht bei d ~ 3 mm
t = TB.verlauf(lage, 0.0, 0.25)                                  # weicher Verlauf, z. B. Haaransatz dunkel -> hell
stufe = TB.stufe_waehlen(v, erlaubt_stufen)                     # gemalter Wert -> erlaubte Stufe, ohne Dithering
rgb = TB.reihe_quantisieren(farben_n_x_3, erlaubte_farben)       # letzte Sicherung: jede Farbe auf eine erlaubte runden

# 3b) Schattierung (Runde 17): je Ecke backen, ueber backen(werte=) auf die Texel verteilen, in Palettenstufen anwenden.
ao = TB.ao_ecken(objs, strahlen=40, weite=0.14)                  # {name: 0..1}, Verdunkelung in Ecken und Spalten
kr = TB.schlagschatten_ecken(objs, hut_objs, richtung=(0, -0.35, 1), weite=0.35, nur={"head"})   # z. B. Krempe aufs Gesicht
daten = TB.backen(objs, 128, werte={o.name: np.stack([ao[o.name], kr[o.name]], 1) for o in objs})  # daten["werte"]: res x res x 2
licht = TB.verlauf(N[:, 1], 0.45, 0.85)                          # Lichtkanten an nach oben gewandten Flaechen
v = TB.schattieren(v, verdunkelung, licht, tief=2.0, hell=1.1)  # in Stufen der Reihe; schwelle=0.12 laesst offene Flaechen
#    unberuehrt, damit sich gemalter Schatten und echtes Licht nicht doppelt verdunkeln. Beispiel: runde-17/jaeger17.py.

# 4) Ausbluten (leere Texel am Inselrand mit dem Nachbarn füllen, damit Kanten keine Fremdfarbe ziehen), speichern, ans Material haengen, UV-Layout zeichnen
rgb = TB.ausbluten(rgb, belegt, schritte=4)
bild = TB.bild_speichern(rgb, "atlas.png"); TB.material_setzen(objs, TB.atlas_material("figur", bild))
layout = TB.uv_layout_zeichnen(objs, rgb, skala=8); TB.bild_speichern(layout, "uv_layout.png", "uv_layout")
```

Was die Auflösung trägt: Bei 128 × 128 hat eine Figur von 1,8 m etwa 3–4 cm je Texel am Körper. Nähte, Knöpfe und Körnung gehen darin unter und erscheinen nur in der hoch aufgelösten Fassung; die Spielfassung bekommt Flächen und höchstens 1 Texel breite Kanten. Prüfe beide Atlanten danach mit `textur_pruefen.py`.

## Ablauf für eine neue Figur

1. **Form.** Rumpf, Kopf und Gliedmaßen entstehen als Distanzfeld mit `sdf_netz.py`. Sind sie schon fertig, kommen sie aus einem Ring-Gitter.
2. **Kleidung und Teile.** Sie entstehen als Gitter um die Form, mit Bausteinen aus `figur_bausteine.py`. Jedes Teil wird ein eigenes Objekt mit sprechendem Namen, zum Beispiel `belt`, `coat_l` oder `hair_locks`. Die Prüfungen wählen Teile über diese Namen aus.
3. **Schichten planen.** Lege fest, wie weit jede Schicht von der Körperoberfläche entfernt liegt. Beim Jäger an der Taille sind das: Weste 0,007, Mantel 0,018 und Gürtel 0,025 m. Schreib diese Werte als Konstanten ins Skript. Eine Durchdringung entsteht fast immer dort, wo zwei Schichten denselben Abstand bekommen.
4. **Prüfen.** Prüfe nach jedem Bau, mit einem eigenen Paar für jede Stelle, die sich berühren könnte:
   ```
   powershell -NoProfile -ExecutionPolicy Bypass -File tools/models/figur_pruefen.ps1 -Modell figur.glb `
     -Durchdringung "hair:collar,body,coat;body:coat,belt;belt:coat,buckle;hand_r:sleeve,cuff" `
     -Abstand "pistol,barrel:hat_brim"
   ```
   `-ExecutionPolicy Bypass` ist nötig, weil Windows fremde `.ps1` sonst sperrt. Die Hooks des Projekts rufen ihre Skripte genauso auf.
   Eine Hand am Griff kommt nicht in `-Durchdringung`, sondern in `-Gehalten "hand_r:stock,barrel,fittings,cock"`. Der Erzeuger schreibt dazu `<modell>.kontakt.json`: Kugeln `[x, y, z, r]` (Blender-Weltachsen) um die Ecken der Innenfläche, die den Griff berühren dürfen, und den Griff-Rahmen für `gehalten_nah.py`. Jeder Schnitt außerhalb dieser Kugeln ist eine Durchdringung, auch ohne Datei. Baue die Hand so, dass jede Röhre mit Radius plus Luft außerhalb eines Griffquaders liegt, mit einem eigenen Punkt je Griffkante; eine Sehne zwischen zwei Fingerpunkten schneidet sonst die Kante (Jäger Runde 19).
5. **Zählen.** Prüfe mit `dreiecke_zaehlen.py` die Grenzen aus der Art Bible bzw. dem Auftrag.
6. **Ansehen.** Erzeuge ein Rundum-Blatt, Nahansichten der geänderten Stellen aus vier Winkeln und, sobald es eine Vorfassung gibt, alt neben neu:
   ```
   blender --background --python tools/rundum-blatt.py -- neu.glb out --ansichten 0,90,180,45:20 \
     --ziel 0,1.66,0 --ausschnitt 0.5 --vergleich alt.glb --name kopf_alt_neu.png
   ```
   Lies jedes Bild selbst, bevor du es abgibst.
