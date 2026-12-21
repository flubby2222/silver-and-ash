"""Haengt an ein Gegenstandsblatt einen Streifen mit einfarbigen Umrissen an: je Stueck Vorfassung | neu (Issue #1345).
Zeigt ohne Farbe, ob sich die FORM geaendert hat und nicht nur die Textur.

  python tools/models/silhouetten.py --blatt blatt.png --neu <gross-ordner> --alt <gross-ordner-alt> --stuecke HuntersBoots,QuickdrawHolster
Die Bilder heissen <Name>_s.png (Grossansicht 126 x 96 aus kartenbild.py). Das Blatt wird ueberschrieben (--out waehlt anders).
"""
import argparse, importlib.util, os
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("kb", os.path.join(HERE, "kartenbild_blatt.py"))
KB = importlib.util.module_from_spec(spec); spec.loader.exec_module(KB)
LB = KB.LB


def umriss(pfad, z):
    a = LB.read_png(pfad)
    out = np.zeros((96, 126, 4), np.uint8); out[..., :3] = (22, 19, 30); out[..., 3] = 255
    h, w = a.shape[:2]
    y0, x0 = (96 - h) // 2, (126 - w) // 2
    m = a[..., 3] > 0
    sub = out[y0:y0 + h, x0:x0 + w]
    sub[m, :3] = (236, 228, 200)
    return KB.hoch(out, z)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--blatt", required=True); ap.add_argument("--neu", required=True); ap.add_argument("--alt", required=True)
    ap.add_argument("--stuecke", required=True); ap.add_argument("--out", default="")
    A = ap.parse_args()
    blatt = LB.read_png(A.blatt)
    z = 3
    namen = A.stuecke.split(",")
    zeile = 96 * z + 30
    streifen = np.zeros((36 + zeile * len(namen), blatt.shape[1], 4), np.uint8); streifen[..., :3] = (22, 19, 30); streifen[..., 3] = 255
    KB.text(streifen, "UMRISS: VORFASSUNG", 14, 12, KB.BONE, 2)
    KB.text(streifen, "UMRISS: NEU", 14 + 126 * z + 30, 12, KB.BONE, 2)
    for i, n in enumerate(namen):
        y = 36 + i * zeile
        for j, ordner in enumerate((A.alt, A.neu)):
            b = umriss(os.path.join(ordner, n + "_s.png"), z)
            x = 14 + j * (126 * z + 30)
            streifen[y:y + b.shape[0], x:x + b.shape[1]] = b
        KB.text(streifen, n.upper(), 14, y + 96 * z + 6, KB.BONE, 2)
    LB.write_png(A.out or A.blatt, np.vstack([blatt, streifen]))


main()
