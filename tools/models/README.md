# Werkzeuge für Figuren

Diese Werkzeuge sind beim Jäger der Key-Art entstanden (Issue #938) und für jede weitere Figur gedacht. Keines von ihnen kennt den Jäger. Namen, Maße und Pfade werden als Parameter übergeben.

Blender steht unter `D:/Program Files/Blender Foundation/Blender 5.3/blender.exe`. Unten heißt es kurz `blender`.

Achsen: Die Modelle stehen in Spielachsen bzw. glTF-Achsen. x zeigt nach rechts, y nach oben, z nach vorn, gemessen wird in Metern. Blender rechnet mit (x, -z, y).

## Überblick

| Werkzeug | Zweck | Aufruf |
|---|---|---|
| `figur_bausteine.py` | Python-Modul mit Bausteinen für Figuren: Haarsträhne als Band mit S-Welle und Locke, Scheitel-Streifen per Strahl, Gürtel mit Senke vorn und Schnalle, Kleidung unter dem Gürtel einschnüren, Faltenkanten, Finger um einen Griff, gerades Handgelenk | `import figur_bausteine as FB` (siehe unten) |
| `sdf_netz.py` | Distanzfeld → geschlossenes Netz (Surface Nets). Für organische Grundformen wie Körper, Kopf und Stiefel, ohne Blender lauffähig | `verts, quads = mesh_sdf(fn, lo, hi, h)` |
| `durchdringung_pruefen.py` | Findet Dreiecke zweier Teile, die einander schneiden | `blender --background --python tools/models/durchdringung_pruefen.py -- figur.glb hair collar,coat` |
| `abstand_pruefen.py` | Prüft den kleinsten Abstand zweier Teile im Raum und in der Silhouette aus 16 Blickrichtungen | `blender --background --python tools/models/abstand_pruefen.py -- figur.glb pistol hat_brim --rand 0.01` |
| `figur_pruefen.ps1` | Führt alle Prüfungen einer Figur auf einmal aus, mit einer Liste von Teile-Paaren, und gibt eine Tabelle aus. Exit 0 bedeutet, dass alle Paare frei sind | siehe *Ablauf*, Schritt 4 |
| `dreiecke_zaehlen.py` | Zählt die Dreiecke je Teil und je Gruppe nach dem Namensanfang | `blender --background --python tools/models/dreiecke_zaehlen.py -- figur.glb hair hand` |
| `../rundum-blatt.py` | Rendert ein Rundum-Blatt aus 8 Richtungen. Es kann auch eigene Ansichten zeigen, eine Körperstelle aus der Nähe (`--ziel`, `--ausschnitt`, `--tiefe`) und alt neben neu (`--vergleich alt.glb`) | siehe Docstring im Skript |
| `psx.py`, `check_closed.py`, `achsen.py` | Ältere Werkzeuge für Waffen und Requisiten: PS1-Look, geschlossene Netze, gerade Achsen | Docstring im jeweiligen Skript |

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
   Bewusste Berührungen gehören nicht in die Liste, etwa eine Hand, die einen Griff umfasst.
5. **Zählen.** Prüfe mit `dreiecke_zaehlen.py` die Grenzen aus der Art Bible bzw. dem Auftrag.
6. **Ansehen.** Erzeuge ein Rundum-Blatt, Nahansichten der geänderten Stellen aus vier Winkeln und, sobald es eine Vorfassung gibt, alt neben neu:
   ```
   blender --background --python tools/rundum-blatt.py -- neu.glb out --ansichten 0,90,180,45:20 \
     --ziel 0,1.66,0 --ausschnitt 0.5 --vergleich alt.glb --name kopf_alt_neu.png
   ```
   Lies jedes Bild selbst, bevor du es abgibst.
