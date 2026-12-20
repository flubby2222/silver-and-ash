# Ausholposen der Gegner (Issue #1026)

Bestandsaufnahme der Angriffe aller Gegner und ein Probestück für die beiden schwächsten Angriffe. **Nichts davon ist im Spiel**, es gibt keine Änderung am Spielcode.

## 1. Bestandsaufnahme

Zeiten in Ticks (60 je Sekunde) aus `Core` und `assets/balance.json`. „Silhouette" und „Urteil" beruhen auf je einem Spielfoto (854x480) beim Treffabstand; Belege: `bestand-ghoul.jpg`, `bestand-warden.jpg`, `bestand-bat.jpg` (Kontaktbögen, auf 1600 px verkleinert). Das Bild, nicht der Code, begründet die Urteile.

| Gegner | Angriff | Ausholen | Schlag | Erholung | Silhouette beim Ausholen (Foto) | Ereignis für Ton davor | Urteil |
|---|---|---|---|---|---|---|---|
| Ghul | Hieb | 30 | trifft am Ende des Ausholens (12 Ticks Sprung nach vorn, nur Darstellung) | 36 | bei halber Zeit deutlich: richtet sich auf, Arme breit, Augen rot, Kiefer offen; kurz vor dem Treffer schrumpfen die Arme von vorn zur Linie | ja: `GhoulWindUp` | Ausholen: lesbar bis knapp |
| Ghul | Erholung nach dem Hieb | – | – | 36 | nach 6 Ticks noch vorgebeugt, nach 24 Ticks schon wieder die normale Kriech-/Jagdhaltung | nein | nicht lesbar: Man sieht nicht, dass er gerade offen ist |
| Gruftwächter | Schlag mit Stab | 60 | kein Bewegungsablauf, Treffer am Ende | 84 | sehr deutlich: Stab hoch, rotes Auge; aber das Modell springt ohne Anlauf um, und die Stabspitze verlässt oben das Bild | ja im Code: `CryptWardenWindUp` (ob ein Klang daran hängt, nicht geprüft) | Ausholen: lesbar |
| Gruftwächter | Schlag selbst | – | 0 sichtbar (zwei starre Modelle, Umschalten auf Ruhe) | – | – | nein | nicht lesbar: Es gibt keinen Schlag zu sehen, der Spieler sieht nur das Zurückspringen |
| Gruftwächter | Erholung | – | – | 84 (das längste Fenster) | steht in der Ruhehaltung, Auge dunkel, nicht von Leerlauf zu unterscheiden | nein | nicht lesbar |
| Fledermaus | Speien | 24 (nur rotes Glühen, keine Haltung) | Speien, Abstand 1,6 s | nicht vorhanden | winzig (etwa 100 px breit bei 4 bis 5 m), gleiche Schwebehaltung, nur rot getönt; sitzt am Bildrand | ja: `BatSpitWindUp` | nicht lesbar |
| Fledermaus | Kreischen | 30 (`BatStance.Screeching`) | – | – | Haltung kaum zu erkennen, halb von der Klinge verdeckt | ja: `BatScreeched` | knapp |
| Fledermaus | Sturzflug/Biss | Anflug mit 10 m/s | Biss, 20 Schaden | – | nicht eigens fotografiert | ja: `BatDiveMissed` (nur beim Verfehlen) | nicht beurteilt |
| Gorm (nur erfasst, frisch überarbeitet) | Hammer | 0,8 s (48) | – | Pause 1,2 s nach jedem Angriff | nicht neu bewertet | `GormWindUp` | – |
| Gorm | Kettenschwung | 0,6 s + Schwung 0,6 s | – | wie oben | – | `GormWindUp`, `GormSwingStarted` | – |
| Gorm | Haken | 0,5 s (Sperre 0,2 s) | – | wie oben | – | `GormWindUp` | – |
| Gorm | Gebrüll | 2,0 s | – | – | – | – | – |
| Gorm | Ansturm (Phase 2) | 0,8 s, dann 16 m/s | 30 Schaden | 2 s | – | `GormChargeStarted` | – |

Phase 2 von Gorm läuft 40 % schneller.

Die beiden schwächsten Angriffe (außer Gorm): **Fledermaus-Speien** und **Gruftwächter-Schlag samt Erholung**. Die Ghul-Erholung ist der dritte Kandidat; ein Entwurf dafür fehlt noch (siehe Hinweise).

## 2. Probestück

Maßgebend sind die Skripte; sie laufen mit Blender-Python ohne Spiel: `posen.py` (Haltungen), `render.py` (Bilder aus Spieler- und Seitenansicht), `pruefen.py` (Durchstiche, Boden, Bildrand je Tick). Aufruf in den Kopfzeilen. Die Modelle werden nur geladen, nicht verändert.

### Gruftwächter: Schlag mit Stab

**Entwurf:** Der Schlag liegt **innerhalb** der heutigen 60 Ticks, die Trefferzeit bleibt.

| Phase | Ticks | Verlauf | Haltung |
|---|---|---|---|
| Atmen/Anheben | 0 bis 12 | sanft | Rumpf 6 Grad zurück, Stab leicht angehoben |
| Ausholen | 12 bis 44 | beschleunigt in die Rückbeuge | Rumpf bis 28 Grad zurück, Stab über den Kopf |
| Halten, zittern | 44 bis 52 | ruhig, Zittern etwa 1,5 Grad | Rumpf 31 Grad zurück, Kopf 28 Grad zurück, linker Arm hebt den Stab-Fuß, Augen glühen |
| Schlag | 52 bis 60 | stark beschleunigt (Kurve in `posen.py`) | Rumpf 34 Grad nach vorn, Stab fällt von oben nach vorn-unten |
| Einschlagen | 60 bis 64 | Rückprall | Stab steckt vor dem Wächter am Boden |
| Verharren/keuchen | 64 bis 116 | Atmen im Rumpf etwa 1,8 Grad | vorgebeugt, Kopf gesenkt, Auge aus 12 Ticks nach dem Treffer |
| Herausziehen | 116 bis 134 | langsam | Rumpf richtet sich, Stab löst sich |
| Aufrichten | 134 bis 144 | abgebremst | zurück in Ruhe |

Gesamt 144 Ticks wie heute (60 Ausholen plus 84 Erholung).

**Drehpunkte (Vorschlag, im Modell fehlen sie):** Rumpf/Gerät (0, 0,95, 0,10), Kopf/Augen (0, 1,90, 0,30), linker Arm (-0,55, 1,78, 0,25), rechter Arm (0,60, 1,78, 0,25), Stab-Griff (0,72, 1,20, 0,84). Kette: Rumpf, darunter Gerät, Kopf, Arme; rechter Arm trägt den Stab.

### Fledermaus: Speien

24 Ticks Ausholen wie heute, aber als Haltung: bis Tick 16 richtet sich der Körper bis etwa 62 Grad auf, der Kopf legt sich in den Nacken (bis -38 Grad), der Kiefer öffnet sich bis 70 Grad, die Flügel öffnen sich und stehen still; bis Tick 24 Halten. Danach (nicht im Gefecht verändert): Stoß bei Tick 27 (Körper -8 Grad, Kopf +26 Grad, Flügel nach hinten), Rückstoß bis 36 mit hängenden Flügeln, Rückkehr in die Schwebehaltung bis Tick 66. Die Erholung (Tick 24 bis 66) ist neu, die Spielzeit dafür gibt es nicht; sie ist nur Darstellung nach dem Speien.

## 3. Abgabe und Bilder

| Datei | Inhalt |
|---|---|
| `blatt-warden-spieler.png` | Spielersicht, oben heute, unten Entwurf, Ticks 30, 52, 60, 64, 96, 126 |
| `blatt-warden-seite.png` | dasselbe von der Seite |
| `blatt-bat-seite.png` | Fledermaus von der Seite, heute gegen Entwurf, Ticks 0, 8, 16, 24, 27, 36 |
| `warden-spieler.gif`, `warden-seite.gif` | Bewegung, links heute, rechts Entwurf, 15 Bilder je Sekunde (alle 4 Ticks; Echtzeit), ohne Ton |
| `bat-spieler.gif`, `bat-seite.gif` | dasselbe für die Fledermaus, 20 Bilder je Sekunde (alle 3 Ticks) |
| `probe-szenen.patch` | die Foto-Szenen, mit denen die Fotos entstanden (nur lokal benutzt, nicht im Spiel) |

## 4. Was ich gesehen habe und was nicht

- **Gesehen:** die Blätter oben (alle) und die Bestandsbögen. Der Gruftwächter hebt den Stab bis über den Kopf, hält ihn waagerecht, schlägt in 8 Ticks nach vorn und bleibt vorgebeugt stehen; von der Seite liest sich das gut. Die Fledermaus richtet sich in der Seitenansicht deutlich auf und reißt den Kiefer auf; das ist gegen die heutige Haltung (nur Rotfärbung) ein klarer Unterschied.
- **Nicht gesehen / Schwäche:** In der Spielersicht ist die Fledermaus auf 4 m winzig, der Unterschied bleibt dort klein; die Haltung hilft vor allem aus der Nähe. Beim Gruftwächter schneidet der Stab beim Anheben (Ticks 18 bis 24 und 58) die Oberkante des Bildes, und der Stabfuß liegt in 70 Ticks unter der Unterkante (gilt schon für die Ruhehaltung im Spiel, ist nicht neu). Weiter streift der Stab zwischen Tick 25 und 35 die Schulter des Rumpfes (bis 27 Eckpunkte im Netz), und der linke Arm berührt bei Tick 111 das Gerät (Verharren) mit 1 Eckpunkt. Die Fledermaus hat im Netz schon in der Schwebehaltung Überschneidungen (Flügelansatz im Körper, Kiefer im Körper); bei den Ticks 28 bis 31 und 52 bis 66 steigt die Zahl der Eckpunkte der äußeren Flügel im Kopf von 74 auf bis zu 112. Boden: tiefster Punkt des Wächters 0,000 m in jedem Tick, kein Durchstich.
- Die Prüfung rechnet mit Eckpunkten im Netz (Strahlen-Parität), nicht mit Dreieckskreuzungen; sie findet Durchstiche, übersieht aber ein Streifen von Flächen ohne Eckpunkt im Inneren.
- Ich habe **keine Probe im Spiel** gemacht; die Bewegung ist nur in Blender gerendert. Es gibt keinen Ton.

## 5. Vorschläge an die Leitung

- **Schlag im Ausholen:** Der Schlag liegt in den letzten 8 der 60 Ticks, das Halten dauert nur 8 Ticks. Besser wäre ein Ausholen von 68 Ticks (Fairness: der Spieler hat mehr Lesezeit). Das ändert die Spielzeit, deshalb nur als Vorschlag.
- **Erholung sichtbar machen** (alle drei Gegner): Bei Ghul und Wächter dauert sie 36 und 84 Ticks, ohne dass man es sieht; das ist das eigentliche Fenster für den Spieler. Eine Haltung dafür bräuchte einen Zustand `IsRecovering` aus `Core` für die Darstellung.
- **Wächter-Modelle ohne Drehpunkte:** `crypt_warden_rest.glb` und `crypt_warden_announce.glb` haben neun starre Teile ohne Drehpunkte (alle Knoten ohne Verschiebung). Die Bewegung des Entwurfs setzt die Drehpunkte oben voraus; der Grafikdesigner müsste sie setzen.
- Ghul-Erholung aus der Kriechhaltung: nicht ausgearbeitet; Zeit/Umfang.

## 6. Werkzeug-Vorschläge

- Dauerhafte Foto-Szenen für Ausholen-Ende und Erholung (heute fehlen sie; ich brauchte `probe-szenen.patch`).
- Ein Foto-Argument „N Ticks nach Zustand".
- `pruefen.py` als allgemeines Werkzeug (Durchstiche, Boden, Bildrand je Tick für Haltungen); heute liegt es in der Probe.
- Ein Silhouetten-Größen-Test: wie viele Pixel breit ist ein Gegner beim Treffabstand (Fledermaus etwa 100 px).

## 7. Besser als beim letzten Stück, nächster Versuch

Besser: Alle Phasen von Anfang an numerisch auf Durchstiche, Boden und Bildrand geprüft, und die Blätter vor der Abgabe selbst angesehen (Vorzeichenfehler beim Arm fielen so auf). Nächstes Mal: vorab das Verhältnis Rumpfneigung zu Arm- und Stabkette durchrechnen statt sie über Versuch und Irrtum zu finden.
