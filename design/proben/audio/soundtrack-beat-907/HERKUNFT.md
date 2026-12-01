# Herkunft – Hörprobe Soundtrack mit Beat (Issue #907)

Alles am 2026-12-01 per Synthese-Skript erzeugt (Python-Standardbibliothek und `ffmpeg`), nichts heruntergeladen, keine Aufnahmen. Probestücke außerhalb des Spiels; nichts unter `assets/` oder `src/` geändert.

| Datei | Skript | Datum |
|---|---|---|
| `kampf-a-schwerer-takt-84bpm.ogg` | `bauen_musik.py --nur a` | 2026-12-01 |
| `kampf-b-eisen-marsch-110bpm.ogg` | `bauen_musik.py --nur b` | 2026-12-01 |
| `kampf-c-gebrochener-schlag-140bpm.ogg` | `bauen_musik.py --nur c` | 2026-12-01 |
| `ruhig-a-schwerer-takt-84bpm.ogg` | `bauen_musik.py --nur a --ruhig a` | 2026-12-01 |
| `uebergang-a-schwerer-takt-ruhig-beat-ruhig.ogg` | `bauen_musik.py --nur a --ruhig a` | 2026-12-01 |
| `jingle-a-1-worn-…` bis `jingle-a-4-vampiric-glocke-und-chor.wav`, `jingle-a-reihe-glocke-und-chor.wav` | `bauen_jingles.py` | 2026-12-01 |
| `jingle-b-1-worn-…` bis `jingle-b-4-vampiric-eisen-und-kehle.wav`, `jingle-b-reihe-eisen-und-kehle.wav` | `bauen_jingles.py` | 2026-12-01 |

Gebaut auf den vorhandenen Bausteinen aus `tools/audio/`: `synth.py`, `musik_klang.py` (Chor, Glocke, Herzschlag-Trommel), `musik_erzeugen.py` (Schleifen-Umbruch, Chor-Formung, Hall-Faltung), `musik_boss_haendler.py` (Basspuls-Klang in Fassung b), `ambiente_hp3.py` (PS1-Kette für Schleifen), `ps1_klang.py`. Neu ist nur das Schlagwerk (Bassdrum, Fellschlag/Snare, Hats, Eisenschlag, Sub-Töne) in `bauen_musik.py` und die Jingle-Klänge in `bauen_jingles.py`.

`messen.py` schreibt `tabelle.md` (Länge, Spitze, Mittel, Lautheit, Bänder, Ende, Naht, Tempo-Gegenprobe) und mit `--spektrogramme` die Bilder unter `spektrogramme/`. `wav.sha256` hält die SHA-256 der (nicht eingecheckten) WAV-Fassungen der Musik fest, aus denen die OGG-Dateien kommen.

Nachbauen (Musik dauert je Fassung einige Minuten, in drei Prozessen parallel):

```
python design/proben/audio/soundtrack-beat-907/bauen_musik.py --aus <ordner> --nur a --ruhig a
python design/proben/audio/soundtrack-beat-907/bauen_musik.py --aus <ordner> --nur b --ruhig a
python design/proben/audio/soundtrack-beat-907/bauen_musik.py --aus <ordner> --nur c --ruhig a
python design/proben/audio/soundtrack-beat-907/bauen_jingles.py --aus <ordner>
python design/proben/audio/soundtrack-beat-907/messen.py <ordner> --spektrogramme
```
