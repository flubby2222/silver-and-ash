# Runde 10: Key-Art-Header mit dem überholten Jäger (#1447)

Stand 2026-12-23. Nur der Header; die übrigen Formate und die Animation folgen erst nach dem Urteil. Unter `store/steam/`
ist nichts ersetzt.

## Zur Wahl

| Fassung | Bild | Vergleich (links heute, rechts neu) | Was sie ist |
|---|---|---|---|
| A | `header-a.png` | `vergleich-alt-neu-a.png` | der angenommene Jäger, unverändert |
| B | `header-b.png` | `vergleich-alt-neu-b.png` | derselbe Jäger, nur der linke Mantelschoß ist der wehende von heute (in dieser Szene getauscht, keine Modelldatei geändert) |

**Empfehlung: B.** Der wehende Schoß gehört zur abgenommenen Komposition: Er gibt der Figur Wind und Zug. Der angenommene
Jäger hat seit #1135 zwei gespiegelte Mantelhälften, in A steht er deshalb still. Alles andere ist in A und B gleich.

`figur.png` zeigt die Figur aus den Mastern, `kopf-und-haende.png` Kopf, hängende Hand und Pistolenhand, jeweils in der
Reihenfolge heute, A, B.

## Was gleich ist und was nicht

- Kamera, Licht, Schloss, Mond, Baum, Farbstimmung, Zuschnitt und Logo (502 × 70 bei 28/344) sind wie heute.
- Gegenprobe gegen den heutigen Header, außerhalb der Figur: B ist gleich (mittlere Abweichung 0,001 von 255 Stufen).
  In A liegen Funken und Asche anders verteilt, weil ihre Zufallslage an der Maske des Jägers hängt; sonst ist auch A gleich.
- Neu an der Figur, in Header-Größe: Reiterpistole und beide Hände (kaum zu sehen), der linke Mantelschoß (nur A, deutlich).

## Die zwei Schwächen des Modells

- **Schattenstreifen unterm Kinn:** kommt im Bild nicht vor. Der Jäger ist von hinten zu sehen; vom Gesicht zeigt sich nur
  eine schmale beleuchtete Kante unter dem Hut, gleich wie heute. Ein Ausschnitt des Gesichts gibt es deshalb nicht.
- **Finger wie Röhren:** An der hängenden Hand legte der rote Lichtsaum der Nachbearbeitung um jeden Finger einen eigenen
  Ring. Er ist dort auf ein Viertel gesenkt (`hand_saum`, Variante `n10` in `key-art-9/szene.py`); die Hand liest sich als
  dunkler Handschuh. Eine zweite, schwächere Lampe nur für die Hand hatte nichts bewirkt und ist nicht im Skript.

## Schwächen

1. A verliert den wehenden Schoß, die Figur wirkt ruhiger.
2. B zeigt einen Mantel, den das Modell in Ruhe nicht mehr hat. Die Finger der neuen linken Hand stecken dort im Schoß
   (70 Dreieckspaare schneiden sich); im Bild läuft die helle Mantelkante über die Hand, ähnlich wie heute.
3. Die hängende Hand ist jetzt so dunkel, dass sie in Header-Größe fast im Mantel verschwindet.
4. Die Pistolenhand ist nicht nachbearbeitet: Aus der Nähe (3-fach) sitzen die Fingerglieder als runde Knoten am Griff.
5. Gerendert ist die Key-Art-Fassung (1024er Atlas). Dort ist der Gurt auf dem Rücken dunkler und gesprenkelter als im
   angenommenen 128er Atlas. In Header-Größe liegt der Unterschied 128 gegen 1024 im Mittel bei 0,3 von 255 Stufen
   (Probe bei 1920 Pixeln); in großen Formaten wäre er zu sehen.
6. In A liegt eine große weiche Ascheflocke auf dem Rücken (Zufallslage).
7. Die Prüfzeile meldet wie heute `LOGO UEBER MOTIV` (Schloss 7,5 %, gemeint ist der Sockel).
8. Die animierten Header (`.mp4`, `.webm`) und alle anderen Formate zeigen noch den alten Jäger. Für B müsste der Mantel im
   Wind denselben Tausch bekommen.

## Rechenzeit

6 von 12 Prozessorkernen, nebenher lief das Blender einer anderen Sitzung. Ganzer Lauf `alles.sh`: 22 Minuten, davon
Jäger bauen etwa 5, je Master (3840 × 1240, 40 Proben) 6 bis 7, Zuschnitt und Vergleiche etwa 3. Das Vergleichsmaster mit
dem alten Jäger lag aus Runde 9r vor; fehlt es, rechnet das Skript es nach (noch einmal etwa 7 Minuten).

## Neu erzeugen

`sh design/proben/steam/runde-10/alles.sh <arbeitsordner>`, Blender über `BLENDER=<pfad>`. Schloss G holt das Skript von
`origin/feat/schloss-key-art-939`, den heutigen Mantelschoß aus `fb4d31b5:assets/models/hunter.glb`. Es setzt
`JAEGER_AUS` und `JAEGER_ATLAS` auf den Arbeitsordner; das angenommene `jaeger_1411.glb` bleibt unberührt. Das 128er
Modell aus diesem Lauf stimmt in Geometrie und Atlas mit dem angenommenen überein.

## Steam-Vorgaben

Geprüft am 2026-12-23 in der Steamworks-Dokumentation (Standard-Grafiken): Header Capsule 920 × 430, außer dem Titel kein
Text, der Schriftzug gut lesbar. Unverändert gegenüber dem Stand im README.

## Besser als zuletzt, und was als Nächstes

Besser: Ein Werkzeug stellt Details alt gegen neu nebeneinander (`tools/steam/ausschnitt_reihe.py`), und gegen den
heutigen Header ist gemessen, was außerhalb der Figur anders ist. Als Nächstes: Funken und Asche von der Jäger-Maske lösen, damit ein
Modelltausch sie nicht neu verteilt.
