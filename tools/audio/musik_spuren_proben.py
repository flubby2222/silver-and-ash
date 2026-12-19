"""Hörprobe der Einzelspuren eines gebauten Stücks (Issue #1255): schneidet jede Spur an derselben Stelle aus, misst sie
und legt Mischungen mit einer um 3 und 6 dB leiseren Spur dazu.

Eingabe ist die Spurdatei von `musik_spuren_bauen.py` (`spuren43.pkl`). Pegel wie in der Mischung (Gesamtverstärkung g
ist eingerechnet), nichts wird neu normiert. Alle Pfade und Namen kommen von der Kommandozeile.

Aufruf (Beispiel):
  python tools/audio/musik_spuren_proben.py --spuren <spuren43.pkl> --aus <Ordner> --von 28 --bis 44
      --eingebaut assets/audio/musik-boss-r43.ogg --kandidaten hat,arp,kick

Schreibt in <aus>: NN-<name>.wav je Spur, 00-mischung-voll.wav, mix-<spur>-minus3db.wav / -minus6db.wav je Kandidat,
messwerte.json (und messwerte.md). Nur Standardbibliothek und ffmpeg. Spielt nichts ab.

Eine Spur im ganzen Stück leiser mischen (so entstand die eingebaute Fassung von musik-boss-r43.ogg, Issue #1255):
  python tools/audio/musik_spuren_proben.py --spuren <spuren43.pkl> --aus <Ordner> --eingebaut <Datei vor der Änderung>
      --senken hat=9 --runde-aus <Ordner für Vorher/Nachher> [--messwerte <Name>.json]
Schreibt in <runde-aus>: <name>-vorher.ogg, <name>-nachher.ogg (libvorbis q5), je ein Ausschnitt als WAV und die Messwerte (Vorgabe
messwerte-neumischung.json).
ACHTUNG: --senken erwartet eine POSITIVE Zahl = um so viele dB LEISER (hat=9 senkt die Hi-Hat um 9 dB; hat=-9 würde sie
um 9 dB anheben). Die Gesamtverstärkung bleibt unverändert, das Stück wird nicht neu normiert.
"""
import argparse
import array
import json
import math
import pickle
import re
import subprocess
import sys
import wave
from pathlib import Path

SR = 44100
# Reihenfolge und sprechende Namen; "hall" ist der Rest (Hall-Sende von Kick und Hi-Hat), "bett" die Basis ohne Schlagwerk.
SPUREN = [
    ("bett", "Basis/Bett (Chor-Orgel, Bass, mit Kick-Absenkung)"),
    ("kick", "Kick"),
    ("hat", "Hi-Hat (16tel, Pegel wechselt je Schlag)"),
    ("arp", "Arpeggio (Klang mit eigenem Hall)"),
    ("pumpe", "Pumpe (Tiefton, setzt am Drop ein)"),
    ("chor", "Chor-Riser samt Hallfahne (16 s bis 41 s)"),
    ("hall", "Hall-Sende von Kick und Hi-Hat"),
]


def lin(db):
    return 10.0 ** (db / 20.0)


def db(x):
    return 20.0 * math.log10(max(x, 1e-12))


def schreibe_wav(pfad, kanaele):
    n = len(kanaele[0])
    buf = array.array("h", [0] * (n * len(kanaele)))
    for c, ch in enumerate(kanaele):
        for i in range(n):
            v = int(round(ch[i] * 32767.0))
            buf[i * len(kanaele) + c] = 32767 if v > 32767 else -32768 if v < -32768 else v
    with wave.open(str(pfad), "wb") as w:
        w.setnchannels(len(kanaele))
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(buf.tobytes())


def schnitt(ch, von, bis, fade=0.01):
    a, b = int(von * SR), int(bis * SR)
    out = list(ch[a:b])
    nf = int(fade * SR)
    n = len(out)
    for j in range(nf):
        w = 0.5 - 0.5 * math.cos(math.pi * j / nf)
        out[j] *= w
        out[n - 1 - j] *= w
    return out


def ffmpeg_text(pfad, af):
    p = subprocess.run(["ffmpeg", "-nostdin", "-hide_banner", "-i", str(pfad), "-af", af, "-f", "null", "-"], capture_output=True, text=True)
    return p.stderr


def lufs(pfad):
    t = ffmpeg_text(pfad, "ebur128=peak=true").split("Summary:")[-1]
    i = re.search(r"I:\s*(-?[\d.]+|-inf) LUFS", t)
    pk = re.search(r"Peak:\s*(-?[\d.]+|-inf) dBFS", t)
    f = lambda m: float(m.group(1)) if m and m.group(1) != "-inf" else -99.0
    return f(i), f(pk)


def rms_db(kanaele):
    s = sum(x * x for ch in kanaele for x in ch)
    return db(math.sqrt(s / (len(kanaele) * len(kanaele[0]))))


def spitze_db(kanaele):
    return db(max(max(abs(x) for x in ch) for ch in kanaele))


def baender(pfad):
    """Anteil der Energie in drei Bändern (dB unter Gesamt): <300 Hz, 300 bis 3000 Hz, >3000 Hz; Hochpass zweimal (24 dB/Okt.)."""
    def mean_vol(af):
        t = ffmpeg_text(pfad, af + ",volumedetect")
        m = re.search(r"mean_volume:\s*(-?[\d.]+|-inf) dB", t)
        return float(m.group(1)) if m and m.group(1) != "-inf" else -99.0
    g = mean_vol("anull")
    lo = mean_vol("lowpass=f=300,lowpass=f=300")
    hi = mean_vol("highpass=f=3000,highpass=f=3000")
    mid = mean_vol("highpass=f=300,highpass=f=300,lowpass=f=3000,lowpass=f=3000")
    return [round(x - g, 1) for x in (lo, mid, hi)]


def schwerpunkt_hz(pfad):
    p = subprocess.run(["ffmpeg", "-nostdin", "-hide_banner", "-loglevel", "error", "-i", str(pfad), "-af",
                        "aspectralstats=win_size=2048:overlap=0.5:measure=centroid+mean,ametadata=mode=print:file=-", "-f", "null", "-"],
                       capture_output=True, text=True)
    cs, ws = [], []
    c = w = None
    for z in p.stdout.splitlines():
        m = re.search(r"lavfi\.aspectralstats\.1\.centroid=([\d.eE+-]+)", z)
        if m:
            c = float(m.group(1))
        m = re.search(r"lavfi\.aspectralstats\.1\.mean=([\d.eE+-]+)", z)
        if m:
            w = float(m.group(1))
            if c is not None:
                cs.append(c)
                ws.append(w * w)
                c = None
    s = sum(ws)
    return sum(a * b for a, b in zip(cs, ws)) / s if s > 0 else 0.0


def anschlaege(mono, schwelle_db=-35.0):
    """Anschläge je Sekunde: 5-ms-Hüllkurve, Anstieg um mehr als 9 dB gegen die 20 ms davor, 50 ms Sperrzeit; Spitze der Anschläge gegen die Spitze der Spur."""
    n5 = int(0.005 * SR)
    env = [math.sqrt(sum(x * x for x in mono[i:i + n5]) / n5) for i in range(0, len(mono) - n5, n5)]
    top = max(env) if env else 0.0
    zahl, sperre = 0, -1
    for i in range(4, len(env)):
        if env[i] <= 0 or db(env[i] / top) < schwelle_db:
            continue
        vor = max(env[i - 4:i]) + 1e-9
        if db(env[i] / vor) > 9.0 and i > sperre:
            zahl += 1
            sperre = i + 10
    return zahl / (len(env) * 0.005)


def crest(kanaele):
    return round(spitze_db(kanaele) - rms_db(kanaele), 1)


def neumischung(sd, senken, aus, von, bis, eingebaut, name, messwerte):
    """Senkt Spuren im GANZEN Stück (je Spur dB) bei sonst gleicher Gesamtverstärkung, schreibt Vorher/Nachher als Ogg (wie im Spiel:
    libvorbis q5) und als Ausschnitt von bis. Spuren mit Blenden ("<spur>_blend") nötig, damit Anfang und Ende der Mischung stimmen."""
    aus.mkdir(parents=True, exist_ok=True)
    g = lin(sd["g_db"])
    gesamt = [list(c) for c in sd["gesamt"]]
    neu = [list(c) for c in gesamt]
    for k, d in senken.items():
        f = (1.0 - lin(-d)) * g
        for c in range(2):
            sp = sd[k + "_blend"][c]
            neu[c] = [x - f * y for x, y in zip(neu[c], sp)]
    wav = aus / (name + "-nachher.wav")
    schreibe_wav(wav, neu)
    ogg = aus / (name + "-nachher.ogg")
    subprocess.run(["ffmpeg", "-y", "-nostdin", "-loglevel", "error", "-i", str(wav), "-c:a", "libvorbis", "-q:a", "5", "-map_metadata", "-1", str(ogg)], check=True)
    wav.unlink()
    vor = aus / (name + "-vorher.ogg")
    vor.write_bytes(Path(eingebaut).read_bytes())
    ausgabe = {"senken_db": senken, "frames": len(neu[0]), "gesamtverstaerkung_db": sd["g_db"]}
    for t, o in (("vorher", vor), ("nachher", ogg)):
        raw = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(o), "-f", "f32le", "-ac", "2", "-ar", str(SR), "-"], capture_output=True).stdout
        arr = array.array("f")
        arr.frombytes(raw[: len(raw) // 4 * 4])
        ch = [list(arr[0::2]), list(arr[1::2])]
        lu, pk = lufs(o)
        sprung = [abs(c[0] - c[-1]) for c in ch]
        nach = [sorted(abs(c[i + 1] - c[i]) for i in range(0, len(c) - 1, 7))[int(0.999 * (len(c) // 7))] for c in ch]
        ende = rms_db([c[-int(0.05 * SR):] for c in ch])
        anf = rms_db([c[:int(0.05 * SR)] for c in ch])
        ausgabe[t] = dict(lufs=round(lu, 2), spitze_dbfs=round(pk, 2), frames=len(ch[0]), sprung_letztes_erstes=round(max(sprung), 6),
                          nachbar_999=round(max(nach), 6), erste_50ms_dbfs=round(anf, 1), letzte_50ms_dbfs=round(ende, 1))
        schreibe_wav(aus / (name + "-%s-%d-%ds.wav" % (t, von, bis)), [schnitt(c, von, bis) for c in ch])
        ausgabe[t]["ausschnitt_hat_bereich_rms_dbfs"] = round(rms_db([schnitt(c, von, bis) for c in ch]), 2)
    (aus / messwerte).write_text(json.dumps(ausgabe, indent=1), encoding="utf-8")
    print(json.dumps(ausgabe), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--senken", action="append", default=[], help="spur=dB (mehrfach), dB POSITIV = leiser (hat=9: Hi-Hat 9 dB leiser; hat=-9 würde sie anheben); mischt das ganze Stück neu")
    ap.add_argument("--runde-aus", default=None, help="Ordner für Vorher/Nachher (nur mit --senken)")
    ap.add_argument("--name", default="boss-r43")
    ap.add_argument("--messwerte", default="messwerte-neumischung.json", help="Dateiname der Messwerte in --runde-aus (nur mit --senken)")
    ap.add_argument("--spuren", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--von", type=float, default=28.0)
    ap.add_argument("--bis", type=float, default=44.0)
    ap.add_argument("--eingebaut", default=None, help="eingebaute OGG-Datei zum Vergleich der Mischung")
    ap.add_argument("--kandidaten", default="hat,arp,kick")
    a = ap.parse_args()
    if a.senken and not a.eingebaut:
        ap.error("--senken braucht --eingebaut (die Datei vor der Änderung, für Vorher/Nachher)")
    aus = Path(a.aus)
    aus.mkdir(parents=True, exist_ok=True)
    sd = pickle.loads(Path(a.spuren).read_bytes())
    if a.senken:
        senken = {x.split("=")[0]: float(x.split("=")[1]) for x in a.senken}
        neumischung(sd, senken, Path(a.runde_aus or aus / "runde2"), int(a.von), int(a.bis), a.eingebaut, a.name, a.messwerte)
        return
    g = lin(sd["g_db"])
    gesamt = [list(c) for c in sd["gesamt"]]
    n = len(gesamt[0])
    tr = {}
    for k in ("bett", "kick", "hat", "arp", "pumpe", "chor"):
        tr[k] = [[g * x for x in c] for c in sd[k]]
    # Rest = Hall-Sende (und die Ein-/Ausblende des Arps, hier ausserhalb des Fensters)
    summe = [[sum(tr[k][c][i] for k in tr) for i in range(n)] for c in range(2)]
    tr["hall"] = [[gesamt[c][i] - summe[c][i] for i in range(n)] for c in range(2)]
    fenster = {k: [schnitt(c, a.von, a.bis) for c in v] for k, v in tr.items()}
    mix = [schnitt(c, a.von, a.bis) for c in gesamt]

    info = {"von": a.von, "bis": a.bis, "g_db": sd["g_db"], "spuren": {}}
    # Probe gegen die eingebaute Datei: Rest der Mischung gegen die Ogg-Datei im Fenster
    if a.eingebaut:
        raw = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(a.eingebaut), "-f", "f32le", "-ac", "2", "-ar", str(SR), "-"],
                             capture_output=True).stdout
        arr = array.array("f")
        arr.frombytes(raw[: len(raw) // 4 * 4])
        i0, i1 = int(a.von * SR), int(a.bis * SR)
        l = [arr[2 * i] for i in range(i0, i1)]
        r = [arr[2 * i + 1] for i in range(i0, i1)]
        dl = [x - y for x, y in zip(gesamt[0][i0:i1], l)]
        dr = [x - y for x, y in zip(gesamt[1][i0:i1], r)]
        info["gegen_eingebaut"] = {"rms_eingebaut_db": round(rms_db([l, r]), 2), "rms_unterschied_db": round(rms_db([dl, dr]), 2),
                                   "abstand_db": round(rms_db([l, r]) - rms_db([dl, dr]), 1)}
    zeile = []
    pm = aus / "00-mischung-voll.wav"
    schreibe_wav(pm, mix)
    lm, pkm = lufs(pm)
    pm_rms = rms_db(mix)
    info["mischung"] = {"lufs": round(lm, 1), "spitze_dbfs": round(pkm, 1), "rms_dbfs": round(pm_rms, 1), "baender_db": baender(pm)}
    mono_leistung = sum(x * x for c in mix for x in c)
    for nr, (k, text) in enumerate(SPUREN, start=1):
        f = aus / ("%02d-%s.wav" % (nr, k))
        schreibe_wav(f, fenster[k])
        lu, pk = lufs(f)
        mono = [0.5 * (x + y) for x, y in zip(*fenster[k])]
        anteil = sum(x * x for c in fenster[k] for x in c) / mono_leistung
        info["spuren"][k] = dict(nr=nr, datei=f.name, text=text, lufs=round(lu, 1), lufs_gegen_mischung=round(lu - lm, 1), spitze_dbfs=round(pk, 1),
                                 rms_dbfs=round(rms_db(fenster[k]), 1), anteil_leistung=round(anteil, 3), crest_db=crest(fenster[k]),
                                 baender_db=baender(f), schwerpunkt_hz=round(schwerpunkt_hz(f)), anschlaege_je_s=round(anschlaege(mono), 1))
        print(k, json.dumps(info["spuren"][k]), flush=True)
    # Bilder und lauter angehobene Kopien (nur zum Erkennen; Hall zu leise), Pegel der Originale bleibt wie in der Mischung
    (aus / "laut").mkdir(exist_ok=True)
    (aus / "bilder").mkdir(exist_ok=True)
    for k, v in info["spuren"].items():
        quelle = aus / v["datei"]
        subprocess.run(["ffmpeg", "-y", "-nostdin", "-loglevel", "error", "-i", str(quelle), "-lavfi", "showspectrumpic=s=800x300:legend=0:scale=log",
                        str(aus / "bilder" / (quelle.stem + ".png"))], check=True)
        if k == "hall":
            continue
        gain = -23.0 - v["lufs"]
        subprocess.run(["ffmpeg", "-y", "-nostdin", "-loglevel", "error", "-i", str(quelle), "-af", "volume=%.2fdB,alimiter=limit=0.89" % gain,
                        str(aus / "laut" / quelle.name)], check=True)
        v["laut_gain_db"] = round(gain, 1)
    for k in a.kandidaten.split(","):
        for d in (3, 6):
            m = [[x - (1.0 - lin(-d)) * y for x, y in zip(mix[c], fenster[k][c])] for c in range(2)]
            f = aus / ("mix-%s-minus%ddb.wav" % (k, d))
            schreibe_wav(f, m)
            lu, pk = lufs(f)
            info.setdefault("mischungen", {})[f.name] = dict(lufs=round(lu, 1), spitze_dbfs=round(pk, 1), lufs_gegen_voll=round(lu - lm, 2))
    (aus / "messwerte.json").write_text(json.dumps(info, indent=1, ensure_ascii=False), encoding="utf-8")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    sys.exit(main())
