"""Runde 43 (Issue #907): boss-r42-a mit dem Chor-Riser (samt Hallfahne) genau 2,0 dB lauter.
Urteil Runde 42: Fassung a, Chor-Riser "so 2 dB lauter", Drop "passt so". Alles andere bleibt sample-gleich zu r42-a.
Methode: bauen_r42.bauen() per Monkeypatch mit CHOR_ZIEL_LUFS = -24,9 + 2,0 = -22,9 (Fenster 28-32 s, roh). Der Chor-Stem wird in
bauen_r42 als Ganzes (Riser + Hallfahne) mit einem Gewinn skaliert, also ist die Hallfahne um denselben Wert lauter.
Zur Gegenprobe wird r42-a in einem zweiten Temp-Unterordner mit unveraendertem Ziel (-24,9) neu gebaut (Referenz fuer pruefen_r43.py).
Aufruf: python bauen_r43.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl>
  <tmp>/t43 und <tmp>/t42 muessen pumpe42.pkl und riser42.pkl enthalten (sonst werden sie neu gerechnet).
Schreibt <aus>/boss-r43.ogg (+png); <tmp>/t43/stems42-a.pkl, info42-a.json; <tmp>/t42/stems42-a.pkl, info42-a.json (Referenz r42-a).
"""
import argparse
import shutil
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde42"))
sys.path.insert(0, str(HERE.parent / "runde39"))
sys.path.insert(0, str(HERE.parent / "runde41"))
import bauen_r42 as R42  # noqa: E402
import bauen_r39 as R39  # noqa: E402

B = R39.B
DELTA_DB = 2.0
ZIEL_R42 = R42.CHOR_ZIEL_LUFS      # -24,9
ZIEL_R43 = ZIEL_R42 + DELTA_DB     # -22,9


def lauf(ziel, tmp, aus, basis, orig, pumpe):
    R42.CHOR_ZIEL_LUFS = ziel
    chor = R42.riser_stem(str(tmp), R42.n_of(B.BARS * B.BAR))
    R42.bauen("a", basis, orig, pumpe, chor, str(aus), str(tmp))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    a = ap.parse_args()
    tmp, aus = Path(a.tmp), Path(a.aus)
    aus.mkdir(parents=True, exist_ok=True)
    basis = B.basis_laden(a.basis)
    orig = R42.R38.ereignisse()
    R39.ARP_DB = R42.ARP_DB
    for sub, ziel in (("t42", ZIEL_R42), ("t43", ZIEL_R43)):
        t = tmp / sub
        pumpe = R42.pumpe_roh(orig, str(t))
        lauf(ziel, t, t, basis, orig, pumpe)      # Ogg der Referenz bleibt im Temp-Ordner
        print("fertig", sub, flush=True)
    shutil.copy(tmp / "t43" / "boss-r42-a.ogg", aus / "boss-r43.ogg")
    shutil.copy(tmp / "t43" / "boss-r42-a.png", aus / "boss-r43.png")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
