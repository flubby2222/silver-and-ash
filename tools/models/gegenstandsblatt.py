"""Beschriftetes Blatt zu den Gegenstands-Modellen (Issue #1345, Teil 2).

Je Stueck eine Zeile: links das Modell gross aus schraeger Sicht | das Kartenbild in der Karte (Stufenfarbe des Gegenstands)
| das heutige HUD-Zeichen (icon_*) zum Vergleich. Die schraege Sicht rendert kartenbild.py mit --tabelle <ansichten.json>
(Groesse 126x96); die Kartenbilder mit der normalen Tabelle.

  python tools/models/gegenstandsblatt.py --bilder <ordner> --gross <ordner> --foto <equipment-rifle-screen.png> --out blatt.png
      --stuecke HuntersBoots:icon_boots:common,IronFlask:icon_flask:common
"""
import argparse, importlib.util, json, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("kb", os.path.join(HERE, "kartenbild_blatt.py"))
KB = importlib.util.module_from_spec(spec); spec.loader.exec_module(KB)
LB = KB.LB
STUFEN = {"common": (84, 140, 72), "rare": (64, 112, 190), "epic": (128, 72, 176), "legendary": (214, 120, 40),
          "vampiric": (150, 20, 30)}


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--bilder", required=True); ap.add_argument("--gross", required=True)
    ap.add_argument("--foto", required=True); ap.add_argument("--out", required=True)
    ap.add_argument("--alt", default="", help="Ordner mit der Vorfassung (<Name>.png, Kartenbild); kommt als vierte Spalte")
    ap.add_argument("--stuecke", required=True, help="Name:icon_teil:stufe,...")
    ap.add_argument("--hud", default=os.path.join(KB.REPO, "assets", "hud", "hud_parts"))
    A = ap.parse_args()
    foto = LB.read_png(A.foto)
    atlas = LB.read_png(A.hud + ".png"); teile = json.load(open(A.hud + ".json"))["parts"]
    x0, y0, x1, y1 = KB.fenster_im_foto(foto)
    fw, fh = x1 - x0, y1 - y0
    W, H, Z = 126, 44, 3
    liste = [s.split(":") for s in A.stuecke.split(",")]
    zeile_h = 96 * Z + 30
    breite = 126 * Z + 215 * 2 + 126 * Z + 4 * 14 + (215 * 2 + 14 if A.alt else 0)
    sheet = np.zeros((len(liste) * zeile_h + 36, breite, 4), np.uint8); sheet[..., :3] = (22, 19, 30); sheet[..., 3] = 255
    KB.text(sheet, "MODELL (SCHRAEG)", 14, 12, KB.BONE, 2)
    KB.text(sheet, "NEU IN DER KARTE", 14 + 126 * Z + 14, 12, KB.BONE, 2)
    KB.text(sheet, "HEUTE: HUD-ZEICHEN", 14 + 126 * Z + 14 + 430 + 14, 12, KB.BONE, 2)
    if A.alt:
        KB.text(sheet, "VORFASSUNG", 14 + 126 * Z * 2 + 430 + 3 * 14, 12, KB.BONE, 2)
    for i, (name, teil, stufe_n) in enumerate(liste):
        stufe = STUFEN[stufe_n]
        y = 36 + i * zeile_h
        gross = KB.grund(126, 96, stufe)
        g = LB.read_png(os.path.join(A.gross, name + "_s.png"))
        KB.drauf(gross, g, (126 - g.shape[1]) // 2, (96 - g.shape[0]) // 2)
        neu = LB.read_png(os.path.join(A.bilder, name + ".png"))
        fenster = KB.grund(W, H, stufe); KB.drauf(fenster, neu, (W - neu.shape[1]) // 2, (H - neu.shape[0]) // 2)
        karte = foto[152:270, 10:225].copy()
        karte[y0 - 152:y1 - 152, x0 - 10:x1 - 10] = KB.strecken(fenster, fw, fh)
        heute = KB.hoch(KB.heutiges_zeichen(atlas, teile, teil, W, H, stufe), Z)
        x = 14
        spalten = [KB.hoch(gross, Z), KB.hoch(karte, 2), heute]
        if A.alt:
            alt = LB.read_png(os.path.join(A.alt, name + ".png"))
            fa = KB.grund(W, H, stufe); KB.drauf(fa, alt, (W - alt.shape[1]) // 2, (H - alt.shape[0]) // 2)
            ka = foto[152:270, 10:225].copy()
            ka[y0 - 152:y1 - 152, x0 - 10:x1 - 10] = KB.strecken(fa, fw, fh)
            spalten.append(KB.hoch(ka, 2))
        for bild in spalten:
            sheet[y:y + bild.shape[0], x:x + bild.shape[1]] = bild
            x += bild.shape[1] + 14
        KB.text(sheet, name.upper(), 14, y + 96 * Z + 6, KB.BONE, 2)
    LB.write_png(A.out, sheet)
    print("Blatt", A.out, sheet.shape[1], "x", sheet.shape[0])


main()
