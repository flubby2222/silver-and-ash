"""Zerlegt das Bosskampf-Stück boss-r43 in seine Spuren (Issue #1255, Hörprobe der Einzelspuren).

Baut das Stück genau wie `bauen_r43.py` (Variante t43 = boss-r42-a mit Chor-Riser +2 dB) und legt zusätzlich alle Spuren
vor der Mischung ab. Es ändert nichts am Stück; die Mischung muss mit der eingebauten Datei übereinstimmen
(`musik_spuren_proben.py` prüft das).

Aufruf:
  python tools/audio/musik_spuren_bauen.py --quelle <Ordner mit design/ und tools/audio/ des Branchs feat/soundtrack-beat-probe-907>
      --basis <basis120.pkl> --tmp <ordner>
Schreibt <tmp>/spuren43.pkl: Spuren (float32-Listen, Stereo, 68 s) vor der Gesamtverstärkung g_db,
  dazu die Ereignislisten (kick, hat, arp) mit Zeit, Klangname und Pegel.
Die Quelle (bauen_r38 bis bauen_r43, klang_r31 und weitere Bausteine der Hörproben-Runden von Issue #907) liegt nur auf dem
Branch `feat/soundtrack-beat-probe-907` (Commit bae5f350), nicht auf main. Entpacken zum Beispiel mit
  git archive bae5f350 design tools/audio | tar -x -C <quelle>
Die Eingabe --basis (basis120.pkl, die Basisschleife auf 120 BPM) entsteht im ersten Schritt aus demselben Auszug:
  python <quelle>/design/proben/audio/soundtrack-beat-907/runde31/basis31.py <basis120.pkl>
(basis31.py nutzt tools/audio/musik_boss_haendler.py und synth.py aus dem Auszug). Reihenfolge von main aus: 1. Auszug entpacken,
2. basis31.py, 3. dieses Skript (--quelle <quelle> --basis <basis120.pkl> --tmp <ordner>), 4. musik_spuren_proben.py --senken ...
Dauer: einige Minuten (Hall des Chor-Risers in reinem Python); Zwischenstände liegen als pkl in <tmp>/t43.
"""
import argparse
import pickle
import sys
from pathlib import Path


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--quelle", required=True)
    ap.add_argument("--basis", required=True)
    ap.add_argument("--tmp", required=True)
    a = ap.parse_args()
    q = Path(a.quelle) / "design" / "proben" / "audio" / "soundtrack-beat-907"
    for sub in ("runde42", "runde43", "runde39", "runde41"):
        sys.path.insert(0, str(q / sub))
    sys.path.insert(0, str(Path(a.quelle) / "tools" / "audio"))
    import bauen_r42 as R42
    import bauen_r39 as R39
    from synth import n_of

    B = R39.B
    t = Path(a.tmp) / "t43"
    t.mkdir(parents=True, exist_ok=True)
    basis = B.basis_laden(a.basis)
    orig = R42.R38.ereignisse()
    R39.ARP_DB = R42.ARP_DB
    pumpe = R42.pumpe_roh(orig, str(t))
    R42.CHOR_ZIEL_LUFS = R42.CHOR_ZIEL_LUFS + 2.0
    chor = R42.riser_stem(str(t), n_of(B.BARS * B.BAR))
    R42.bauen("a", basis, orig, pumpe, chor, str(t), str(t))
    sd = pickle.loads((t / "stems42-a.pkl").read_bytes())
    # Spuren mit denselben Blenden wie in der Mischung (Einblenden 10 ms, Ausblenden am Schluss), fuer Neumischungen in voller Laenge
    for k in ("kick", "hat", "arp"):
        l, r = list(sd[k][0]), list(sd[k][1])
        R42.R38.blenden(l, r, n_of(B.BARS * B.BAR))
        sd[k + "_blend"] = (l, r)
    # Basis (Bett mit Kick-Absenkung, ohne Schlagwerk) einzeln: kampf_mischen ohne Stimmen
    ev_v = R42.ereignisse_fassung(orig, "a")
    R42.R38.ereignisse = lambda: ev_v
    B.STIMMEN = ()
    L, R, _st, _ev = B.kampf_mischen(3, basis)
    sd["bett"] = (L, R)
    sd["ereignisse"] = {k: [(float(x[0]), str(x[1]), float(x[2])) for x in ev_v[k]] for k in ("kick", "hat", "arp")}
    (Path(a.tmp) / "spuren43.pkl").write_bytes(pickle.dumps(sd))
    print("FERTIG", sorted(sd), flush=True)


if __name__ == "__main__":
    main()
