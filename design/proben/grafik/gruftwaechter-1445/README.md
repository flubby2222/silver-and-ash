# Gruftwächter überholt – Probestück (#1445)

Stand 2026-12-23. Ausgangspunkt ist das angenommene Modell `warden_r6`; Teilenamen, Drehpunkte, Waffe und Höhe sind gleich geblieben. Angenommen am 2026-12-23 („Ja gruftwächter übernehmen“) und mit #1455 ins Spiel eingebaut; der Erzeuger im Spiel ist `tools/models/warden_r6.py`.

## Kurzauftrag

1. Ein mannshoch überragender, untoter Wächter mit Stab und Laterne.
2. In der Gruft vor den Gräbern, die er bewacht; meist allein in einem offenen Raum.
3. Ein alter Kämpfer, für die Grabwache in Binden gewickelt und mit den Resten seiner Rüstung wieder aufgestellt; die Marken am Gürtel gehören seinen gefallenen Kameraden (die Marken sind meine Annahme).
4. Jahrhunderte alt: Binden vergilbt, Steppzeug grün verwittert, Schulterstück rostig, Säume und Stiefel dunkel vom Boden.
5. Geduldig, schwer, würdevoll; er ist müde, nicht wild.
6. Schwerer Gang, Stabschlag mit Rumpfdrehung, Lichtring als Flächenangriff; das Auge wird beim Ausholen rot. Bewegung und Klang bleiben, wie sie sind.

**Vorbilder (nur Anschauung, nichts übernommen):** gesteppte Waffenröcke, Kettenhauben mit Schulterkragen, Bandagen von Mumien. **Kneif-Test:** `kneif-test.png` (auf dem Arbeits-Branch), links alt, rechts neu.

## Mängelliste am alten Modell und was daraus wurde

| Mangel an `warden_r6` | Jetzt |
|---|---|
| Textur liest sich als Tarnmuster, keine gebackene Schattierung | Binden, Steppzeug, Kette, Leder und Eisen getrennt lesbar; Verdeckung, Lichtkanten und dunkle Säume gebacken |
| Kopf ist eine Kugel mit schwarzem Loch, das Auge ein Zapfen | Kettenhaube mit Totengesicht; ein Auge erloschen, eines glimmt |
| Hals wie ein Rollkragen, Oberarm ohne Schulteransatz, Schulterstück wie eine umgestülpte Schüssel | Kettenkragen über dem Halsansatz, Schultermuskel, geschobenes Schulterstück |
| Becken als flacher Kasten, Schenkel mit offenem Spalt | Schoß des Waffenrocks schließt Becken und Schenkel zusammen |
| Glieder als glatte Schläuche, Kugelfersen, Schuhe ohne Sohle | Ellbogen, Waden, Knie, Stiefel mit Stulpe, Absatz und Sohle |
| Rechte Hand aus vier Ringscheiben, linke aus dünnen Röhren | Vier Finger und Daumen um den Stab, linke Hand entspannt |
| Ketten schweben, Rückenbinde als schwebender Stab | Ketten liegen auf der Brust und enden unter Kragen und Gürtel; Rückenbinde entfernt |

## Zahlen

| | alt | neu |
|---|---|---|
| Dreiecke | 2 884 | 2 992 |
| Farben | 30 | 30 |
| Textur | 128 × 128 | 128 × 128 |
| Schnitt Griffhand–Stab (Dreieckspaare) | 14 | 59, innen im Griff |
| Schnitt Schenkel–Schoß (Dreieckspaare) | 0 | 51, an der Innenseite des Schoßes; beim Schlag tritt der Schenkel seitlich heraus |

**Beim Einbau (#1455):** Nur der innere obere Ring des Schoßes ist seitlich 1,2-mal so weit (12 verdeckte Ecken, höchstens 5,9 cm, keine neuen Dreiecke). Schenkel–Schoß an der Innenseite: in Ruhe 0 statt 51 Paare, beim Schlag höchstens 66 statt 82. Griffhand–Stab bleibt bei 59, der Austritt des Schenkels außen beim Schlag bei höchstens 66: Beides ließe sich nur ändern, indem sich das abgenommene Aussehen ändert. Gezählt über die Ticks −24 bis 168 des Hiebs.

## Dateien

- `warden_o1.py`, `warden_o1_malen.py`: Erzeuger. `blender --background --python warden_o1.py -- <Ausgabeordner> [--ohne-schatten]`
- `warden_o1.glb`, `warden_o1.png`, `warden_o1_announce.png`: Modell und beide Texturen (Ruhe, Ausholen).
- `spielbilder-alt-neu.png`: Spielbilder, links alt, rechts neu (Kopf, 3 m, 10 m, je Ruhe und Ausholen, dazu Treffer).

Film, Einzelansichten, Kneif-Test, Texturblatt und der Foto-Starter liegen nur auf dem Branch `chore/gruftwaechter-ueberholung-1445`.
