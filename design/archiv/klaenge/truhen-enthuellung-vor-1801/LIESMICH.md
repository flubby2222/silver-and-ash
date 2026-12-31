# Klang der Truhen-Enthüllung bis Issue #1801 (Fassung a1)

**Woher:** `assets/audio/`, unverändert.

**Warum weg:** Seit #1801 holt die Truhe vor jedem Schlag hörbar Atem (Mix, angenommen am 2026-12-31: „Soundtechnisch passt
es“). Die Dateien im Spiel tragen dieselben Namen.

**Abgeschrieben aus Commit:** `0f865c9e7` (Zweig `feat/truhen-klang-effekt-1801`, die Klänge wie auf `main`).

**Neu bauen:** `tools/audio/kistenklang.py` baut diese Fassung noch als Grundlage (`anheben_rein` auf die Probedateien
`design/proben/audio/truhe-astra-1640/runde-2/enthuellung-a1-*.wav`) und legt den Balgzug darüber.
