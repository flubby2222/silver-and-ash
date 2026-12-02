"""Runde 40: Nachweis. Der Synth-Stem (Arp) liegt in a genau 4 dB, in b genau 8 dB tiefer als in boss-r39-3, alle anderen Stems sind gleich.
Quelle: info40-<ref|a|b>.json aus bauen_r40.py (Stem-LUFS roh = vor der Gesamtnormierung, und Ausgabe = nach Normierung auf -23 LUFS).
Gegenprobe: dieselbe Pruefung muss FEHLSCHLAGEN, wenn der Synth-Pegel nicht geaendert ist (ref gegen ref) oder um das falsche Mass (a gegen -8 dB).
Aufruf: python pruefen_r40.py <tmp-ordner> [--png]
"""
import json
import subprocess
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
sys.path.insert(0, str(H.parent / "runde32"))
import messen_r32 as M  # noqa: E402

TOL = 0.02   # dB
p = lambda x: str(x).replace("\\", "/")
tmp = Path(sys.argv[1])
info = {t: json.load(open(tmp / ("info40-%s.json" % t))) for t in ("ref", "a", "b")}


def pruefe(x, ref, soll_db):
    """Roh: Arp um soll_db, alle anderen Stems um 0 dB (gegen ref). Rueckgabe (ok, Abweichungen)."""
    d = {k: x["stem_lufs_roh"][k] - ref["stem_lufs_roh"][k] for k in ref["stem_lufs_roh"]}
    abw = {k: round(v - (soll_db if k == "arp" else 0.0), 3) for k, v in d.items()}
    return all(abs(v) <= TOL for v in abw.values()), abw, d


def pruefe_ausgabe(x, ref, soll_db):
    """Ausgabe (nach Normierung): Abstand jedes Stems zum Kick bleibt gleich, nur der Arp-Abstand aendert sich um soll_db (gemeinsame Verstaerkung kuerzt sich raus)."""
    abs_ = lambda i, k: i["stem_lufs_ausgabe"][k] - i["stem_lufs_ausgabe"]["kick"]
    abw = {k: round(abs_(x, k) - abs_(ref, k) - (soll_db if k == "arp" else 0.0), 3) for k in ref["stem_lufs_ausgabe"] if k != "kick"}
    return all(abs(v) <= TOL for v in abw.values()), abw


print("Referenz r39-3 neu gerendert: WAV-SHA256 %s" % info["ref"]["wav_sha256"])
alt = (H.parent / "runde39" / "wav-boss-r39-3.sha256").read_text().split()[0]
print("  gespeichert (runde39/wav-boss-r39-3.sha256): %s -> %s" % (alt, "GLEICH, Neubau ist bit-gleich" if alt == info["ref"]["wav_sha256"] else "UNGLEICH"))
print("Stem-LUFS roh (vor Normierung) / Ausgabe (nach Normierung):")
for t in ("ref", "a", "b"):
    i = info[t]
    print("  %-3s Verstaerkung %+.2f dB | roh " % (t, i["verstaerkung_db"]) + ", ".join("%s %.2f" % kv for kv in i["stem_lufs_roh"].items()) + " | Ausgabe " + ", ".join("%s %.2f" % kv for kv in i["stem_lufs_ausgabe"].items()))
ok_all = True
for t, soll in (("a", -4.0), ("b", -8.0)):
    ok, abw, d = pruefe(info[t], info["ref"], soll)
    ok2, abw2 = pruefe_ausgabe(info[t], info["ref"], soll)
    print("r40-%s gegen r39-3, Soll Arp %+.0f dB: Differenz roh %s | Abweichung vom Soll %s -> %s" % (t, soll, {k: round(v, 3) for k, v in d.items()}, abw, "OK" if ok else "FEHLER"))
    print("  Ausgabe, Abstand zum Kick-Stem, Abweichung vom Soll %s -> %s" % (abw2, "OK" if ok2 else "FEHLER"))
    ok_all &= ok and ok2
print("Gegenprobe (muss anschlagen):")
g1 = pruefe(info["ref"], info["ref"], -4.0)
g2 = pruefe(info["a"], info["ref"], -8.0)
g3 = pruefe_ausgabe(info["ref"], info["ref"], -8.0)
print("  Synth-Pegel nicht geaendert (ref statt a, Soll -4 dB): %s, Abweichung arp %s" % ("schlaegt an" if not g1[0] else "SCHLAEGT NICHT AN", g1[1]["arp"]))
print("  a gegen Soll -8 dB (falsches Mass): %s, Abweichung arp %s" % ("schlaegt an" if not g2[0] else "SCHLAEGT NICHT AN", g2[1]["arp"]))
print("  Ausgabe-Abstand, ref gegen Soll -8 dB: %s, Abweichung arp %s" % ("schlaegt an" if not g3[0] else "SCHLAEGT NICHT AN", g3[1]["arp"]))
ok_all &= (not g1[0]) and (not g2[0]) and (not g3[0])
print("Dateien (ffmpeg ebur128):")
dur = lambda f: float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(f)], capture_output=True, text=True).stdout)
for t in ("a", "b"):
    f = H / ("boss-r40-%s.ogg" % t)
    i, pk = M.lufs(p(f))
    print("  boss-r40-%s: %.1f s, %.1f LUFS, Spitze %.1f dBFS, Arp-Abstand zum Kick %.1f LU (r39-3: %.1f LU)" % (
        t, dur(f), i, pk, info[t]["stem_lufs_ausgabe"]["arp"] - info[t]["stem_lufs_ausgabe"]["kick"], info["ref"]["stem_lufs_ausgabe"]["arp"] - info["ref"]["stem_lufs_ausgabe"]["kick"]))
r = H.parent / "runde39" / "boss-r39-3.ogg"
i, pk = M.lufs(p(r))
print("  boss-r39-3: %.1f s, %.1f LUFS, Spitze %.1f dBFS" % (dur(r), i, pk))
print("GESAMT: %s" % ("alles bestanden" if ok_all else "FEHLER"))
if "--png" in sys.argv:
    for t in ("a", "b"):
        f = H / ("boss-r40-%s.ogg" % t)
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", p(f), "-lavfi", "showspectrumpic=s=900x400:legend=0:scale=log", p(f.with_suffix(".png"))], check=True)
sys.exit(0 if ok_all else 1)
