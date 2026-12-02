"""Runde 21 (Issue #907): Harmonie- und Dichte-Analyse der Stuecke (Messung, kein Hoerurteil).

Aufruf:  python analyse_r21.py --einzel <etikett> --aus <json>     ein Stueck analysieren (Etiketten: r18b, r19-3, r19-4, r19-5, r20-3, r20-4, r20-5)
         python analyse_r21.py --tabellen <ordner>                  aus den json-Dateien die Markdown-Tabellen schreiben (stdout)
Das Modell liest die echten Ereignislisten der Bauskripte (Motivnoten, Schlagwerk, Bass, Glocken, Akkordplan) nach `B7.setup()`.

Stimmen: Flaeche (Chor-Akkorde, Gewicht >= 0,3), Glocke (klingt 6 s ab Anschlag, Teiltoene bis Pegel 0,15), Motiv (Notenlaenge + 0,34 s Ausklang),
Bass (Stoss 1,1 s, Solo 1,2 s), Kick (0,4 s), Tick (Tick und Geisterschlag), Hi-Hat, Toms.
Reibung = zwei verschiedene Stimmen (Flaecheninterne Intervalle zaehlen nicht), die >= 0,15 s gleichzeitig klingen (Tick: >= 0,03 s) und deren Toene
(auf Halbtoene gerundet) um kleine Sekunde (1), grosse Septime (11) oder Tritonus (6) modulo 12 auseinanderliegen, bei einem Abstand von hoechstens 24 Halbtoenen.
Dazu: Motivtoene auf Schritt 0 und 8 (schwere Zaehlzeit), die nicht im Akkord der Flaeche liegen.
Der Kick (E1, 41,2 Hz fest) wird getrennt als Hinweis gegen den Akkord gerechnet (Klangquelle, bleibt).
"""
import argparse
import json
import math
import os
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

NAMEN = {0: "C", 1: "Cis/Des", 2: "D", 3: "Es", 4: "E", 5: "F", 6: "Fis", 7: "G", 8: "As", 9: "A", 10: "B", 11: "H"}
GLOCKE = [(0.5, 1.0, 6.0), (1.0, 0.9, 5.0), (1.183, 0.55, 3.2), (1.506, 0.45, 2.6), (2.0, 0.5, 2.2), (2.514, 0.3, 1.3), (2.662, 0.28, 1.2), (3.011, 0.2, 0.9), (4.166, 0.12, 0.5)]
VOICES = ["Fläche", "Glocke", "Motiv", "Bass", "Kick", "Tick", "Hi-Hat", "Toms"]
ZUSATZ = ["Glocke", "Motiv", "Bass"]


def nm(m):
    return "%s%d" % (NAMEN[int(round(m)) % 12], int(round(m)) // 12 - 1)


def modell(label):
    """Liefert die Stimmen-Ereignisse als Liste (stimme, t0, t1, [midi...]) und Zusatzdaten."""
    if label != "r18b":
        os.environ["SILVERASH_STUECK"] = label.split("-")[1]
        os.environ["SILVERASH_MODUL"] = "stuecke_r21" if label.startswith("r21") else "stuecke_r20" if label.startswith("r20") else "stuecke_r19"
    import bauen_r3 as R
    import bauen_r6 as B6
    import bauen_r7 as B7
    B7.setup()
    BAR, STEP = R.BAR, R.STEP
    bars, cyc = B7.BARS, B7.CYCLE
    if label == "r18b":
        toms, tick_midi = (40, 35), 69 + 12 * math.log2(235.0 / 440.0)
    else:
        import stuecke_r20 as S20
        import stuecke_r19 as S19
        toms = S19.STUECKE[int(label.split("-")[1])]["toms"]
        hz = S20.TICK_HZ[int(label.split("-")[1])] if label[:3] in ("r20", "r21") else 235.0
        tick_midi = 69 + 12 * math.log2(hz / 440.0)
    ev = []
    # Flaeche
    t = 0
    flaeche = []
    for c in range(bars // cyc):
        for ch, nb in R.PLAN:
            t0, t1 = t * BAR, (t + nb) * BAR
            if B7.W["flaeche"]((t0 + t1) / 2 / BAR) >= 0.3:
                for m in R.CHORDS[ch]:
                    ev.append(("Fläche", t0, t1, [m]))
                flaeche.append((t0, t1, R.CHORDS[ch]))
            t += nb
    # Glocken
    for c in range(bars // cyc):
        for b, m, v in B7.BELLS:
            if (c, b) in B7.BELL_SKIP:
                continue
            t0 = (c * cyc + b) * BAR
            ps = []
            dmax = 0.0
            for r, a, tau in GLOCKE:
                dur = tau * math.log(a / 0.15) if a > 0.15 else 0.0
                if dur > 0.1:
                    ev.append(("Glocke", t0, t0 + min(dur, 6.0), [m + 12 * math.log2(r)]))
                    dmax = max(dmax, min(dur, 6.0))
            ev.append(("GlockeAktiv", t0, t0 + 6.0, [m]))
    # Motiv
    motiv = B6.motiv_notes6()
    ausklang = {"r21-4-a": 1.10, "r21-4-b": 0.80, "r21-4-c": 0.70}.get(label, 0.34)
    if label == "r21-3":                       # Stueck 3 (Basis r19): Motivstimme entfernt
        motiv = []
    for t0, d, m, v in motiv:
        ev.append(("Motiv", t0, t0 + d + ausklang, [m]))
    # Bass
    for t0, name, g in B7.bass_events7():
        if name.startswith("stossA"):
            m, d = R.ROOTS[int(name[6:])] - 12, 1.1
        elif name.startswith("stossB"):
            m, d = R.ROOTS[int(name[6:])] - 12 + 7, 1.1
        else:
            m, d = int(name[2:]), 1.2
        ev.append(("Bass", t0, t0 + d, [m]))
    # Schlagwerk
    dr = B7.drum_events7()
    for t0, name, g in dr:
        if name == "kick":
            ev.append(("Kick", t0, t0 + 0.4, [28]))
        elif name in ("snare", "ghost"):
            ev.append(("Tick", t0, t0 + 0.15, [tick_midi]))
        elif name == "hat":
            ev.append(("Hi-Hat", t0, t0 + 0.1, []))
        elif name in ("tomE", "tomB"):
            ev.append(("Toms", t0, t0 + 0.3, [toms[0] if name == "tomE" else toms[1]]))
    return dict(ev=ev, bars=bars, BAR=BAR, STEP=STEP, flaeche=flaeche, motiv=motiv, tick_midi=tick_midi, toms=list(toms), cyc=cyc)


def analysiere(label):
    M = modell(label)
    ev, BAR, STEP, bars = M["ev"], M["BAR"], M["STEP"], M["bars"]
    flaeche = M["flaeche"]

    def akkord_bei(t):
        for t0, t1, ch in flaeche:
            if t0 <= t < t1:
                return ch
        return None

    # Reibungen
    solo = [e for e in ev if e[0] not in ("Fläche", "GlockeAktiv", "Kick", "Hi-Hat") and e[3]]
    pads = [e for e in ev if e[0] == "Fläche"]
    kicks = [e for e in ev if e[0] == "Kick"]
    paare = {}
    paar_i = [(a, b) for i, a in enumerate(solo) for b in solo[i + 1:] if a[0] != b[0]] + [(a, p) for a in solo for p in pads]
    for a, b in paar_i:
        ov = min(a[2], b[2]) - max(a[1], b[1])
        tick = "Tick" in (a[0], b[0])
        if ov < (0.03 if tick else 0.15):
            continue
        for ma in a[3]:
            for mb in b[3]:
                d = abs(round(ma) - round(mb))
                if d > 24 or d == 0:
                    continue
                iv = d % 12
                if iv in (1, 11, 6):
                    t = max(a[1], b[1])
                    bar = int(t // BAR)
                    key = (a[0], b[0], round(ma), round(mb), {1: "kleine Sekunde", 11: "große Septime", 6: "Tritonus"}[iv])
                    paare.setdefault(key, set()).add(bar)
    # Motiv auf schwerer Zeit
    ausser = []
    for t0, d, m, v in M["motiv"]:
        bar = int(t0 // BAR)
        step = int(round((t0 - bar * BAR) / STEP))
        if step in (0, 8):
            ch = akkord_bei(t0 + 0.01)
            if ch is not None and int(round(m)) % 12 not in {c % 12 for c in ch}:
                ausser.append((bar, step, int(round(m))))
    # Kick (Hinweis)
    kick_hint = {}
    for k in kicks:
        ch = akkord_bei(k[1] + 0.01)
        if ch is None:
            continue
        iv = (28 - ch[0]) % 12
        kick_hint.setdefault(iv, 0)
        kick_hint[iv] += 1
    # Stimmen je Takt
    je_takt = []
    for b in range(bars):
        a, e = b * BAR, (b + 1) * BAR
        act = {}
        for v in VOICES:
            if v == "Glocke":
                act[v] = any(x[0] == "GlockeAktiv" and x[1] < e and x[2] > a for x in ev)
            elif v == "Fläche":
                act[v] = any(x[0] == "Fläche" and x[1] < e and x[2] > a for x in ev)
            else:
                act[v] = any(x[0] == v and x[1] < e and x[2] > a for x in ev)
        n_motiv = sum(1 for t0, d, m, vv in M["motiv"] if a <= t0 < e)
        je_takt.append(dict(bar=b + 1, voices=[v for v in VOICES if act[v]], n=sum(act.values()), zusatz=sum(act[v] for v in ZUSATZ), n_motiv=n_motiv))
    # Zusatzstimmen gleichzeitig je 16tel (Glocke 6 s, Motiv, Bass klingen)
    mx = 0
    schritte_ueber2 = 0
    summe_z = 0
    for b in range(bars):
        for s in range(16):
            t = b * BAR + s * STEP + 0.01
            z = 0
            if any(x[0] == "GlockeAktiv" and x[1] <= t < x[2] for x in ev):
                z += 1
            if any(x[0] == "Motiv" and x[1] <= t < x[2] for x in ev):
                z += 1
            if any(x[0] == "Bass" and x[1] <= t < x[2] for x in ev):
                z += 1
            mx = max(mx, z)
            schritte_ueber2 += z > 2
            summe_z += z
    return dict(label=label, bars=bars, reibungen=[dict(a=k[0], b=k[1], ma=k[2], mb=k[3], iv=k[4], bars=sorted(v)) for k, v in sorted(paare.items(), key=lambda kv: -len(kv[1]))],
                ausser=ausser, kick_hint=kick_hint, je_takt=je_takt, mx=mx, ueber2=schritte_ueber2, z_mittel=summe_z / (bars * 16.0),
                n_motiv_total=len(M["motiv"]), tick_midi=M["tick_midi"], toms=M["toms"])


def tabellen(ordner):
    out = []
    labels = ["r18b", "r19-3", "r21-3", "r20-4", "r21-4-a", "r21-4-b", "r21-4-c", "r20-5", "r21-5"]
    D = {l: json.loads((Path(ordner) / (l + ".json")).read_text(encoding="utf-8")) for l in labels}
    out.append("### Stimmen je Takt (Mittel über alle Takte; Takte mit Motiv: Motivtöne je Takt)\n")
    out.append("| Stück | Takte | Stimmen je Takt (Mittel / größte Zahl) | Zusatzstimmen (Glocke, Motiv, Bass) je Takt, Mittel | gleichzeitig Zusatzstimmen je 16tel: Mittel / höchstens | 16tel mit mehr als 2 Zusatzstimmen | Motivtöne gesamt | Motivtöne je Takt mit Motiv |")
    out.append("|---|---|---|---|---|---|---|---|")
    for l in labels:
        d = D[l]
        jt = d["je_takt"]
        mit = [t for t in jt if t["n_motiv"] > 0]
        out.append("| %s | %d | %.2f / %d | %.2f | %.2f / %d | %d | %d | %.2f |" % (
            l, d["bars"], sum(t["n"] for t in jt) / len(jt), max(t["n"] for t in jt), sum(t["zusatz"] for t in jt) / len(jt), d["z_mittel"], d["mx"], d["ueber2"], d["n_motiv_total"],
            (sum(t["n_motiv"] for t in mit) / len(mit)) if mit else 0))
    out.append("")
    out.append("### Reibungen und Töne außerhalb des Akkords (gleichzeitig klingend, siehe Definition im Kopf von analyse_r21.py)\n")
    out.append("| Stück | Reibungen (verschiedene Paare) | Taktstellen insgesamt | Motivtöne auf schwerer Zeit außerhalb des Akkords | Kick E1 gegen Akkordgrundton (Halbtöne: Anzahl) |")
    out.append("|---|---|---|---|---|")
    for l in labels:
        d = D[l]
        out.append("| %s | %d | %d | %d | %s |" % (l, len(d["reibungen"]), sum(len(r["bars"]) for r in d["reibungen"]), len(d["ausser"]), ", ".join("%d: %d" % (int(k), v) for k, v in sorted(d["kick_hint"].items(), key=lambda kv: int(kv[0])))))
    out.append("")
    for l in labels:
        d = D[l]
        out.append("#### %s: Reibungen (Stimmen, Töne, Intervall, Takte 1-basiert)\n" % l)
        if not d["reibungen"] and not d["ausser"]:
            out.append("keine\n")
            continue
        out.append("| Stimmen | Töne | Intervall | Takte |")
        out.append("|---|---|---|---|")
        for r in d["reibungen"]:
            bs = [b + 1 for b in r["bars"]]
            txt = ",".join(str(x) for x in bs[:14]) + (" ... (%d Takte)" % len(bs) if len(bs) > 14 else "")
            out.append("| %s / %s | %s / %s | %s | %s |" % (r["a"], r["b"], nm(r["ma"]), nm(r["mb"]), r["iv"], txt))
        if d["ausser"]:
            out.append("| Motiv auf schwerer Zeit außerhalb des Akkords | %s | - | %s |" % (", ".join(sorted({nm(m) for _, _, m in d["ausser"]})), ",".join(str(b + 1) + "/" + str(s) for b, s, _ in d["ausser"][:14])))
        out.append("")
    print("\n".join(out))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--einzel")
    ap.add_argument("--aus")
    ap.add_argument("--tabellen")
    ap.add_argument("--alle")
    a = ap.parse_args()
    if a.alle:
        Path(a.alle).mkdir(parents=True, exist_ok=True)
        for l in ["r18b", "r19-3", "r21-3", "r20-4", "r21-4-a", "r21-4-b", "r21-4-c", "r20-5", "r21-5"]:
            subprocess.run([sys.executable, str(HERE / "analyse_r21.py"), "--einzel", l, "--aus", str(Path(a.alle) / (l + ".json"))], check=True)
        return
    if a.einzel:
        d = analysiere(a.einzel)
        Path(a.aus).write_text(json.dumps(d, ensure_ascii=False), encoding="utf-8")
        print(a.einzel, "Reibungen:", len(d["reibungen"]), "ausser:", len(d["ausser"]), "mx:", d["mx"])
        return
    if a.tabellen:
        tabellen(a.tabellen)


if __name__ == "__main__":
    main()
