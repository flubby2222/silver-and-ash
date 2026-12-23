# Kurzauftrag: Jäger, Überholung (#1411)

**Stand:** Runde 2 angenommen am 2026-12-23 („Ja, übernehmen“, auf die Frage „Den überholten Jäger so übernehmen?“). Das Modell ist `jaeger_1411.glb`. Der Einbau folgt in #1447.

- **Was:** der Jäger, die Figur des Spielers. Zu sehen im Showroom, auf der Key-Art und im Coop beim Mitspieler.
- **Wo:** in den Gängen und Gewölben der Burg, bei Laternenlicht und Nebel. Meist sieht man ihn aus 2 bis 10 m, im Showroom und auf der Key-Art aus der Nähe.
- **Wer hat die Kleidung gemacht und getragen:** ein Schneider aus der Stadt, für jemanden, der nachts reitet. Der Mantel ist schwer, die Halsbinde und das Jabot sind das letzte Stück aus einem besseren Haus. Er bindet sie noch immer sorgfältig.
- **Wie alt:** der Mann um die vierzig, der Mantel einige Jahre. Der Saum ist dunkel vom Straßendreck, das Weiß ist noch gepflegt.
- **Stimmung:** hager, wach, beherrscht. Er hat das schon oft getan.

## Was bleibt

Gesicht oberhalb der Mundwinkel, Augen, Haare, Hut, Stiefel, Mantelform (`coat_l`, `coat_r`), Gürtel, Haltung. Die Form ist Punkt für Punkt gleich; am Gesicht oberhalb der Mundwinkel sind auch alle Texel gleich (nachgemessen: 0 von 1511 anders).

## Schwächen des jetzigen Jägers und was dagegen getan wurde

| Nr. | Schwäche | Stand in dieser Probe |
| --- | --- | --- |
| 1 | Der Hals ist fast so breit wie der Kiefer und beginnt ohne Kante. Kinn und Hals haben denselben Ton, von der Seite läuft das Kinn als Schräge in den Kragen. | Kieferlinie vom Kinn zum Kieferwinkel und hinauf zum Ohr, flache Kinnunterseite, schmalerer Hals, Schatten unter dem Kinn |
| 2 | Der Hals wirkt lang und steckt ohne Übergang im Kragen, das Jabot hängt an nichts. | Halsbinde mit Knoten, an dem das Jabot hängt |
| 3 | Rumpf und Pelerine sind gefleckt wie Tarnstoff. Mantel und Weste sind nicht zu unterscheiden. | gesetzte Formen: Weste, Aufschlag, Nähte und Schatten als ruhige Flächen |
| 4 | Der rechte Ärmel ist glatt mit Flecken, der Ellbogen spitz. | Ellbogen gerundet, Falten in der Armbeuge gemalt |
| 5 | Rüschen und Jabot haben zufällige weiße und blaue Flecken. | Lagen getrennt, Falten als Kanten |
| 6 | Die herabhängende Hand ist klein und klumpig. | In Runde 2 neu gebaut, etwas größer, Finger einzeln und leicht gekrümmt, Daumen abgesetzt |
| 7 | Am Mantelsaum sieht man die Texel als Stufen. | offen, der Mantel ist angenommen |

## Runde 2: Hände und Pistole

Auftrag des Menschen (2026-12-23): „Ja, pass die Hand an. Pass auch die andere hand an und tausch das alte Pistolenmodell gegen das neue aus.“

- **Pistole:** `assets/models/pistol.glb` (#1358), unverändert und im Maßstab des Spiels.
- **Pistolenhand:** neu am Griff aufgebaut, Zeigefinger am Abzug, drei Finger um den Griff, Daumen auf der Gegenseite. Keine Schnitte mit der Pistole, kleinster Abstand 1,3 mm.
- **Herabhängende Hand:** aus denselben Bausteinen und in denselben Handschuhfarben (`tools/models/schlauchhand.py`).
- **`atlas_lage.npz`:** Lage aller übrigen Teile im Atlas, einmal aus dem Modell der Runde 1 (Commit 953769f1) ausgelesen. Der Packer richtet sich auch nach Hand und Pistole; ohne die Datei würden Gesicht und Kleidung beim Tausch neu abgetastet.
- **Bekannte Schwächen, dem Menschen vor dem Urteil genannt:** harter Schattenstreifen unterm Kinn, die Finger wirken ganz aus der Nähe wie Röhren.
- **Weitere offene Stellen:** Daumen und Daumenballen der Pistolenhand drücken bis 3,5 mm durch die Rüsche (Runde 1: bis 20,7 mm). Zwischen Rüschenrand und Griff sind dort 4,5 bis 9 mm Platz, der Daumen ist rund 14 mm dick; frei wird die Stelle nur, wenn die angenommene Rüsche dort nachgibt. Außerdem: die Fingerkuppen sind aus der Nähe kantig, an den Fingerwurzeln der linken Hand sitzen kleine dunkle Kerben.

## Dateien

| Datei | Inhalt |
| --- | --- |
| `jaeger_1411.py`, `atlas_lage.npz` | Skript der Runde 2 (angenommen) |
| `runde-1/jaeger_1411_r1.py` | Skript der Runde 1, nur Pfade und Ausgabenamen angepasst |
| `jaeger_1411.glb`, `texturatlas.png` | angenommenes Modell und sein Atlas |
| `vergleich/` | die drei Bilder, die zum Urteil über Runde 1 vorlagen (oben alt, unten Runde 1, in Blender gerendert) |
| `spielbilder/` | Aufnahmen aus dem Spiel zu Runde 2 (links der Stand von `main`, rechts neu). Dem Menschen lagen `jaeger-ganz`, `jaeger-nah` und `jaeger-pistolenhand-3x` vor; `jaeger-haende` zeigt dazu die linke Hand |

Dem Menschen lagen zu Runde 2 vor den Spielbildern auch vier Blender-Blätter vor (`r2_pistolenhand`, `r2_haengende_hand`, `r2_figur`, `r2_spielbild_haende`). Sie liegen mit allen übrigen Bildern und dem Modell der Runde 1 auf dem Branch `chore/jaeger-ueberholung-1411` (36ba0f47). Die Skripte zu den Spielbildern liegen auf `probe/ingame-bilder-1411-1378` (d4bed36f).
