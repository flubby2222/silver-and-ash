"""Erzeugt die Zeittabellen (Markdown) aus r2_kiste_zeit.py: python -I -X utf8 r2_tabelle.py > tabellen.md"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import r2_kiste_zeit as Z

FARBE = ["grün", "blau", "lila", "orange", "rot"]


def s(t):
    return "%d (%.2f s)" % (t, t / 60)


print("### Gemeinsamer Anfang (alle Stufen)\n")
print("| Phase | Beginn | Dauer | Was sich bewegt |\n|---|---|---|---|")
print("| Knacken | 0 | %d | Deckel hebt 1,4 Grad und fällt zurück (ease-in), Kiste zuckt 3 mm; kein Licht |" % Z.KNACK_END)
print("| Aufbruch | %d | %d | Deckel auf %d Grad (ease-out), blasses warmes Licht im Spalt steigt auf 55 %% (Leuchtfläche der Kiste glimmt) |" % (Z.KNACK_END, Z.AUF_END - Z.KNACK_END, Z.AUF))
print("| Warten | %d | %d | Deckel zittert ±0,3 Grad, Licht gleichmäßig |" % (Z.AUF_END, Z.ts(1) - Z.PREP - Z.AUF_END))
print()
print("### Die fünf Schläge (gleiche Ticks in allen Stufen)\n")
print("Stufe s hat s Schläge; der letzte ist die Enthüllung. Innehalten = 12 Ticks vor dem Ruck.\n")
print("| Schlag | Farbe | Innehalten ab | Ruck bei | Stärke Zwischenschlag | Stärke als Enthüllung | Deckel danach (Zwischenschlag) |")
print("|---|---|---|---|---|---|---|")
for k in range(1, 6):
    print("| %d | %s | %d | %d (%.2f s) | %s | %.2f | %s |" % (k, FARBE[k - 1], Z.ts(k) - Z.PREP, Z.ts(k), Z.ts(k) / 60,
                                                         ("%.2f" % Z.S_MID[k]) if k < 5 else "–", Z.S_REV[k], ("%d Grad" % Z.REST[k]) if k < 5 else "–"))
print()
print("### Ablauf eines Zwischenschlags (k = 1 bis 4)\n")
print("| Phase | Tick relativ zum Ruck | Dauer | Was sich bewegt |\n|---|---|---|---|")
print("| Innehalten | -12 | 12 | Licht sinkt in 5 Ticks auf 12 %% (ease-in-out); Deckel duckt sich um 5 Grad × Stärke (6 Ticks); Kiste staucht um 3 %% × Stärke (nach und nach, bis zum Ruck); leises Zittern wächst |")
print("| Ruck | 0 | 14 | Kiste springt (Höhe 1,2 cm + 2,8 cm × Stärke, 14 Ticks), streckt sich beim Abstoßen; Deckel federt zum neuen Winkel (gedämpfte Schwingung, Periode 14 Ticks, klingt in etwa 30 Ticks aus, Überschwingen bis rund 5 Grad); Lichtstoß in der neuen Farbe |")
print("| Landung | 14 | 8 | Kiste landet und federt (Stauchen 60 %% der Vorbereitung, 8 Ticks Periode); Staubwolke am Boden (ab Schlag 2) |")
print("| Nachbeben | 0 bis 54 | | Kiste bebt (3 mm + 8 mm × Stärke, klingt in 7 Ticks ab), danach leises Zittern (≈ 1 mm × k) bis zum nächsten Innehalten; Licht hält die neue Farbe mit ±10 %% Puls |")
print()
print("### Ablauf der Enthüllung (letzter Schlag der Stufe)\n")
print("| Phase | Tick relativ zum Ruck | Dauer | Was sich bewegt |\n|---|---|---|---|")
print("| Zuschlagen | -12 | 8 | Deckel schlägt in 8 Ticks von seinem Winkel auf 5 Grad zu (ease-in, am Ende schnell); Licht aus; Kiste staucht um 4,5 %% × Stärke |")
print("| Anschlag-Prellen | -4 | 4 | Deckel prellt 1,8 Grad hoch und zurück, Kiste zuckt 4 mm |")
print("| Ruck (Enthüllung) | 0 | 18 | Kiste springt (2 cm + 3 cm × Stärke), Lichtstoß in der EIGENEN Farbe (Spitze 1,3 + 1,5 × Stärke, in 9 Ticks abgeklungen, die ersten Ticks mit 35 %% Weiß); Deckel schwingt in 18 Ticks auf 113 Grad (schneller Start: 45 %% ease-in-out, 55 %% ease-out); Funkenstoß, Ringe, Säule, Staub (siehe Effekttabelle) |")
print("| Anschlag | 18 | 10 | Deckel pendelt von 113 auf 106 Grad (gedämpft, Periode 14 Ticks) |")
print("| Stück steigt | 18 | %d | Stück 25 bis 100 %% Größe, steigt von der Kistenkante auf %.2f m mit kleinem Überschwingen (+5 cm, ease-out), 540 Grad Drehung; folgt Sprung und Stauchung der Kiste; neues Stück dunkel gefiltert |" % (Z.RISE_DUR, Z.HOVER_Y))
print("| Schweben | 46 | offen | holbar (F); Wippen ±1,2 cm (Periode 2 s), 30 Grad/s; Welt läuft weiter |")
print("| Neues Stück: Drehung | 46 | %d | Zusatzdrehung 360 Grad (ease-in-out) |" % Z.TURN_DUR)
print("| Neues Stück: Scherben | 76 | %d | Filter platzt in %d große Scherben (Platzhalter, 13 cm), fliegen 0,7 bis 1,4 m/s auseinander, fallen, bleiben liegen, schrumpfen in den letzten 12 Ticks; Stück zeigt seine echten Farben |" % (Z.BURST_DUR, Z.SHARD_N))
print()
for st in range(1, 6):
    T = Z.total(st)
    print("### Stufe %d: %s (%d Ticks = %.2f s bis das Stück schwebt)\n" % (st, Z.TIER_NAMES[st - 1], T, T / 60))
    print("| Phase | Tick | Dauer | Inhalt |\n|---|---|---|---|")
    print("| Knacken, Aufbruch, Warten | 0 | %d | wie oben |" % (Z.ts(1) - Z.PREP))
    for k in range(1, st + 1):
        if k < st:
            print("| Schlag %d (%s) | %d | 54 | Innehalten ab %d, Ruck bei %d, Deckel danach %d Grad, Stärke %.2f |" % (k, FARBE[k - 1], Z.ts(k) - Z.PREP, Z.ts(k) - Z.PREP, Z.ts(k), Z.REST[k], Z.S_MID[k]))
        else:
            print("| **Enthüllung (Schlag %d, %s)** | %d | %d | Zuschlagen ab %d, Ruck bei %d, Deckel 113 auf 106 Grad, Stärke %.2f |" % (k, FARBE[k - 1], Z.ts(k) - Z.PREP, Z.C_DUR + Z.D_DUR + Z.PREP, Z.ts(k) - Z.PREP, Z.ts(k), Z.S_REV[st]))
    print("| Stück steigt | %d | %d | siehe oben |" % (Z.ts(st) + Z.C_DUR, Z.RISE_DUR))
    print("| Schweben | %d | offen | |" % T)
    print("| Neu: Drehung / Scherben | %d / %d | %d / %d | |" % (T, Z.burst_tick(st), Z.TURN_DUR, Z.BURST_DUR))
    print()
print("### Effekttabelle (Einsatz, Dauer, Stärke je Effekt; Farbe = Farbe des Schlags)\n")
print("Platzhalter im Film: harte Würfel und Dreiecke; die echten Effekte baut der Effektdesigner.\n")
print("| Effekt | Wann (Tick, ab Ruck) | Dauer (Ticks) | Menge / Stärke | Stufen |")
print("|---|---|---|---|---|")
print("| Lichtstoß | 0 | 9 (Abklingen), dann Halten | Spitze 1,1 + 1,2 × Stärke (Zwischenschlag), 1,3 + 1,5 × Stärke (Enthüllung); Halten 0,8 bzw. 1,0; erste Ticks 35 %% Weiß | alle Schläge |")
print("| Lichtdunkel | -12 | 5 | Licht fällt auf 12 %% (Zwischenschlag) bzw. 0 (Enthüllung) | alle Schläge |")
print("| Funkenstoß | 0 bis 8 (Streuung) | 30 bis 52 je Funke | Zwischenschlag %s Funken, Enthüllung %s | alle |" % ("/".join(str(Z.SPARKS_MID[k]) for k in range(1, 5)), "/".join(str(Z.SPARKS_REV[k]) for k in range(1, 6))))
print("| Staub am Boden | 14 | 26 | 8 + 14 × Stärke graue Funken steigen 0,4 m | ab Schlag 2 (auch Enthüllung) |")
print("| Bodenring | 2 | 30 (Zwischen) / 38 (Enthüllung) | 24 Punkte, Radius 0,5 bis 0,9–1,5 m; Enthüllung: 1 Ring (Stufe 1, 2), 2 Ringe (ab 3, 7 Ticks versetzt), 3 Ringe (Stufe 5) | Zwischenschlag ab Schlag 2 |")
print("| Lichtsäule | 0 | 22 (Zwischen) / 34 (Enthüllung) | 7 Zellen (Zwischenschlag ab 3, Enthüllung Stufe 2), 14 Zellen (Enthüllung ab Stufe 3) | |")
print("| Kistenbeben | 0 | 7 (Abklingen) | 3 mm + 8 mm × Stärke | alle Schläge |")
print("| Kistensprung | 0 | 14 + 8 (Landung) | Zwischenschlag 1,2 cm + 2,8 cm × Stärke, Enthüllung 2 cm + 3 cm × Stärke | alle Schläge |")
print("| Kreisende Funken | Schweben | bis zum Holen | 4 (Legendary), 5 (Vampiric), Radius 0,3 m | ab Stufe 4 |")
print("| Herzschlag-Licht | Schweben | Periode 54 | 0,85 bis 1,2 | Stufe 5 |")
print()
print("### Aufblitzen der Gegenstände (Nachtrag: keine Rolle, feste Stelle, harter Wechsel)\n")
print("Ein ganzes Gegenstands-Modell erscheint an fester Stelle über der Kiste (Mitte %.2f m hoch, %.2f m vor der Kistenmitte, 40 cm lang) und wird hart vom nächsten ersetzt; dabei schwillt jedes neue Modell in %d Ticks von 130 auf 100 %% ab und dreht sich 7 Grad je Tick. Nicht freigeschaltete (Platzhalter-Indizes %s) sind schwarze Silhouetten ohne Licht; ist der Fund neu, ist auch Index 0 (der Fund) schwarz. Die Folge beginnt bei Tick %d, wird zum Ende hin langsamer (Abstand %d bis %d Ticks, quadratisch ansteigend), jeder Schlag bekommt auf seinem Ruck-Tick einen eigenen Blitz, der **letzte Blitz ist der Fund (Index 0)** und steht %d Ticks, bis das Zuschlagen vor der Enthüllung beginnt (Ende der Folge = Ruck minus %d). Danach steigt der Fund wie bisher aus der Kiste und schwebt.\n" % (Z.FL_Y, Z.FL_Z, Z.FL_POP, sorted(Z.FL_BLACK), Z.FL0, Z.FL_IV0, Z.FL_IV1, Z.FL_HOLD, Z.PREP))
print("| Stufe | Beginn | Ende | Zahl der Blitze | Abstände (erste / letzte) | Fund steht ab | Blitze auf den Schlägen (Ticks) |\n|---|---|---|---|---|---|---|")
for st in range(1, 6):
    f = Z.flash_starts(st)
    ab = [f[i + 1][0] - f[i][0] for i in range(len(f) - 1)]
    print("| %s | %d | %d | %d | %d / %d | %d | %s |" % (Z.TIER_NAMES[st - 1], Z.FL0, Z.flash_end(st), len(f), ab[0], ab[-1], f[-1][0], ", ".join(str(Z.ts(k)) for k in range(1, st))or "–"))
print()
print("Folge der Blitze (Starttick:Index, 0 = Fund), Vampiric:\n")
print(", ".join("%d:%d" % x for x in Z.flash_starts(5)))
print()
