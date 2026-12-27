# Ein Release veröffentlichen

Ein Release ist ein fester, spielbarer Stand des Spiels mit Versionsnummer – z. B. `v0.1.0`. GitHub baut dafür automatisch eine Windows-`.zip`.

## Versionsnummern (Semantic Versioning)

`MAJOR.MINOR.PATCH`, z. B. `0.1.0`:

| Teil | Wann erhöhen | Beispiel |
|---|---|---|
| **MAJOR** | Großer Meilenstein bzw. nicht mehr kompatibel | `1.0.0` = fertiges Spiel |
| **MINOR** | Neue Funktionen | `0.2.0` = Bewegung & Physik |
| **PATCH** | Nur Fehlerkorrekturen | `0.2.1` = Bugfix für 0.2.0 |

Solange MAJOR `0` ist, gilt das Spiel als „in Entwicklung“. Bei uns: **ein MINOR pro Wochen-Meilenstein** (`v0.1.0`, `v0.2.0`, …).

Eine Endung wie `-beta` (z. B. `v0.3.0-beta`) markiert das Release auf GitHub als *Pre-release*.

## Ablauf

1. **Alles für den Meilenstein ist gemergt**, die CI auf `main` ist grün.
   - **Umfang:** Jeder Punkt aus der Wunschliste des Menschen zum letzten Spieltest ist gemergt oder von ihm verschoben oder gestrichen. Maßstab ist die Tabelle am Release-Issue (siehe `CLAUDE.md`, Abschnitt „Nach dem Merge“); die Release-Sperre allein genügt nicht, sie übergeht Issues mit `release-ausnahme`.
   - Dazu gehört eine **Balancing-Runde**: Balance-Report laufen lassen, einen ganzen Durchlauf spielen, `runs.log` ansehen und Werte anpassen (siehe [balancing.md](balancing.md#balancing-runden)). Ihr Ergebnis steht im Protokoll dort.
   - Für den **Spieltest** stehen die offenen Urteile des Releases als Stationen in der **Prüfstrecke** (`dotnet run --project src/SilverAndAsh.Game -- --course`, nur in der Debug-Version). Kommt ein neues Urteil dazu, wird es ein Eintrag in ihrer Liste (siehe [pruefstrecke.md](pruefstrecke.md)).
   - Vor dem Spieltest legt die Leitung die **Spieltest-Liste** vor ([spieltest-liste.md](spieltest-liste.md)): eine Zeile je sichtbarer Änderung seit dem letzten Spieltest. Nach dem Spieltest fragt sie jede offene Zeile ab; aus einem Problem wird sofort ein Issue.
   - **Release-Sperre:** Alle Probleme aus dem vorherigen Spieltest (Issues mit dem Label `spieltest`) sind gelöst. Der Workflow **Release** fragt das als Erstes ab und bricht sonst ab. Vorher prüfen, denn ein gesetztes Tag wird nicht verschoben:
     ```
     powershell -NoProfile -ExecutionPolicy Bypass -File tools\release-sperre.ps1
     ```
     Eine Ausnahme macht nur der Mensch: das Label `release-ausnahme` am einzelnen Issue.
2. **CHANGELOG abschließen** – per Pull Request (`main` ist geschützt). Weil jeder PR seine Änderung schon unter *Unveröffentlicht* eingetragen hat, ist das nur noch Umbenennen: *Unveröffentlicht* wird zu `## [0.1.0] – 2026-11-22 – Name des Meilensteins`, darüber kommt ein neuer, leerer *Unveröffentlicht*-Abschnitt, unten die Vergleichs-Links.
3. **Lokal auf den neuesten Stand:**
   ```
   git switch main
   git pull
   ```
4. **Optional: Probe von Hand.** Wer sichergehen will, dass sich das Paket bauen lässt, startet vorher den Workflow **Release** von Hand auf `main` (siehe unten, *Wie funktioniert das?*). Ein Release entsteht dabei nicht.
5. **Prüfen, worauf das Tag kommt:** `git tag` setzt das Tag auf den Commit, auf dem du gerade stehst. Der oberste Commit muss der Merge des Changelog-PRs sein:
   ```
   git log --oneline -1
   ```
   (v0.3.1 wurde ohne diesen Blick auf einem veralteten `main` getaggt und enthielt den Fix nicht – siehe CHANGELOG.)
6. **Tag setzen und hochladen:**
   ```
   git tag -a v0.1.0 -m "Silver & Ash 0.1.0 – Walking Skeleton"
   git push origin v0.1.0
   ```
7. **Zuschauen:** Unter *Actions* läuft der Workflow **Release** (ca. 3–5 Minuten). Danach liegt das Release unter *Releases* – mit der `.zip` und automatisch erzeugten Notizen aus den gemergten Pull Requests.
8. **Ausprobieren:** `.zip` herunterladen, entpacken, `SilverAndAsh.Game.exe` starten. Unten rechts muss die Versionsnummer stehen.
9. **Abschließen:** Release-Issue schließen und den **Meilenstein schließen** (*Issues → Milestones → Close*). Claude schreibt die Retro.

## Wenn etwas schiefgeht

- **Workflow rot:** Unter *Actions* den Lauf öffnen, den roten Schritt aufklappen. Der Tag bleibt bestehen; nach der Korrektur (per Pull Request) einen **neuen** Tag mit höherer PATCH-Nummer setzen (z. B. `v0.1.1`). Bestehende Tags werden nicht verschoben.
- **Rot bei „Probleme aus dem Spieltest“:** Es sind noch Issues mit dem Label `spieltest` offen; der Lauf nennt sie. Nach einer Ausnahme (Label `release-ausnahme`) genügt *Re-run jobs*. Nach einer Korrektur im Code braucht es ein neues Tag, siehe oben.
- **Windows warnt beim Start** („Der Computer wurde durch Windows geschützt“): Das passiert bei Programmen ohne digitale Signatur. *Weitere Informationen → Trotzdem ausführen.* Eine Signatur kostet Geld und ist für ein Lernprojekt nicht nötig.

## Wie funktioniert das?

Siehe [`.github/workflows/release.yml`](../.github/workflows/release.yml). Der Workflow startet nur bei einem Tag `v*` und von Hand. Bei Pull Requests läuft er nicht (Entscheidung vom 2026-12-08, Issue #1054: spart CI-Kosten); ein Verpackungsfehler fällt deshalb erst beim Tag oder bei einem Lauf von Hand auf.

**Probe von Hand:** *Actions → Release → „Run workflow“*, als Ref `main`. Der Lauf baut die `.zip`, veröffentlicht aber nichts; die `.zip` liegt im Workflow-Lauf unter *Artifacts* und bleibt dort 3 Tage.

**Achtung:** Wählt man als Ref einen Tag, veröffentlicht der Lauf wie ein Tag-Push und ersetzt die `.zip` eines bestehenden Release.
