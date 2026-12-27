# Repository auf privat stellen – Vorbereitung für den 04.01.2027

Zu Issue [#1055](https://github.com/flubby2222/silver-and-ash/issues/1055), Entscheidung des Menschen vom 2026-12-08 in [#968](https://github.com/flubby2222/silver-and-ash/issues/968) („Direkt umstellen“). Die Umstellung, den Tarif und alle Einstellungen macht nur der Mensch. Diese Seite ist die Schritt-Liste dafür und die Entscheidungsvorlage zum Merge-Ablauf.

**Termin:** Umstellung am **04.01.2027**, Vorbereitung bis 03.01.2027 (verlegt am 21.12. auf den 27.12.2026, Kommentare in #968 und #1055, und am 27.12.2026 durch den Menschen auf den 04.01.2027). Am selben Tag ist die Steamworks-Anmeldung geplant ([#1053](https://github.com/flubby2222/silver-and-ash/issues/1053)); **die Umstellung kommt davor**.

**Stand der Recherche: 2026-12-19**, Verfügbarkeit von Rulesets, geschützten Branches und Auto-Merge nachgelesen am 2026-12-22. Das Repository gehört einem persönlichen Konto (Typ *User*), keiner Organisation. Zu jeder Aussage steht die Quelle; **„nicht belegt“** heißt: auf keiner gelesenen GitHub-Seite zu finden, vor dem 04.01.2027 selbst prüfen oder bei GitHub nachsehen.

## Kurzfassung

1. **Der Merge-Ablauf hängt an einem Ruleset** (`main schützen`, Pflicht-Status `Build und Tests`, `review`, `tester`, Auto-Merge). Laut GitHubs Verfügbarkeits-Notizen gibt es Rulesets, geschützte Branches und Auto-Merge auf privaten Repositories ab **GitHub Pro**, auf Free nicht (gelesen am 2026-12-22; der Fließtext der Rulesets-Seite nennt nur Team und Enterprise). **Praktisch bewiesen ist es erst mit Probe-PR und Negativversuch nach dem Wechsel** (Schritt 7).
2. **Secret-Scanning und Push-Schutz fallen bei einem privaten Repository eines persönlichen Kontos weg**, auch mit Pro. Sie gibt es privat nur mit GitHub Secret Protection auf Team oder Enterprise. Ersatz: lokaler Hook (siehe unten).
3. **Actions kosten ab dann Geld:** Bei dem Tempo der letzten 11 Tage rund **7 400 Linux-Minuten im Monat ≈ 44 USD** brutto, abzüglich 18 USD Freibetrag bei Pro ≈ **26 USD**, bei Free (12 USD) ≈ 32 USD. Ohne Budget kann das unbemerkt wachsen: Budget mit „Stop usage“ anlegen (Schritt 2).

## Was sich ändert (mit Quelle)

| Bereich | Wirkung auf privat | Betrifft uns | Quelle |
|---|---|---|---|
| Sterne, Beobachter | „Stars and watchers … will be erased“ | Stand 2026-12-19: 0 Sterne, 0 Beobachter, 0 Forks – nichts geht verloren | [Visibility](https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/managing-repository-settings/setting-repository-visibility) |
| Forks | bestehende öffentliche Forks werden abgetrennt | keine vorhanden | ebd. |
| Pages | auf Free für persönliche Konten werden Seiten abgeschaltet; privat veröffentlichen nur mit Organisation und Enterprise Cloud | Pages ist nicht eingerichtet (API: 404) | ebd.; [Pläne](https://docs.github.com/en/get-started/learning-about-github/githubs-plans) |
| Code-Scanning | „unavailable unless Code Security is enabled“ | nicht eingerichtet (API: „no analysis found“) | Visibility |
| Dependabot | Dependency-Graph und Alarme bleiben, eigene Regeln brauchen Code Security | Sicherheits-Updates sind heute schon aus | Visibility |
| Secret-Scanning, Push-Schutz | privat, persönliches Konto: nur Enterprise Cloud mit Enterprise Managed Users; sonst Secret Protection auf Team/Enterprise. Öffentlich kostenlos | **heute an** (gelesen 2026-12-19); fällt weg | [About secret scanning](https://docs.github.com/en/code-security/secret-scanning/introduction/about-secret-scanning). Ob der Schalter nach dem Wechsel von selbst ausgeht: nicht belegt |
| Geschützte Branches | Pro und Team führen „Protected branches“ unter „Advanced tools in private repositories“; bei Free steht es nicht | betrifft `main` | [Pläne](https://docs.github.com/en/get-started/learning-about-github/githubs-plans) |
| Rulesets („Repository rules“) | Preisseite: Free nur öffentlich, Team enthalten; Pro dort nicht aufgeführt. Rulesets-Seite im Fließtext: „for customers on GitHub Team and GitHub Enterprise“. Die Verfügbarkeits-Notiz derselben Seite: öffentlich mit Free; öffentlich **und privat mit Pro**, Team, Enterprise Cloud (gelesen 2026-12-22) | **unser Schutz von `main` ist ein Ruleset** (kein klassischer Branch-Schutz; `branches/main/protection` liefert 404). Pro reicht laut Notiz; Beweis erst mit Schritt 7 | [Preise](https://github.com/pricing), [About rulesets](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets), [Notiz](https://github.com/github/docs/blob/main/data/reusables/gated-features/repo-rules.md) |
| Ausnahmen für Admins im Ruleset | „Actors may only be added to bypass lists when the repository belongs to an organization“ | unser Ruleset hat eine Ausnahme für die Rolle *Admin* (nur per Pull Request); ob sie auf einem persönlichen Konto weiter wirkt: nicht belegt. Der zitierte Satz steht auf der Seite zum klassischen Branch-Schutz; die Rulesets-Seite nennt Ausnahmen für Rollen wie *repository administrator* ohne diese Einschränkung (gelesen 2026-12-22) | [About protected branches](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches), [About rulesets](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets) |
| Auto-Merge | Verfügbarkeits-Notiz: öffentlich mit Free; öffentlich und privat mit Pro, Team, Enterprise (gelesen 2026-12-22). Der Knopf erscheint nur an PRs, die nicht sofort gemergt werden können (z. B. wegen Pflicht-Status) | auf privat mit Pro vorhanden, mit Free nicht; sinnvoll nur, solange die Pflicht-Status erzwungen werden | [Auto-Merge](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/configuring-pull-request-merges/managing-auto-merge-for-pull-requests-in-your-repository), [Notiz](https://github.com/github/docs/blob/main/data/reusables/gated-features/auto-merge.md) |
| Projects (Board) | Preisseite: Projects bei Free privat enthalten | Das Board ist schon privat (`public: false`) | [Preise](https://github.com/pricing) |
| Wiki | bei Pro/Team privat, bei Free nicht aufgeführt | `has_wiki` ist an, die Doku liegt aber in `docs/` | [Pläne](https://docs.github.com/en/get-started/learning-about-github/githubs-plans) |
| Release-Downloads, Issue-Links | öffentliche Links gehen danach nur noch mit Anmeldung. Die Visibility-Seite sagt dazu nichts (nicht belegt); folgt aber daraus, dass das Repository nicht mehr öffentlich lesbar ist | 16 Releases; Links in Vault und Issues auf `github.com/flubby2222/...` führen für Fremde ins Leere | – |
| Actions-Minuten | Standard-Runner in öffentlichen Repositories kostenlos; privat: Freibetrag Free 12 USD, Pro 18 USD im Monat (als Geldbetrag, nicht als Minuten) | siehe unten | [Actions-Abrechnung](https://docs.github.com/en/billing/concepts/product-billing/github-actions) |
| Artefakt-Speicher | privat: Free 500 MB, Pro 1 GB, danach 0,25 USD je GB und Monat | siehe unten | ebd. |

## Actions-Kosten, grob gerechnet

Gelesen am 2026-12-19 mit `gh api repos/…/actions/runs?created=>=2026-11-19` (die Suche liefert höchstens 1000 Läufe, deshalb reicht sie nur bis 2026-11-25). Dauer je Lauf von Start bis Ende, je Lauf auf volle Minuten aufgerundet. Preise: Linux 0,006 USD/min, Windows 0,010 USD/min (ebd.).

| Zeitraum | Läufe (CI) | Minuten CI (Linux) | Minuten Release (Windows) |
|---|---|---|---|
| 2026-11-25 bis 2026-12-08 | 443 | 1 840 | 633 (Release-Probe je PR, seit #1054 abgeschafft) |
| 2026-12-09 bis 2026-12-19 (11 Tage) | 427 | **2 712** | 0 |

- Hochgerechnet auf 30 Tage mit dem heutigen Ablauf: 2 712 / 11 × 30 ≈ **7 400 Minuten ≈ 44 USD**. Abzüglich Freibetrag: Pro ≈ 26 USD, Free ≈ 32 USD. Mit 2,5-fachem Verbrauch (Vorgabe des Menschen): rund 110 USD brutto.
- Ein Release-Lauf (Tag) kostet nur etwa 5 Windows-Minuten ≈ 0,05 USD; er fällt kaum ins Gewicht.
- **Größter Hebel:** CI läuft auch bei jedem Push auf `main` (223 von 870 Läufen, rund 27 %), obwohl der PR schon mit aktuellem `main` grün war (strikte Pflicht-Status). Den Auslöser `push` zu streichen spart rund ein Viertel. Das ist eine Änderung an `.github/**` und damit ein Leitplanken-PR des Menschen; hier nicht umgesetzt.
- **Eigener Runner** (die eigene Maschine, kostenlos: „self-hosted runners“ sind laut Abrechnungsseite frei) bringt die Kosten nahe 0, braucht aber ein laufendes Gerät und eine Änderung an `ci.yml` (`runs-on`); ein neues Werkzeug heißt Rückfrage beim Menschen. Nicht ausprobiert.
- **Artefakte:** Stand 2026-12-19 liegen 80 Artefakte mit zusammen rund 704 MB (`gh api repos/…/actions/artifacts`), seit #1054 mit 3 Tagen Aufbewahrung. Die 30,2 GB vom 2026-12-08 sind abgelaufen. Das liegt über 500 MB (Free), aber unter 1 GB (Pro). Ob schon vorhandene Artefakte nach der Umstellung zählen, ist nicht belegt. Rechnerisch kosten selbst 5 GB nur etwa 1 USD im Monat. Gelöscht wird nichts ohne ausdrückliches Ja des Menschen.
- Die Abrechnung läuft stündlich nach GB-Stunden; Löschen stoppt künftige Kosten, bereits Angefallenes bleibt auf der Rechnung (Quelle: Actions-Abrechnung).

## Wie der Merge-Ablauf danach aussieht (Entscheidungsvorlage)

Heute: Das Ruleset verlangt `Build und Tests` (CI), `review`, `tester`, mit aktuellem `main` (`strict`), 0 Freigaben, Gesprächsklärung; GitHub merged per Auto-Merge. Die Status `review` und `tester` setzen die Prüf-Sitzungen über die Status-API.

| Weg | Was geht danach | Kosten | Risiko / Haken |
|---|---|---|---|
| **A. GitHub Pro behalten, Ruleset weiter nutzen** | alles wie heute (Ruleset, Pflicht-Status, Auto-Merge) laut GitHubs Verfügbarkeits-Notizen; Beweis erst mit Schritt 7 | Pro: Monatspreis steht auf keiner gelesenen Seite (nicht belegt; unter github.com/settings/billing/plans nachsehen) plus Actions über dem Freibetrag (≈ 26 USD, siehe oben) | Secret-Scanning weg; Admin-Ausnahme im Ruleset evtl. wirkungslos (dann kann der Mensch Leitplanken-PRs nicht an den Status vorbei mergen, braucht sie aber auch nicht, wenn die Status grün sind) |
| **B. Pro, aber klassischer Branch-Schutz statt Ruleset** | Falls das Ruleset auf Pro nicht greift: „Protected branches“ sind für Pro belegt. Pflicht-Status und Auto-Merge dann dort einstellen | wie A | Einstellungen selbst neu anlegen (nur der Mensch); Feinheiten des klassischen Schutzes nicht geprüft |
| **C. Free, kein Schutz, Merge per Skript** | Pflicht-Status nicht erzwingbar, Auto-Merge fehlt. Ersatz: ein Skript, das nur mergt (`gh pr merge --merge`), wenn `statuses` `Build und Tests`, `review`, `tester` auf Erfolg stehen. Das Skript ist Arbeitsregel, keine technische Sperre; ADR 0009 sagt schon, dass „Autor gibt nicht frei“ keine technische Sperre ist | nur Actions (≈ 32 USD, weniger mit weniger CI) | Ein Fehler der Leitung oder ein Handgriff kann an `main` vorbei pushen; `main`-Löschen und Force-Push wären technisch möglich. Wiki weg. Als einzige Variante ohne Monatsgebühr, mit eigenem Runner sogar ≈ 0 |
| **D. Organisation mit Team-Tarif** | Rulesets, Admin-Ausnahmen, Secret Protection (Zusatz) belegt für Team | Team 4 USD je Nutzer und Monat (Preisseite), dazu Actions (Freibetrag 18 USD) und ggf. Secret Protection (Preis nicht gelesen) | Repository muss in die Organisation verschoben werden: neue Adresse, `gh`-Aufrufe, Board (Projekt gehört dem Konto), Hooks und Skripte mit `flubby2222/silver-and-ash` müssen angepasst werden. Größter Aufwand, am 04.01.2027 kaum zu schaffen |
| **E. Erst später privat** | Nichts ändert sich | 0 | Entscheidung vom 2026-12-08 verschiebt sich; die Frist zur Steamworks-Anmeldung am 2027-01-04 ist laut Mensch der Anlass |

**Empfehlung der Leitung:** Greift das Ruleset auf Pro privat, ist **A** der geringste Eingriff. Wenn nicht, **B**. **C** nur, wenn der Mensch bewusst auf technischen Schutz verzichten will. Das ist eine Empfehlung, keine Entscheidung.

## Schritt-Liste

Befehle in Windows PowerShell 5.1, im Ordner `D:\Game`. `gh` ist angemeldet; alle `gh api`-Befehle unten **lesen nur**.

Die Schritte sind für die Wege A und B (Pro) geschrieben. Bei **C** entfallen die Schritte 1, 4 und 5, das Merge-Skript (gibt es noch nicht) müsste vor dem Wechsel gebaut und geprüft sein, und Schritt 7 prüft das Skript statt Auto-Merge. **D** braucht eine eigene Schritt-Liste, bei **E** entfällt alles.

### Vorher (bis 03.01.2027)

**V1. Entscheiden:** Weg A–E von oben. Den Empfang dieser Liste im Chat bestätigen (Abnahmekriterium 1 von #1055). Dazu klären: Was kostet Pro heute (github.com/settings/billing/plans)? Zahlungsdaten nur dort eingeben, nie im Chat.

**V2. Ob das Ruleset auf Pro greift:** Laut GitHubs Verfügbarkeits-Notiz ja (siehe oben). Am eigenen Repository beweisen lässt es sich vorab nicht; der Beweis ist der Probe-PR mit Negativversuch (Schritt 7) nach dem Wechsel. Wer vorher Gewissheit will, legt ein leeres privates Test-Repository an und probiert dort Pro mit einem Ruleset; Konto, Repository und Tarif sind Sache des Menschen.

**V3. Sicherung:** Der Rückweg stützt sich auf eine Kopie der Regeln.
```powershell
# Sicherung inklusive Rulesets (liest GitHub nur); ohne -ExecutionPolicy Bypass lädt Windows PowerShell das Skript hier nicht
powershell -NoProfile -ExecutionPolicy Bypass -File tools\datensicherung.ps1   # Standardziel G:\Backup-SilverAndAsh, anderes Laufwerk mit -Ziel
# oder nur das Ruleset einzeln:
gh api repos/flubby2222/silver-and-ash/rulesets/26977656 | Out-File -Encoding utf8 ruleset-main-2026-12-26.json
```
Prüfung: Die Datei enthält `"Build und Tests"`, `"review"`, `"tester"`. (Die Skripte sind hier nicht ausgeführt worden.)

**V4. Ruhiger Zustand:** keine offenen PRs (`gh pr list --repo flubby2222/silver-and-ash --state open`), keine Code-Sitzung läuft. Das CI-Spar-Issue [#1054](https://github.com/flubby2222/silver-and-ash/issues/1054) ist seit 2026-12-08 geschlossen (Abnahmekriterium 2 von #1055 erfüllt).

**V5. Ersatz für Secret-Scanning:** Leitung macht daraus ein Issue (lokaler Hook, der vor dem Push nach Schlüsselmustern sucht; Hooks liegen unter `.claude/hooks/`, also Leitplanken-PR); am 2026-12-22 war noch keines angelegt. Ist der Hook bis zum Wechsel nicht gemergt, prüft ab Schritt 3 nichts mehr auf Geheimnisse; dann entscheidet der Mensch, ob er das so lange hinnimmt. Wichtig: Alles, was bis heute öffentlich war, ist schon gelesen worden. Ein einmal veröffentlichtes Geheimnis wird durch „privat“ nicht sicher; es müsste widerrufen werden. Bisher ist nichts bekannt.

**V6. Stellen im Repository, die „öffentlich“ voraussetzen:** nach der Umstellung ändern, jeweils eigener PR.

| Stelle | Text heute | Art des PR |
|---|---|---|
| `CLAUDE.md`, Abschnitte *Umgebung* und *Design* | „Repository … ist öffentlich.“, „das öffentliche Repository vergisst nichts“ | Leitplanken-PR (nur der Mensch merged) |
| `.claude/agents/effektdesigner.md` | „Das Repository ist öffentlich, und nur so ist die Herkunft … eindeutig“ | Leitplanken-PR |
| `.claude/agents/grafikdesigner.md` | ähnlich (Zeile 25) | Leitplanken-PR |
| `docs/entscheidungen/0009-…md` (Zeile 65), `0013-…md` (offener Punkt „öffentliches Repository bei einem Kaufspiel“) | Hintergrund | Leitplanken-PR; ggf. neuer ADR statt Änderung |
| `README.md` Zeile 55, `LICENSE` Zeile 3 | „Der Code ist öffentlich einsehbar …“, „publicly visible“ | normaler PR (rechtlicher Text: der Mensch entscheidet die Fassung) |
| Vault `D:\Obsidian\Gamedev` und Issues | Links auf `github.com/flubby2222/…` | gehen nur noch angemeldet; nichts zu ändern |

### Am 04.01.2027

**1. Tarif:** github.com/settings/billing/plans → **Pro** wählen und bezahlen (nur der Mensch). Prüfung: in den Kontoeinstellungen steht der neue Tarif.
Rückweg: im selben Menü zurück auf Free; geschützte Branches/Rulesets privat hören dann auf zu greifen (nicht belegt, wie sich das Ruleset verhält).

**2. Budget für Actions:** github.com/settings/billing → *Budgets and alerts* → *New budget* → *Product-level budget* → **Actions** → Betrag eintragen (Vorschlag: 40 USD) → **„Stop usage when budget limit is reached“** → *Receive budget threshold alerts* → *Create budget* (Quelle: [Budgets einrichten](https://docs.github.com/en/billing/how-tos/set-up-budgets); Menüpfad laut Seite, nicht selbst durchgeklickt). Ohne den Haken gibt es nur eine E-Mail, kein Stopp. Ein Budget zählt erst ab Anlage. Folge von „Stop usage“: Ist das Budget erreicht, läuft keine CI mehr, und weil `Build und Tests` Pflicht ist, merged dann nichts, bis das Budget erhöht wird oder der neue Abrechnungsmonat beginnt.
Prüfung: Das Budget steht in der Liste. Rückweg: Budget löschen oder ändern.

**3. Auf privat stellen:** Direkt davor V4 noch einmal prüfen (seit dem 03.01.2027 kann ein PR dazugekommen sein). Dann: Repository → *Settings* → *General* → ganz unten *Danger Zone* → *Change repository visibility* → *Make private* → Name des Repositories eintippen. Die genaue Beschriftung hat sich nicht prüfen lassen.
Prüfung:
```powershell
gh api repos/flubby2222/silver-and-ash --jq '{private,visibility,allow_auto_merge}'
# Erwartet: private=true, visibility="private", allow_auto_merge=true
```
Rückweg: dieselbe Stelle, *Make public*. Sterne (0) und Forks (0) gehen nicht verloren, weil es keine gibt. Ob Secret-Scanning/Push-Schutz danach von selbst wieder an sind, ist nicht belegt.

**4. Schutz von `main` prüfen:**
```powershell
gh api repos/flubby2222/silver-and-ash/rulesets --jq '.[] | {name,enforcement}'
gh api repos/flubby2222/silver-and-ash/rulesets/26977656 --jq '.rules[] | .type'
# Erwartet: enforcement "active"; Regeln deletion, non_fast_forward, pull_request, required_status_checks
```
Fehlt das Ruleset, steht es auf `disabled`, oder zeigt *Settings → Rules* einen Tarif-Hinweis: Weg B (klassischer Branch-Schutz, *Settings → Branches → Add branch ruleset/protection rule*: „Require status checks to pass“ mit `Build und Tests`, `review`, `tester`, „Require branches to be up to date“) oder Weg C.

**5. Auto-Merge-Schalter:** *Settings → General → Pull Requests → Allow auto-merge* muss an sein (heute an, siehe Befehl in Schritt 3).

**6. Secret-Scanning:** *Settings → Advanced Security* ansehen und festhalten, was dort steht (an/aus/nicht verfügbar). Eintrag in Issue #1055.
```powershell
gh api repos/flubby2222/silver-and-ash --jq .security_and_analysis
```

**7. Probe-PR durch den ganzen Ablauf** (Abnahmekriterium 3 von #1055). Damit der Probe-PR **kein Leitplanken-PR** ist und die Prüfung der Klasse *niedrig* bekommt, ändert er nur eine Doku-Datei: im Abschnitt *Protokoll der Umstellung* unten die Zeilen der erledigten Schritte ausfüllen und bei „Probe-PR“ das Datum eintragen.
```powershell
git -C D:/Game fetch origin
git -C D:/Game worktree add -b docs/probe-pr-privat D:/Game/.claude/worktrees/docs-probe origin/main
# Zeile im Protokoll unten ergänzen, dann:
git -C D:/Game/.claude/worktrees/docs-probe commit -am "docs: Probe-PR nach Umstellung auf privat (#1055)"
git -C D:/Game/.claude/worktrees/docs-probe push -u origin docs/probe-pr-privat
gh pr create --repo flubby2222/silver-and-ash --base main --head docs/probe-pr-privat --title "docs: Probe-PR nach Umstellung auf privat" --body-file <Textdatei>
gh pr merge <Nr> --repo flubby2222/silver-and-ash --auto --merge
```
Die Leitung startet Reviewer und Tester für diesen PR (Klasse *niedrig*: eine Sonnet-Sitzung setzt beide Status). Beobachten:
```powershell
gh pr checks <Nr> --repo flubby2222/silver-and-ash
gh pr view <Nr> --repo flubby2222/silver-and-ash --json state,mergeStateStatus,autoMergeRequest,mergedAt
```
Bestanden, wenn: (a) der Knopf für Auto-Merge verfügbar ist, (b) der PR **nicht** vor `review` und `tester` merged, (c) er danach von selbst gemergt wird, (d) `mergedAt` gesetzt ist. Zusätzlich ein **Negativversuch**: einen weiteren Doku-PR ohne `review`-Status öffnen und, **sobald `Build und Tests` grün ist** (vorher ist er ohnehin `BLOCKED`), prüfen, dass `mergeStateStatus` `BLOCKED` bleibt – nur das beweist, dass die Pflicht-Status erzwungen werden. Für diesen PR kein `gh pr merge`; danach ohne Merge schließen (`gh pr close <Nr2> --repo flubby2222/silver-and-ash`). Danach `git pull` und `tools/pr-nachziehen.ps1`.
Rückweg bei Fehlschlag: Weg B oder C aus der Vorlage; dem Menschen melden (Abweichung ist laut #1055 zulässig, wenn gemeldet).

**8. Aufräumen:** Folge-Issues für V6 (und für V5, falls noch keines besteht) anlegen lassen, Karte im Board bewegen, Ergebnis von Probe-PR und Negativversuch in #1055 eintragen (das Protokoll unten trägt der nächste Doku-PR nach); Issue schließen nach Bestätigung des Menschen.

## Protokoll der Umstellung

Vom Menschen oder der Leitung am 04.01.2027 auszufüllen.

| Datum | Schritt | Ergebnis |
|---|---|---|
| 2026-12-19 | Vorbereitung (diese Seite), nur gelesen | Ruleset `main schützen` aktiv, Secret-Scanning und Push-Schutz an, 0 Sterne/Forks, 80 Artefakte ≈ 704 MB |
| | Tarif | |
| | Budget | |
| | Sichtbarkeit privat | |
| | Ruleset danach | |
| | Probe-PR (Nr., Ergebnis) | |
| | Negativversuch ohne `review` | |

## Quellen (gelesen am 2026-12-19)

- Actions-Abrechnung: https://docs.github.com/en/billing/concepts/product-billing/github-actions
- Budgets: https://docs.github.com/en/billing/concepts/budgets-and-alerts, https://docs.github.com/en/billing/how-tos/set-up-budgets
- Pläne: https://docs.github.com/en/get-started/learning-about-github/githubs-plans
- Preise: https://github.com/pricing (Pro dort nicht aufgeführt)
- Sichtbarkeit ändern: https://docs.github.com/en/repositories/managing-your-repositorys-settings-and-features/managing-repository-settings/setting-repository-visibility
- Rulesets: https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets
- Geschützte Branches: https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches
- Auto-Merge: https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/configuring-pull-request-merges/managing-auto-merge-for-pull-requests-in-your-repository
- Secret-Scanning: https://docs.github.com/en/code-security/secret-scanning/introduction/about-secret-scanning
- Verfügbarkeits-Notizen aus GitHubs Doku-Quelltext (gelesen am 2026-12-22): https://github.com/github/docs/tree/main/data/reusables/gated-features (`repo-rules.md`, `auto-merge.md`, `protected-branches.md`)

**Nicht belegt:** Monatspreis von Pro; Admin-Ausnahmen im Ruleset für ein privates Repository eines persönlichen Kontos; Verhalten bestehender Artefakte und des Secret-Scanning-Schalters beim Wechsel; Preis von Secret Protection; genaue Beschriftungen der Knöpfe in der Oberfläche.
