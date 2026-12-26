# Spiel-Wiki

Das Wiki beschreibt, **wie Silver & Ash heute ist**: Mechaniken, Waffen, Gegner, Beute, Level, Steuerung. Es ist für Menschen geschrieben, die das Spiel verstehen wollen, ohne den Code zu lesen (Issue #1173). Der Entwurf und die Begründungen stehen weiter in [docs/design/](../design/) und [docs/entscheidungen/](../entscheidungen/); die Begriffe erklärt das [Glossar](../glossar.md).

## Regeln für jede Seite

1. **Gelesen, nicht erinnert.** Jede Aussage über das Spiel hat einen Datei-Link als Beleg (Code in `src/`, Werte in [assets/balance.json](../../assets/balance.json), Doku in `docs/`).
2. **Werte mit Schlüssel.** Ein Wert aus `balance.json` steht als Inline-Code aus "balance:" und dem Pfad der Datei, zum Beispiel `balance:club.knockback`. Eine Zahl dahinter ist ein "Stand" mit Datum; maßgeblich ist die Datei.
3. **Geplant ist nicht im Spiel.** Was nur in Issues oder Entwürfen steht, kommt in einen eigenen Abschnitt "Geplant" und wird so genannt.
4. **Ungeprüft** steht dort, wo ein Beleg fehlt oder sich Quellen widersprechen. Nichts wird geraten.
5. **Deutsch**, Namen aus dem Code bleiben englisch. Keine erfundene Geschichte, keine erfundenen Namen.

## Prüfung

`tools/wiki-pruefen.ps1` meldet jeden `balance:`-Schlüssel, den es in `balance.json` nicht gibt, und jeden relativen Link auf eine fehlende Datei. Es liest `balance.json` mit Kommentaren (`//`).

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/wiki-pruefen.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/wiki-pruefen.tests.ps1
```

Das Skript kann nicht prüfen, ob eine Aussage stimmt, sondern nur, ob ihre Belege existieren. Den Inhalt prüft, wer die Seite schreibt oder ändert.

## Seiten

| Seite | Stand |
| --- | --- |
| [Trefferzustände](trefferzustaende.md) | da |
| [Spieler und Bewegung](spieler.md) | da |
| [Waffen](waffen.md) | da |
| [Statuseffekte](statuseffekte.md) | da |
| [Gegner](gegner.md) | da |
| [Gorm](gorm.md) | da |
| [Beute und Boni](beute.md) | da |
| [Level und Räume](level.md) | da |
| [Bedienung und Startparameter](bedienung.md) | da |
| [HUD](hud.md) | da |
| [Musik](musik.md) | da |
