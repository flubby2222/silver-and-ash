"""Checks every .glb under assets/models against the measurable points of the art-bible checklists and prints a Markdown table.

Checklist points covered (docs/design/art-bible.md, "Pruefliste vor dem Einbau"):
  A1  closed meshes (check_closed.py)           A5  only palette colours (textur_pruefen.py)
  A11 entry in assets/HERKUNFT.md               G1/G2/W1/D1/P1  triangle guide values per category
  G4/W2/D2/P2 texture size and colour count     G4  one texture per figure
Guide values are guide values, not limits (verdict 2026-12-10): deviations are marked, the exit code stays 0.

Triangles are counted straight from the .glb (index count / 3 per primitive), no Blender needed. The count was checked
against tools/models/dreiecke_zaehlen.py (Blender, GESAMT) on four models; the comparison is in the text of PR #1125.
Textures are read from the PNG embedded in the .glb. Closed-mesh check and PNG reader are imported from the neighbour scripts.

Usage (from the repository root, plain Python 3):
    python tools/models/bestand.py [--models assets/models] [--herkunft assets/HERKUNFT.md]
           [--palette assets/palette/hauptpalette.json] [--out docs/qualitaet/modelle-<datum>.md] [--date YYYY-MM-DD]
Without --out the table goes to stdout.

Not measured: what the lists mark "von Hand" (A2-A4, A6-A10, A12-A14, G3, G5-G16, W4-W13, D3-D10, P3-P10) and the
colour-share of a single texture (see textur_pruefen.py --alle).
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import argparse
import datetime
import fnmatch
import hashlib
import json
import os
import re
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)

import check_closed  # noqa: E402
import textur_pruefen  # noqa: E402

# Category by file name, first match wins. Names that match nothing are reported as "unbekannt".
CATEGORIES = [
    (r"^(ghoul|ghoul_strong|bat|crossbow_skeleton_.*)$", "Gegner"),
    (r"^(gorm|crypt_warden_.*|warden_r6)$", "Boss"),
    (r"^hunter$", "ausgenommen (Jaeger)"),
    (r"^shock_wave$", "keine Pruefliste (Effekt)"),
    (r"^(blade_whole|throwing_knife|club_drop|axe_drop|whip_drop|pistol_drop|crossbow_drop)$", "Drop"),
    (r"^chest(_.*)?$", "Drop (Kiste)"),
    (r"^(blade|blade_hand|blade_fist|blade_fist_hand|club|club_hand|hunters_axe|melee_fist|fist_sleeve|pistol|pistol_hand|old_pistol_hand|rifle|blunderbuss|throwing_knife_hand|"
     r"whip_.*|stake_crossbow_.*)$", "Waffe"),
    (r"^(ceiling_arch_.*|column_.*|cracked_wall_.*|door_.*|portcullis.*|stairs_spiral_.*|teleporter_.*|wall_niche_.*|"
     r"wall_pillar_.*|well_of_sirius_.*)$", "Prop"),
]

# Triangle guide values per category: (low, high). Source: art bible, "Regeln fuer Modelle" and the checklists.
TRIS = {
    "Gegner": (800, 1200),
    "Boss": (2000, 4000),
    "Waffe": (0, 1500),
    "Drop": (0, 1500),
    "Drop (Kiste)": (100, 400),
    "Prop": (100, 400),
}
# (size, min colours, max colours) per category. None = size not checked.
TEXTURE = {
    "Gegner": ((128, 128), 0, 32),
    "Boss": ((128, 128), 0, 32),
    "Waffe": ((128, 128), 0, 32),
    "Drop": ((128, 128), 0, 32),
    "Drop (Kiste)": ((64, 64), 16, 32),
    "Prop": ((64, 64), 16, 32),
}
# Documented exceptions in the art bible ("Regeln fuer Modelle"): file-name pattern -> (high, texture size or None, note)
EXCEPTIONS = [
    (r"^column_(hit1|hit2)$", 500, None, "Ausnahme zerbrechende Saeule"),
    (r"^column_falling$", 600, None, "Ausnahme zerbrechende Saeule"),
    (r"^stairs_spiral_.*$", 1300, (256, 512), "Ausnahme Wendeltreppe"),
    (r"^door_frame_(normal|locked)_.*$", 700, None, "Ausnahme Tuerrahmen (vorlaeufig)"),
]
# A5 (foreign colours) exceptions named in the art bible, row A5: pattern -> note. Foreign colours of these models
# are noted, not marked. Palette rule 4: player figure, weapons, sleeves, enemies, chests; palette rule 7: door leaves;
# rule 27: portcullis, chests.
PALETTE_EXCEPTIONS = [
    (r"^(ghoul|ghoul_strong|bat|crossbow_skeleton_.*|gorm|crypt_warden_.*|warden_r6)$", "Ausnahme Palettenregel 4 (Gegner)"),
    (r"^(blade|blade_hand|blade_fist_hand|club_hand|pistol_hand|old_pistol_hand|melee_fist|fist_sleeve)$",
     "Ausnahme Palettenregel 4 (Haende und Aermel)"),
    (r"^chest(_.*)?$", "Ausnahme Palettenregel 4 und Regel 27 (Kisten)"),
    (r"^door_(normal|locked|boss|cracked)$", "Ausnahme Palettenregel 7 (Tuerfluegel)"),
    (r"^portcullis$", "Ausnahme Regel 27 (Fallgitter)"),
    (r"^hunter$", "Ausnahme Palettenregel 4 (Spielfigur)"),
]
# Weapons and their loot are measured against the weapon palette (rule 10), not against the main palette; no exception.
WEAPONS = (r"^(blade_fist|blade_whole|club|club_drop|hunters_axe|axe_drop|pistol|pistol_drop|rifle|blunderbuss|"
           r"throwing_knife|throwing_knife_hand|whip_.*|stake_crossbow_.*|crossbow_drop)$")
# Models that are expected to have more than one texture (checklist G4 notes them as findings, not as rule).
SHORT = {"Gegner": "Gegner", "Boss": "Boss"}


def category(name):
    for pattern, cat in CATEGORIES:
        if re.match(pattern, name):
            return cat
    return "unbekannt"


def read_glb(path):
    """Returns (json, binary chunk)."""
    js, blob = check_closed.read_glb(path)
    return js, blob


def count_triangles(js, blob):
    """Triangles of all primitives, from the index accessors (non-indexed primitives: vertex count / 3)."""
    total = 0
    for mesh in js.get("meshes", []):
        for prim in mesh["primitives"]:
            if prim.get("mode", 4) != 4:
                continue
            acc = prim["indices"] if "indices" in prim else prim["attributes"]["POSITION"]
            total += js["accessors"][acc]["count"] // 3
    return total


def embedded_pngs(js, blob):
    """List of (image name, PNG bytes) for every image of the .glb."""
    result = []
    for im in js.get("images", []):
        bv = js["bufferViews"][im["bufferView"]]
        off = bv.get("byteOffset", 0)
        result.append((im.get("name", "?"), blob[off:off + bv["byteLength"]]))
    return result


_texture_cache = {}


def measure_texture(png, palette, zusatz):
    """(width, height, colours, foreign colours) of a PNG; cached by content and palette."""
    key = (hashlib.sha1(png).hexdigest(), frozenset(palette))
    if key not in _texture_cache:
        with tempfile.NamedTemporaryFile(suffix=".png", delete=False) as f:
            f.write(png)
            tmp = f.name
        try:
            w, h, pixel = textur_pruefen.png_lesen(tmp)
        finally:
            os.unlink(tmp)
        colours = set(pixel)
        foreign = [c for c in colours if c not in palette and c not in zusatz]
        _texture_cache[key] = (w, h, len(colours), len(foreign))
    return _texture_cache[key]


def expand_braces(pattern):
    """'a_{x,y}_d.*' -> ['a_x_d.*', 'a_y_d.*'] (several brace groups allowed, no nesting)."""
    m = re.search(r"\{([^{}]*)\}", pattern)
    if not m:
        return [pattern]
    return [r for alt in m.group(1).split(",") for r in expand_braces(pattern[:m.start()] + alt + pattern[m.end():])]


def herkunft_patterns(text):
    """File patterns named as `models/...` in backticks of assets/HERKUNFT.md; {a,b} and * are expanded/kept."""
    result = []
    for line in text.splitlines():  # per line: code fences would otherwise shift the backtick pairing
        for token in re.findall(r"`([^`]+)`", line):
            if token.startswith("models/"):
                result += expand_braces(token)
    return result


def herkunft_has(patterns, filename):
    """True if assets/HERKUNFT.md names the file (literally, or via a * or {a,b} pattern)."""
    return any(fnmatch.fnmatchcase("models/" + filename, p) for p in patterns)


def palette_exception(name):
    for pattern, note in PALETTE_EXCEPTIONS:
        if re.match(pattern, name):
            return note
    return ""


def exception_for(name):
    for pattern, high, size, note in EXCEPTIONS:
        if re.match(pattern, name):
            return high, size, note
    return None


def check_model(path, palette, zusatz, waffen, herkunft):
    """One row: dict with the measured values and a list of deviations."""
    name = os.path.splitext(os.path.basename(path))[0]
    cat = category(name)
    js, blob = read_glb(path)
    tris = count_triangles(js, blob)
    if re.match(WEAPONS, name):
        palette, zusatz = waffen, {}
    textures = [measure_texture(png, palette, zusatz) for _, png in embedded_pngs(js, blob)]
    parts = check_closed.check(path)
    open_edges = sum(p[2] for p in parts)
    multi_edges = sum(p[3] for p in parts)
    dev = []
    exc = exception_for(name)
    note = ""
    if cat in TRIS:
        lo, hi = TRIS[cat]
        size_rule, cmin, cmax = TEXTURE[cat]
        if exc:
            hi = max(hi, exc[0])
            size_rule = exc[1] or size_rule
            note = exc[2]
        if tris > hi:
            dev.append("Dreiecke %d ueber %d" % (tris, hi))
        elif tris < lo:
            dev.append("Dreiecke %d unter %d" % (tris, lo))
        if not textures:
            dev.append("keine Textur")
        for w, h, n, fremd in textures:
            if (w, h) != size_rule:
                dev.append("Textur %dx%d statt %dx%d" % (w, h, size_rule[0], size_rule[1]))
            if n > cmax:
                dev.append("%d Farben ueber %d" % (n, cmax))
            elif n < cmin:
                dev.append("%d Farben unter %d" % (n, cmin))
        if cat in SHORT and len(textures) > 1:
            dev.append("%d Texturen statt einer" % len(textures))
    elif cat == "unbekannt":
        dev.append("Kategorie unbekannt")
    pal_note = palette_exception(name)
    if any(t[3] for t in textures):
        if pal_note:
            note = (note + "; " if note else "") + pal_note
        else:
            dev.append("fremde Farben")
    if open_edges:
        dev.append("%d offene Kanten" % open_edges)
    if not herkunft_has(herkunft, os.path.basename(path)):
        dev.append("kein HERKUNFT-Eintrag")
    return {"name": name, "cat": cat, "tris": tris, "textures": textures, "open": open_edges, "multi": multi_edges,
            "herkunft": herkunft_has(herkunft, os.path.basename(path)), "dev": dev, "note": note}


def unreadable_row(path, error):
    """Row for a file that cannot be read: reported, the run goes on."""
    name = os.path.splitext(os.path.basename(path))[0]
    return {"name": name, "cat": category(name), "tris": 0, "textures": [], "open": 0, "multi": 0, "herkunft": False,
            "dev": ["unlesbar: %s" % error], "note": "", "unreadable": True}


def fmt_row(r):
    tex = r["textures"]
    size = ", ".join("%dx%d" % (w, h) for w, h, _, _ in tex) or "-"
    colours = ", ".join(str(n) for _, _, n, _ in tex) or "-"
    foreign = ", ".join(str(f) for _, _, _, f in tex) or "-"
    if r["open"]:
        closed = "nein (%d offen)" % r["open"]
    else:
        closed = "ja" + (" (%d Kanten mit >2 Flaechen)" % r["multi"] if r["multi"] else "")
    name = "**%s**" % r["name"] if r["dev"] else r["name"]
    devtext = "; ".join(r["dev"]) + ("; " if r["dev"] and r["note"] else "") + (r["note"] if r["note"] else "")
    return "| %s | %s | %d | %s | %d | %s | %s | %s | %s | %s |" % (
        name, r["cat"], r["tris"], size, len(tex), colours, foreign, closed, "ja" if r["herkunft"] else "nein",
        devtext or "-")


def build_report(rows, date, models_dir):
    n_dev = sum(1 for r in rows if r["dev"])
    props = [r for r in rows if r["cat"] == "Prop"]
    unknown = [r["name"] for r in rows if r["cat"] == "unbekannt"]
    out = ["# Modellbestand gegen die Pruefliste (%s)" % date, "",
           "Erzeugt mit `python tools/models/bestand.py` (Issue #1118) ueber `%s`: %d Modelle, davon %d mit mindestens einer "
           "Abweichung (fett)." % (models_dir.replace("\\", "/"), len(rows), n_dev),
           "Die Dreiecks- und Texturgrenzen sind **Richtwerte, keine Schranke** (Urteil vom 2026-12-10); die Liste zeigt den "
           "Stand, sie bricht nichts ab. Fremde Farben (A5) gelten laut Art Bible nur fuer neue und ueberarbeitete Modelle; "
           "die Ausnahmen der Art Bible (Palettenregel 4 und 7, Regel 27) stehen als Vermerk, nicht als Abweichung.", "",
           "Spalten: Dreiecke (G1, G2, W1, D1, P1), Textur (G4, W2, D2, P2: Groesse, Zahl der Texturen, Farben je Textur), "
           "fremd = Farben ausserhalb der Hauptpalette (A5, mit der Zusatzreihe Haarbraun), bei Waffen und ihrer Beute "
           "ausserhalb der Waffenpalette (`assets/palette/waffenpalette.json`, Regel 10), geschlossen (A1, "
           "`check_closed.py`), HERKUNFT (A11: die Datei steht als `models/<datei>` in `assets/HERKUNFT.md`).", "",
           "| Modell | Kategorie | Dreiecke | Textur | Texturen | Farben | fremd | geschlossen | HERKUNFT | Abweichung |",
           "|---|---|---:|---|---:|---|---|---|---|---|"]
    out += [fmt_row(r) for r in rows]
    out += ["", "## Zusammenfassung je Kategorie", "", "| Kategorie | Modelle | mit Abweichung |", "|---|---:|---:|"]
    for cat in sorted({r["cat"] for r in rows}):
        sub = [r for r in rows if r["cat"] == cat]
        out.append("| %s | %d | %d |" % (cat, len(sub), sum(1 for r in sub if r["dev"])))
    out += ["", "Unbekannte Kategorie: %s." % (", ".join(unknown) if unknown else "keine"), "",
            "## Was gemessen wird und was nicht", "",
            "Gemessen: A1, A5, A11, G1, G2, G4 (Groesse, Farben, Zahl der Texturen), W1 bis W3, D1, D2, P1, P2. "
            "Dokumentierte Ausnahmen (zerbrechende Saeule, Wendeltreppe, Tuerrahmen fuer die Dreiecke; Palettenregel 4 und 7 "
            "und Regel 27 fuer fremde Farben) stehen als Vermerk in der letzten Spalte, nicht als Abweichung. Nicht gemessen "
            "sind alle Punkte mit \"von Hand\" in den Listen und die Gesamtmasse.", "",
            "## Wie die Abweichungen der Props zustande kommen", "",
            "Von %d Props weichen %d ab. %d davon liegen unter der Untergrenze von 16 Farben (Requisiten und Wandstuecke "
            "16 bis 32 Farben, \"Regeln fuer Modelle\"), %d wegen der Texturgroesse (Richtwert 64 x 64), %d wegen "
            "Dreiecken ueber 400 ohne Ausnahme. Von den %d Props mit Groessenabweichung liegen %d auch unter 16 Farben (die uebrigen sind die Tuerfluegel). "
            "Der Befund ist also nicht die Groesse, sondern dass fast der ganze Prop-Bestand weniger als 16 Farben hat. "
            "Die Atlas-Groesse ist nur ein Richtwert: Die Regel \"Zusammengesetzte Textur\" erlaubt die Summe der Farben, "
            "nennt aber keine Groesse, das Skript kann sie deshalb nicht erkennen." % (
                len(props), sum(1 for r in props if r["dev"]),
                sum(1 for r in props if any("Farben unter" in d for d in r["dev"])),
                sum(1 for r in props if any(d.startswith("Textur ") for d in r["dev"])),
                sum(1 for r in props if any(d.startswith("Dreiecke") for d in r["dev"])),
                sum(1 for r in props if any(d.startswith("Textur ") for d in r["dev"])),
                sum(1 for r in props if any(d.startswith("Textur ") for d in r["dev"])
                    and any("Farben unter" in d for d in r["dev"]))), "",
            "## Zaehlung der Abweichungen nach Grund", "",
            "Ein Modell kann mehrere Gruende haben.", "",
            "| Grund | Modelle |", "|---|---:|"]
    for label, keys in (("Dreiecke ausserhalb des Richtwerts", ("Dreiecke",)), ("Textur-Groesse", ("Textur ",)),
                        ("Farbzahl ausserhalb 16/32", ("Farben ueber", "Farben unter")),
                        ("fremde Farben ohne Ausnahme", ("fremde Farben",)), ("mehrere Texturen", ("Texturen statt",)),
                        ("offene Kanten", ("offene Kanten",)), ("kein HERKUNFT-Eintrag", ("kein HERKUNFT",)),
                        ("Kategorie unbekannt", ("Kategorie unbekannt",)), ("unlesbar", ("unlesbar",))):
        out.append("| %s | %d |" % (label, sum(1 for r in rows if any(
            d.startswith(k) or k in d for d in r["dev"] for k in keys))))
    out.append("| Vermerk Palettenausnahme (keine Abweichung) | %d |" % sum(1 for r in rows if "Palettenregel" in r["note"] or "Regel 27" in r["note"]))
    return "\n".join(out) + "\n"


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--models", default=os.path.join(ROOT, "assets", "models"))
    ap.add_argument("--herkunft", default=os.path.join(ROOT, "assets", "HERKUNFT.md"))
    ap.add_argument("--palette", default=os.path.join(ROOT, "assets", "palette", "hauptpalette.json"))
    ap.add_argument("--out", default="")
    ap.add_argument("--date", default=datetime.date.today().isoformat())
    a = ap.parse_args(argv)
    palette = textur_pruefen.palette_farben(a.palette)
    zusatz = textur_pruefen.zusatz_farben(palette)
    waffen = textur_pruefen.waffen_farben()
    herkunft = herkunft_patterns(open(a.herkunft, encoding="utf-8").read())
    if not os.path.isdir(a.models):
        print("Ordner nicht gefunden: %s (Parameter --models)" % a.models, file=sys.stderr)
        return 0
    paths = sorted(os.path.join(a.models, f) for f in os.listdir(a.models) if f.endswith(".glb"))
    rows = []
    for p in paths:
        try:
            rows.append(check_model(p, palette, zusatz, waffen, herkunft))
        except Exception as e:  # unreadable .glb: one line in the table instead of a traceback
            rows.append(unreadable_row(p, "%s: %s" % (type(e).__name__, e)))
    report = build_report(rows, a.date, os.path.relpath(a.models, ROOT) if a.models.startswith(ROOT) else a.models)
    if a.out:
        with open(a.out, "w", encoding="utf-8", newline="\n") as f:
            f.write(report)
        print("%d Modelle, %d mit Abweichung -> %s" % (len(rows), sum(1 for r in rows if r["dev"]), a.out))
    else:
        sys.stdout.write(report)
    return 0


if __name__ == "__main__":
    sys.exit(main())
