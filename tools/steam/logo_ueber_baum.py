"""Logo mittig ueber den Baum: schreibt in die Zuschnitt-Tabelle eine Variante, in der die x-Lage des Logos aus dem Stammfuss
des Baums folgt (szene-<ansicht>.json, Feld baum_fuss_x, von key-art-9/szene.py geschrieben).

Aufruf (normales Python, ohne Blender):
  python tools/steam/logo_ueber_baum.py --dir <Ordner mit szene-*.json> --tabelle <ausschnitte.json> --variante l9g \
      [--basis l2b] [--rand 0.02]

Je Format mit Logo (header, kapsel_klein, main): logo.mitte_x = Stammfuss im Ausschnitt. Ragt das Logo dann aus dem Bild, wird die Mitte
nach innen geschoben und das Format gemeldet; die Meldung sagt, um wie viele Pixel des Masters der Baum nach innen muesste
(Entscheidung der Leitung: den Baum nach innen setzen, nicht das Logo verschieben). Formate ohne Baum in der Ansicht (lib) behalten das
Logo der Basis-Variante.
"""
import argparse
import json
import os

LOGO_FORMATE = ("header", "kapsel_klein", "main")


def main():
    p = argparse.ArgumentParser()
    p.add_argument("--dir", required=True)
    p.add_argument("--tabelle", required=True)
    p.add_argument("--variante", required=True)
    p.add_argument("--basis", default="l2b")
    p.add_argument("--rand", type=float, default=0.02, help="Mindestabstand des Logos zum Bildrand als Anteil der Formatbreite")
    p.add_argument("--hoehe", action="append", default=[], metavar="FORMAT=Y", help="Logo-Mitte y (Anteil der Formathoehe) setzen, z. B. header=0.86")
    p.add_argument("--ansicht-hero", default="kopf", help="Ansicht, aus der das Format hero geschnitten wird")
    a = p.parse_args()
    tab = json.load(open(a.tabelle, encoding="utf-8"))
    basis = tab["varianten"].get(a.basis, {})
    neu = {}
    meldungen = []
    for fname in tab["formate"]:
        eintrag = json.loads(json.dumps({**tab["standard"].get(fname, {}), **basis.get(fname, {})}))
        if not eintrag:
            continue
        if fname == "hero":
            eintrag["ansicht"] = a.ansicht_hero
        elif fname in LOGO_FORMATE and "logo" in eintrag:
            pfad = os.path.join(a.dir, f"szene-{eintrag['ansicht']}.json")
            if not os.path.exists(pfad):
                meldungen.append(f"{fname}: {pfad} fehlt, Logo bleibt wie in der Basis")
                neu[fname] = eintrag
                continue
            szene = json.load(open(pfad, encoding="utf-8"))
            fuss = szene.get("baum_fuss_x")
            if fuss is not None:
                fx, _, fb = eintrag["ausschnitt"]
                W = szene["breite"]
                mx = (fuss / W - fx) / fb                          # Stammfuss als Anteil des Ausschnitts
                lw = eintrag["logo"][2]
                lo, hi = lw / 2 + a.rand, 1 - lw / 2 - a.rand
                if not lo <= mx <= hi:
                    ziel = min(max(mx, lo), hi)
                    px = (ziel - mx) * fb * W
                    meldungen.append(f"{fname}: Stammfuss bei {mx:.3f} des Ausschnitts, Logo passt nur bei {lo:.3f}..{hi:.3f}; "
                                     f"Baum muesste {px:+.0f} px (Master) nach innen")
                    mx = ziel
                eintrag["logo"][0] = round(mx, 4)
                meldungen.append(f"{fname}: Logo-Mitte {eintrag['logo'][0]} (Stammfuss x={fuss:.0f} von {W})")
        for h in a.hoehe:
            k, v = h.split("=")
            if k == fname and "logo" in eintrag:
                eintrag["logo"][1] = float(v)
        neu[fname] = eintrag
    tab.setdefault("varianten", {})[a.variante] = neu
    json.dump(tab, open(a.tabelle, "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    print("\n".join(meldungen))


if __name__ == "__main__":
    main()
