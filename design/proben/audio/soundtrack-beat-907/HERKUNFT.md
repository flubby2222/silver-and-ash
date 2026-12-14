# Herkunft – Hörprobe Soundtrack mit Beat (Issue #907)

Alles am 2026-12-01 per Synthese-Skript erzeugt (Python-Standardbibliothek und `ffmpeg`), nichts heruntergeladen, keine Aufnahmen. Probestücke außerhalb des Spiels; nichts unter `assets/` oder `src/` geändert.

## Runde 50 (in `runde50/`, Kampfmusik normaler Kampf, Probe vom 2026-12-14)

Alles per Synthese-Skript, nichts heruntergeladen; Basis `assets/audio/musik-katakomben.ogg` unveraendert. Nichts unter `assets/` oder `src/` geaendert.

| Datei | Skript | Datum |
|---|---|---|
| `runde50/kampf-r50-a.ogg`, `kampf-r50-b.ogg` (Loop, 64 s), `drums-r50-a.ogg`, `drums-r50-b.ogg`, je `.png` | `bauen_r50.py --tmp <tmp> --aus <aus> --var a,b` (baut ueber `runde49/bauen_r49.py`; Ausgabe heisst dort `-r49-`, wird in `-r50-` kopiert), Klang in `klang_r50.py` | 2026-12-14 |
| `runde50/pruefen50-a.log`, `pruefen50-b.log`, `info50-*.json` | `pruefen_r50.py <tmp> <aus> --nur a|b` | 2026-12-14 |
| `runde50/proxy_shaker_r50.py`, `.log`, `diag_knistern_r50.py` | Vorab-Probe und Ursachenanalyse des Knisterns | 2026-12-14 |

## Runde 6 (aktuell): Hub-Stück aus r5-a, ausgebaut, zwei Tempi, härterer Tonwechsel im Motiv

| Datei | Skript | Datum |
|---|---|---|
| `hub-r6-108.ogg`, `hub-r6-112.ogg` (Loop, 48 Takte, 106,7 s bzw. 102,9 s) | `bauen_r6.py --bpm 108 --aus . --stems --vergleich`, `bauen_r6.py --bpm 112 --aus .` | 2026-12-01 |
| `stems/hub-r6-108-bett.ogg`, `-schlagwerk.ogg`, `-bass.ogg`, `-motiv.ogg` | `bauen_r6.py --bpm 108 --aus . --stems` | 2026-12-01 |
| `motiv-uebergang-r6.ogg` (Vergleich Tonwechsel r5-a gegen Runde 6, 16 s) | `bauen_r6.py --bpm 108 --aus . --vergleich` | 2026-12-01 |
| `ablauf-r6.md` | `bauen_r6.py --bpm 108 --aus . --ablauf` | 2026-12-01 |
| `messwerte.md`, `tabelle.md`, `wav-108.sha256`, `wav-112.sha256`, `spektrogramme/` | `messen_uebergang_r6.py`, `messen.py` | 2026-12-01 |

Urteil des Menschen zu Runde 5: Chor als Motiv passt, Snare in r5-a jetzt gut; Auftrag: r5-a leicht verlangsamt (Tonhöhe gleich) als Hub-Musik ausbauen, Nachtrag: härtere Übergänge zwischen den Chor-Tönen des Motivs.

## Runde 5 (in `runde5/`, Urteil: Chor als Motiv passt, Snare r5-a jetzt gut)

| Datei | Skript | Datum |
|---|---|---|
| `runde5/kampf-r5-a.ogg` (Loop, 32 s, 120 BPM; der Chor singt das Motiv, Snare zurückgenommen) | `bauen_r5.py --aus . --motiv-db -11` | 2026-12-01 |
| `runde5/kampf-r5-b.ogg` (wie a, Snare unverändert aus r4-b) | `bauen_r5.py --aus . --motiv-db -11` | 2026-12-01 |
| `runde5/stems/kampf-r5-a-bett.ogg`, `-schlagwerk.ogg`, `-bass.ogg`, `-motiv.ogg` | `bauen_r5.py --aus . --motiv-db -11` | 2026-12-01 |
| `runde5/messwerte.md`, `tabelle.md`, `wav.sha256`, `spektrogramme/` | `messen_vorlagen2.py`, `messen_maskierung.py`, `messen.py` | 2026-12-01 |

Die Messvorlagen (fremde Sample-Pakete) wurden nur gelesen; im Repository stehen nur Zahlen. `bauen_r4.py` hat für Runde 5 zwei neue Parameter mit unveränderten Standardwerten (`stick_amp`, `anschlag` der Snare).

## Runde 4 (in `runde4/`, Urteil: Richtung stimmt; Motiv-Klang passt noch nicht; Snare r4-b besser als r4-a, noch dominant)

| Datei | Skript | Datum |
|---|---|---|
| `runde4/kampf-r4-a.ogg` (Loop, 32 s, 120 BPM; Motiv eine Oktave tiefer, gestrichene Stimme) | `bauen_r4.py --aus .` | 2026-12-01 |
| `runde4/kampf-r4-b.ogg` (wie a, neue Feldtrommel-Snare) | `bauen_r4.py --aus .` | 2026-12-01 |
| `runde4/stems/kampf-r4-b-bett.ogg`, `-schlagwerk.ogg`, `-bass.ogg`, `-motiv.ogg` | `bauen_r4.py --aus .` | 2026-12-01 |
| `runde4/messwerte.md`, `tabelle.md`, `wav.sha256`, `spektrogramme/` (nur Zahlen zu den 50 Messvorlagen, keine fremden Klänge oder Bilder) | `messen_vorlagen2.py`, `messen_maskierung.py`, `messen_trommelpegel.py`, `messen.py` | 2026-12-01 |

## Runde 3 (in `runde3/`, Urteil: Richtung stimmt, Nacharbeit; Motiv-Klang zu hoch und zu weit vorn, Snare zu generisch)

| Datei | Skript | Datum |
|---|---|---|
| `runde3/kampf-r3-a.ogg` (Loop, 32 s, 120 BPM) und `runde3/stems/` | `bauen_r3.py --aus .` | 2026-12-01 |
| `runde3/messwerte.md` | `messlib.py`, `messen_vorlagen.py`, `messen_hoehen.py`, `messen_vorher_nachher.py`, `messen.py` | 2026-12-01 |

Die Messvorlagen (fremde Sample-Pakete) wurden nur gelesen; nichts daraus liegt im Repository, nur gemessene Zahlen.

## Runde 2 (abgelehnt, in `runde2/`)


| Datei | Skript | Datum |
|---|---|---|
| `kampf-a100-schwerer-marsch-100bpm.ogg` | `bauen_musik2.py --nur kampf-a100` | 2026-12-01 |
| `kampf-a116-schwerer-marsch-116bpm.ogg` | `bauen_musik2.py --nur kampf-a116` | 2026-12-01 |
| `kampf-c2-gebrochener-schlag-2-140bpm.ogg` | `bauen_musik2.py --nur kampf-c2` | 2026-12-01 |
| `ruhig-c-ruhiges-stueck-70bpm.ogg` | `bauen_musik2.py --nur ruhig-c` | 2026-12-01 |
| `jingle2-c-1-worn-…` bis `jingle2-c-4-vampiric-glas-und-harfe.wav`, `jingle2-c-reihe-glas-und-harfe.wav` | `bauen_jingles2.py` | 2026-12-01 |
| `jingle2-d-1-worn-…` bis `jingle2-d-4-vampiric-stimmen-und-orgel.wav`, `jingle2-d-reihe-stimmen-und-orgel.wav` | `bauen_jingles2.py` | 2026-12-01 |

## Runde 1 (in `runde1/`, Urteil des Menschen: a zu langsam, c näher dran, Jingles nichts davon)

| Datei | Skript | Datum |
|---|---|---|
| `kampf-a-schwerer-takt-84bpm.ogg`, `ruhig-a-schwerer-takt-84bpm.ogg` | `bauen_musik.py --nur a --ruhig a` | 2026-12-01 |
| `kampf-c-gebrochener-schlag-140bpm.ogg` | `bauen_musik.py --nur c` | 2026-12-01 |
| `jingle-a-…-glocke-und-chor.wav` (5 Dateien) | `bauen_jingles.py` | 2026-12-01 |
| `kampf-b-eisen-marsch-110bpm.ogg`, `jingle-b-…-eisen-und-kehle.wav` | `bauen_musik.py --nur b`, `bauen_jingles.py` | abgelehnt, Dateien entfernt |
| `uebergang-a-…ogg` | `bauen_musik.py` | verworfen (der Mensch will eigene Stücke), Datei entfernt |

## Bausteine

`tools/audio/`: `synth.py`, `musik_klang.py` (Chor, Glocke, Orgel), `musik_erzeugen.py` (Schleifen-Umbruch, Chor-Formung, Hall-Faltung), `ambiente_hp3.py` (PS1-Kette für Schleifen), `ps1_klang.py`. Neu in dieser Probe: Schlagwerk und Bassklang (`bauen_musik.py`), Stimme, Harfe und der Stückbau mit Soli (`bauen_musik2.py`), Jingle-Partituren (`bauen_jingles.py`, `bauen_jingles2.py`).

`messen.py` schreibt `tabelle.md` (Länge, Spitze, Mittel, Lautheit, Bänder, Ende, Naht) und mit `--spektrogramme` die Bilder unter `spektrogramme/`. `aufbau-*.md` hält Form, Schichtpegel und SHA-256 der (nicht eingecheckten) WAV-Fassung je Stück fest; `wav.sha256` sammelt die Hashes.

Nachbauen (Musik je Stück einige Minuten; Zwischenspeicher über die Umgebungsvariable `SILVERASH_MUSIK_CACHE` auf einen eigenen Ordner):

```
python design/proben/audio/soundtrack-beat-907/bauen_r3.py --aus <ordner>
python design/proben/audio/soundtrack-beat-907/bauen_r4.py --aus <ordner>
python design/proben/audio/soundtrack-beat-907/bauen_musik2.py --aus <ordner> --nur kampf-a100
python design/proben/audio/soundtrack-beat-907/bauen_musik2.py --aus <ordner> --nur kampf-a116
python design/proben/audio/soundtrack-beat-907/bauen_musik2.py --aus <ordner> --nur kampf-c2
python design/proben/audio/soundtrack-beat-907/bauen_musik2.py --aus <ordner> --nur ruhig-c
python design/proben/audio/soundtrack-beat-907/bauen_jingles2.py --aus <ordner>
python design/proben/audio/soundtrack-beat-907/messen.py <ordner> --spektrogramme
```
