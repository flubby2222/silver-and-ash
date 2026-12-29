# Silberklinge: neue Textur (Issue #1657)

Form, Handschutz, UVs, Hand und Ärmel sind die der Klinge aus #1583; neu ist nur die Bemalung. Urteil des Menschen vom 2026-12-25: „Klinge B“. B ist eingebaut; `modell/klinge-B-ganz.glb` und `klinge-B-faust.glb` sind byte-gleich mit `assets/models/blade_whole.glb` und `blade_fist.glb`.

- **A, nach der alten Klinge:** helles, ruhiges Silber mit langen Schleifspuren, graue Hohlkehle, drei geritzte Ringe am Heft.
- **B, nach der Pistole:** angelaufenes Silber mit Wolken und Glanzstellen, Hohlkehle und Knaufscheibe aus dunklem Stahl.

Farben: nur die Waffenpalette (#1476, Reihen Klingensilber, Stahl, Holz); dazu die acht Lederstufen in der Handzeile der Textur, unverändert.

| Metall, nach Fläche gewichtet | Helligkeit L* | Buntheit C* | Anteil dunkler als L* 40 |
|---|---|---|---|
| alte Klinge | 69,5 | 6,1 | 0 % |
| Pistole | 44,0 | 4,8 | 55 % |
| heute im Spiel | 55,2 | 10,3 | 28 % |
| A | 71,8 | 6,0 | 0,5 % |
| B | 64,0 | 5,8 | 19 % |

Gegenüber den Bildern der Probe ist im Einbau nur der Rand der dunklen Knaufscheibe weicher abgestuft (86 Texel). Die Modelle zu A liegen auf dem Branch `chore/klinge-textur-1657`, das Skript baut sie weiterhin.

## Neu bauen

    blender --background --python skripte/klinge_textur.py -- <ordner> <A|B> [--ohne-schattierung]
    blender --background --python ../../animation/klinge-ausholen-1583/skripte/bauen.py -- <ordner>

Zwei Läufe liefern byte-gleiche Dateien. `skripte/metall_messen.py` misst L* und C*, prüft Form und UVs gegen ein anderes Modell und zählt fremde Farben wie `WeaponPaletteTests`. `skripte/blatt_rendern.py` und `skripte/blaetter.sh` erzeugen die Bilder, `skripte/foto/` den Beute-Film (eine Umdrehung).
