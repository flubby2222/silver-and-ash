"""Prueft die HUD- und Menue-Atlanten (Issue #402, #489). Reines Python ohne Zusatzpakete, ohne Blender.

Aufruf:
  python tools/hud/hud_atlas_pruefen.py [--assets <Ordner mit hud/ und menu/>]
  python tools/hud/hud_atlas_pruefen.py <Lauf 1> <Lauf 2> [<Markdown-Ausgabe>]

Immer (so laeuft es in den Tests mit, HudAtlasScriptTests) prueft es die eingecheckten Atlanten oder die unter --assets:
  1. Jedes Teil des einfachen Atlas hat ein Gegenstueck gleichen Namens im doppelt feinen und umgekehrt, mit gleichem Feld "source".
  2. Doppelt: layoutX/Y, w, h und body des Gegenstuecks sind genau doppelt; Ausnahme nur Zeichen (icon_*): gleiche Mitte (+-1 px),
     mindestens doppelte Groesse, hoechstens 15 % + 8 px groesser.
  3. Die Masse der Tabelle sind die des Bildes, und jedes Teil liegt ganz darin.
  4. Jede "source" ist ein vorhandenes Skript und steht in KETTE; jedes Skript in KETTE gibt es.
Mit den zwei Ausgabeordnern <Lauf 1> <Lauf 2> von tools/hud/hud_atlas_doppelt.py dazu:
  5. Bitgleich: je Datei SHA-256 aus beiden Laeufen gleich.
  6. Vollstaendig: jedes heutige Teil ohne "source" hat ein Gegenstueck im Lauf, doppelt wie in 2. Teile mit "source" zeichnet
     hud_atlas_doppelt.py nicht, sondern ihr eigenes Skript; ihr Gegenstueck prueft 1.
  7. Die heutigen Atlanten in assets/ sind unveraendert gegenueber HEAD.
Mit Markdown-Ausgabe schreibt es die Tabelle alt -> neu. Beendet mit Fehlercode 1, wenn etwas nicht stimmt.
"""
import argparse
import hashlib
import json
import os
import struct
import subprocess
import sys

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
FILES = (("hud", "hud_parts", "hud_parts_x2"), ("menu", "menu_parts", "menu_parts_x2"))

# Die Skripte, die die Atlanten bauen, in ihrer Reihenfolge (jedes haengt an, was die vorigen geschrieben haben, oder ersetzt darin).
# Ein neues Atlas-Skript wird nur hier eingetragen, an seinem Platz; ein neues Teil eines Skripts, das schon hier steht, braucht
# nichts: Die Pruefung liest es aus den Tabellen. Aufruf jedes Skripts: siehe sein Kopf.
# Offen: hud_teile.py laeuft zurzeit nicht durch (seine Vorlage hud_runde2.py liest das entfernte assets/models/chest_guard.png).
KETTE = (
    "tools/hud/hud_teile.py",           # HUD einfach: alle Teile ohne "source"
    "tools/menu/menue_teile.py",        # Menue einfach: alle Teile ohne "source"
    "tools/hud/hud_atlas_doppelt.py",   # die Gegenstuecke doppelt fein, HUD und Menue
    "tools/hud/hud_lebensbalken.py",    # frame_stamina (inzwischen von hud_arkade.py ersetzt)
    "tools/hud/hud_klinge.py",          # icon_blade*, nur die Pixel
    "tools/hud/hud_axt.py",
    "tools/hud/hud_peitsche.py",        # nur die Pixel, sobald die Teile im Atlas liegen
    "tools/hud/hud_armbrust.py",
    "tools/hud/hud_wurfmesser.py",
    "tools/hud/hud_lanze.py",
    "tools/hud/hud_arkade.py",
    "tools/hud/hud_boss.py",            # -- assets --variante A
    "tools/hud/hud_munition.py",        # frame_rounds, nach hud_boss.py
    "tools/hud/hud_minimap.py",         # frame_minimap, minimap_north
    "tools/hud/hud_garn.py",            # icon_redthread (Blender-Python, nur numpy)
    "tools/menu/menue_tafel.py",        # Fenstertafel; im Menue-Atlas nur cursor und cursor_small
)

fails = []


def fail(msg):
    fails.append(msg)
    print("FEHLER:", msg)


def sha(path):
    with open(path, "rb") as f:
        return hashlib.sha256(f.read()).hexdigest()


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def by_name(atlas, table):
    parts = {p["name"]: p for p in table["parts"]}
    if len(parts) != len(table["parts"]):
        fail(f"{atlas}: doppelte Namen")
    return parts


def doubled(p, q):
    """Meldet, wo q nicht das doppelt feine Gegenstueck von p ist, und nennt die Beziehung."""
    name = p["name"]
    if name.startswith("icon_"):
        cx0, cy0 = 2 * p["layoutX"] + p["w"], 2 * p["layoutY"] + p["h"]
        cx1, cy1 = q["layoutX"] + q["w"] / 2.0, q["layoutY"] + q["h"] / 2.0
        if abs(cx0 - cx1) > 1 or abs(cy0 - cy1) > 1:
            fail(f"{name}: Mitte verschoben ({cx0},{cy0}) -> ({cx1},{cy1})")
        if q["w"] < 2 * p["w"] or q["h"] < 2 * p["h"] or q["w"] > 2.3 * p["w"] + 8 or q["h"] > 2.3 * p["h"] + 8:
            fail(f"{name}: Groesse {q['w']}x{q['h']} passt nicht zu 2 x {p['w']}x{p['h']}")
        return "gleiche Mitte, groesser"
    if (q["layoutX"], q["layoutY"], q["w"], q["h"]) != (2 * p["layoutX"], 2 * p["layoutY"], 2 * p["w"], 2 * p["h"]):
        fail(f"{name}: nicht genau doppelt")
    if "body" in p and q.get("body") != [2 * v for v in p["body"]]:
        fail(f"{name}: body nicht doppelt")
    return "genau doppelt"


def check_picture(folder, atlas, table):
    """Die Tabelle passt zum Bild: gleiche Groesse (aus dem IHDR), jedes Teil ganz darin."""
    with open(os.path.join(folder, atlas + ".png"), "rb") as f:
        size = struct.unpack(">II", f.read(24)[16:24])
    if size != (table["width"], table["height"]):
        fail(f"{atlas}: Bild ist {size[0]}x{size[1]}, die Tabelle nennt {table['width']}x{table['height']}")
    for p in table["parts"]:
        if p["x"] < 0 or p["y"] < 0 or p["x"] + p["w"] > size[0] or p["y"] + p["h"] > size[1]:
            fail(f"{atlas}: {p['name']} liegt nicht ganz im Bild")


def check_source(atlas, part):
    source = part.get("source")
    if source is None:
        return
    if source not in KETTE:
        fail(f"{atlas}: {part['name']} kommt von {source}; das Skript in KETTE (tools/hud/hud_atlas_pruefen.py) eintragen")
    elif not os.path.isfile(os.path.join(REPO, source)):
        fail(f"{atlas}: {part['name']} nennt {source}, das es nicht gibt")


def check_assets(assets):
    """Punkte 1 bis 4; gibt die Zahl der geprueften Teile zurueck."""
    for script in KETTE:
        if not os.path.isfile(os.path.join(REPO, script)):
            fail(f"KETTE nennt {script}, das es nicht gibt")
    count = 0
    for sub, plain_name, fine_name in FILES:
        folder = os.path.join(assets, sub)
        tables = {}
        for name in (plain_name, fine_name):
            tables[name] = load(os.path.join(folder, name + ".json"))
            check_picture(folder, name, tables[name])
            for p in tables[name]["parts"]:
                check_source(name, p)
        plain, fine = by_name(plain_name, tables[plain_name]), by_name(fine_name, tables[fine_name])
        for name in sorted(set(fine) - set(plain)):
            fail(f"{plain_name}: {name} fehlt (in {fine_name} vorhanden)")
        for name, p in plain.items():
            count += 1
            q = fine.get(name)
            if q is None:
                fail(f"{fine_name}: {name} fehlt (in {plain_name} vorhanden)")
                continue
            if p.get("source") != q.get("source"):
                fail(f"{name}: source ist {p.get('source')} im einfachen und {q.get('source')} im doppelten Atlas")
            doubled(p, q)
    return count


def check_runs(a, b, md):
    """Punkte 5 bis 7 fuer zwei Laeufe von hud_atlas_doppelt.py."""
    rows = []
    for sub, old_name, new_name in FILES:
        for ext in ("png", "json"):
            fa, fb = os.path.join(a, sub, f"{new_name}.{ext}"), os.path.join(b, sub, f"{new_name}.{ext}")
            ha, hb = sha(fa), sha(fb)
            print(f"{new_name}.{ext}: {ha}" + ("  (Lauf 2 gleich)" if ha == hb else "  (Lauf 2 ANDERS)"))
            if ha != hb:
                fail(f"{new_name}.{ext} nicht bitgleich")
        old = load(os.path.join(REPO, "assets", sub, old_name + ".json"))
        new = by_name(new_name, load(os.path.join(a, sub, new_name + ".json")))
        skipped = 0
        for p in old["parts"]:
            if p.get("source"):
                skipped += 1
                continue
            q = new.get(p["name"])
            if q is None:
                fail(f"{sub}: {p['name']} ohne Gegenstueck")
                continue
            art = doubled(p, q)
            rows.append((sub, p["name"], f"{p['w']} x {p['h']} @ {p['layoutX']},{p['layoutY']}",
                         f"{q['w']} x {q['h']} @ {q['layoutX']},{q['layoutY']}", art))
        print(f"{sub}: {skipped} Teile mit eigener source nicht aus diesem Lauf")
        # heutige Atlanten unveraendert
        for ext in ("png", "json"):
            rel = f"assets/{sub}/{old_name}.{ext}"
            head = subprocess.run(["git", "show", "HEAD:" + rel], cwd=REPO, capture_output=True).stdout
            with open(os.path.join(REPO, rel), "rb") as f:
                cur = f.read()
            if ext == "json":  # der Checkout kann CRLF setzen; Zeilenenden sind kein Inhalt
                head, cur = head.replace(b"\r\n", b"\n"), cur.replace(b"\r\n", b"\n")
            if hashlib.sha256(head).hexdigest() != hashlib.sha256(cur).hexdigest():
                fail(f"{rel} gegenueber HEAD veraendert")
            else:
                print(f"{rel}: unveraendert gegenueber HEAD")
    print(f"{len(rows)} Teile im Lauf geprueft")
    if md:
        with open(md, "w", newline="\n", encoding="utf-8") as f:
            f.write("| Atlas | Teil | heute (B x H @ Lage) | neu (B x H @ Lage) | Beziehung |\n|---|---|---|---|---|\n")
            for r in rows:
                f.write("| " + " | ".join(r) + " |\n")


def main():
    parser = argparse.ArgumentParser(usage="hud_atlas_pruefen.py [--assets ORDNER] [LAUF1 LAUF2 [MARKDOWN]]")
    parser.add_argument("laeufe", nargs="*")
    parser.add_argument("--assets", default=os.path.join(REPO, "assets"))
    args = parser.parse_args()
    if len(args.laeufe) not in (0, 2, 3):
        parser.error("entweder keine oder zwei Ausgabeordner (und wahlweise die Markdown-Ausgabe)")
    count = check_assets(args.assets)
    if args.laeufe:
        check_runs(args.laeufe[0], args.laeufe[1], args.laeufe[2] if len(args.laeufe) > 2 else None)
    print(f"{count} Teile geprueft, {len(fails)} Fehler")
    sys.exit(1 if fails else 0)


if __name__ == "__main__":
    main()
