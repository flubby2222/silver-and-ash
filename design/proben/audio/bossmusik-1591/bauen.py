#!/usr/bin/env python3
"""Probe #1591: Percussion-Abschnitt = Takte 25-32 ohne Pumpe, als Takte 35-42 hinter den Ausklang gehängt.

  python design/proben/audio/bossmusik-1591/bauen.py --spuren <spuren43.pkl> --tmp <ordner> --film <Ausgabeordner>

<spuren43.pkl> kommt aus tools/audio/musik_spuren_bauen.py (Anleitung dort). Ausgangsdatei ist assets/audio/musik-boss-r43.ogg
im Stand BASIS. Gleiche Kette wie die eingebaute Datei: Hi-Hat 9 dB leiser (#1255), libvorbis q5, Verstärkung mit
Begrenzer (+3 dB, #1582); nur die Pumpe fehlt, und die Gesamtverstärkung des Stücks bleibt (nichts wird neu normiert).
Schreibt <tmp>/musik-boss-r43.ogg (42 Takte), <Ausgabe>/bossmusik-1591-r3.mp4 und <Ausgabe>/messwerte.json.
Rechnet nur Dateien, spielt nichts ab.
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

REPO = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(REPO / "tools" / "audio"))
sys.path.insert(0, str(REPO / "design" / "proben" / "audio" / "laut-1582"))
sys.dont_write_bytecode = True
import bauen as laut  # noqa: E402
import musik_spuren_proben as proben  # noqa: E402

BASIS = "4ae1b72e"
SR = 44100
BAR = 88200
BITGENAU = ["-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact"]


def ffmpeg(*args):
    subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-v", "error", "-y", *map(str, args)], check=True, timeout=600)


def lies(pfad):
    raw = subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-i", str(pfad), "-f", "f32le", "-ac", "2", "-ar", str(SR), "-"],
                         capture_output=True, check=True, timeout=300).stdout
    a = array.array("f")
    a.frombytes(raw)
    return [a[0::2], a[1::2]]


def schreibe_float(pfad, ch):
    roh = array.array("f", [0.0]) * (2 * len(ch[0]))
    roh[0::2], roh[1::2] = array.array("f", ch[0]), array.array("f", ch[1])
    subprocess.run(["ffmpeg", "-nostdin", "-v", "error", "-y", "-f", "f32le", "-ac", "2", "-ar", str(SR), "-i", "-",
                    "-c:a", "pcm_f32le", str(pfad)], input=roh.tobytes(), check=True, timeout=300)


def kette(mix, tmp, name):
    """Die Kette der eingebauten Datei bis vor die letzte Kodierung: 16 Bit -> Vorbis q5 -> +3 dB mit Begrenzer (float)."""
    wav, ogg, laut_wav = tmp / (name + ".wav"), tmp / (name + ".ogg"), tmp / (name + "-laut.wav")
    proben.schreibe_wav(wav, mix)
    ffmpeg("-i", wav, "-c:a", "libvorbis", "-q:a", "5", "-map_metadata", "-1", ogg)
    laut.laute(ogg, laut_wav, laut.VORSCHLAG["b"]["boss"], laut.DECKE["boss"], ["-c:a", "pcm_f32le", *BITGENAU])
    return laut_wav


def takte(ch, von, bis):
    """Takte von..bis (1-basiert, einschließlich)."""
    return [c[(von - 1) * BAR:bis * BAR] for c in ch]


def energie(ch):
    return sum(x * x for c in ch for x in c)


def db(verh):
    return 10.0 * math.log10(max(verh, 1e-20))


def unterschied(a, b):
    """Unterschied a-b gegen b in dB (negativ: klein)."""
    return round(db(energie([[x - y for x, y in zip(p, q)] for p, q in zip(a, b)]) / max(energie(b), 1e-20)), 1)


def anteil(rest, spur):
    """Wie viel der Spur steckt in rest? Projektion: 1 = in Originalstärke, 0 = nicht enthalten."""
    return sum(x * y for r, s in zip(rest, spur) for x, y in zip(r, s)) / max(energie(spur), 1e-20)


def lufs(ch, tmp):
    p = tmp / "lufs.wav"
    schreibe_float(p, ch)
    return round(proben.lufs(p)[0], 2)


# ---- Film ---------------------------------------------------------------------------------------------------------
# (Name im Bild, erster Takt der Datei, Zahl der Takte)
ABLAUF = [("Phase 1 (3a)", 1, 8), ("Percussion (3b, ohne Pumpe)", 35, 8), ("Phase-1-Schleife (3a)", 3, 6),
          ("Riser - Einleitung Phase 2", 9, 8), ("Phase 2: Drop", 17, 8), ("Phase 2: Schleife", 25, 4)]
SCHLAG = set(range(3, 16)) | set(range(17, 33))
KLAENGE = [("1 Kick", SCHLAG), ("2 Hi-Hat", SCHLAG), ("3a Arpeggio langsam", set(range(3, 9))),
           ("3b Arpeggio schnell", set(range(9, 17)) | set(range(25, 33))), ("3c Arpeggio hoch", set(range(17, 25))),
           ("4 Pumpe", set(range(17, 33))), ("5 Basspuls", set(range(1, 35))), ("6 Orgel-Chor", set(range(1, 35))),
           ("7 Glocke", {1, 9, 13, 17, 25, 29}), ("8 Riser-Chor", set(range(9, 17)))]


def spielt(klang, takte_des_klangs, takt):
    """Ob der Klang im Datei-Takt spielt; 35-42 sind die Takte 25-32 ohne Pumpe."""
    if takt >= 35:
        return klang != "4 Pumpe" and takt - 10 in takte_des_klangs
    return takt in takte_des_klangs


def film(ton, ziel, tmp):
    font = "fontfile='C\\:/Windows/Fonts/arial.ttf'"
    fett = "fontfile='C\\:/Windows/Fonts/arialbd.ttf'"
    x0, b, y0, h = 300, 22, 240, 36
    gesamt = sum(n for _, _, n in ABLAUF)

    def text(name, inhalt):
        (tmp / name).write_text(inhalt, encoding="utf-8")
        return f"textfile={name}"

    v = [f"drawtext={fett}:{text('t-titel.txt', 'Bossmusik: Phase 1 ohne Pumpe (#1591)')}:fontsize=34:fontcolor=0xE8D9B0:x=40:y=24"]
    for z, (klang, menge) in enumerate(KLAENGE):
        y = y0 + z * h
        v.append(f"drawtext={font}:{text(f't-k{z}.txt', klang)}:fontsize=22:fontcolor=0xD0D0D0:x=40:y={y + 6}")
    film_takt = 0
    for s, (name, erster, n) in enumerate(ABLAUF):
        x = x0 + film_takt * b
        v.append(f"drawbox=x={x}:y={y0 - 34}:w={n * b - 4}:h=8:color={'0x7090C0' if s < 3 else '0xC06050'}:t=fill")
        zeit = f"between(t\\,{film_takt * 2}\\,{(film_takt + n) * 2 - 0.001})"
        v.append(f"drawtext={fett}:{text(f't-s{s}.txt', name)}:fontsize=44:fontcolor=white:x=40:y=90:enable='{zeit}'")
        datei = text(f"t-d{s}.txt", f"Datei-Takte {erster}-{erster + n - 1}")
        v.append(f"drawtext={font}:{datei}:fontsize=24:fontcolor=0xA0A0A0:x=40:y=150:enable='{zeit}'")
        for i in range(n):
            for z, (klang, menge) in enumerate(KLAENGE):
                farbe = "0xC8952E" if spielt(klang, menge, erster + i) else "0x2E2E2E"
                v.append(f"drawbox=x={x0 + (film_takt + i) * b}:y={y0 + z * h}:w={b - 3}:h={h - 6}:color={farbe}:t=fill")
        film_takt += n
    fuss = text("t-fuss.txt", "Blau = Phase 1, Rot = Phase 2. Hell = der Klang spielt in diesem Takt (1 Takt = 2 s).")
    v.append(f"drawtext={font}:{fuss}:fontsize=20:fontcolor=0xA0A0A0:x=40:y={y0 + len(KLAENGE) * h + 16}")
    graph = (f"[0:v]{','.join(v)}[a];color=white:s=3x{len(KLAENGE) * h}:r=25[c];"
             f"[a][c]overlay=x='{x0}+t*{b / 2}':y={y0}:shortest=1[v]")
    (tmp / "filter.txt").write_text(graph, encoding="utf-8")
    subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-v", "error", "-y", "-f", "lavfi", "-i",
                    f"color=0x141414:s=1280x660:r=25:d={gesamt * 2}", "-i", str(ton.resolve()), "-/filter_complex", "filter.txt",
                    "-map", "[v]", "-map", "1:a", "-c:v", "libx264", "-preset", "veryfast", "-threads", "2", "-pix_fmt", "yuv420p",
                    "-c:a", "aac", "-b:a", "256k", "-t", str(gesamt * 2), "-movflags", "+faststart", str(ziel.resolve())],
                   cwd=tmp, check=True, timeout=900)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--spuren", required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--film", required=True)
    a = ap.parse_args()
    tmp, aus = Path(a.tmp).resolve(), Path(a.film)
    tmp.mkdir(parents=True, exist_ok=True)
    aus.mkdir(parents=True, exist_ok=True)
    sd = pickle.loads(Path(a.spuren).read_bytes())
    g = proben.lin(sd["g_db"])
    hat = (1.0 - proben.lin(-9.0)) * g
    mix = [[x - hat * y for x, y in zip(sd["gesamt"][c], sd["hat_blend"][c])] for c in range(2)]
    ohne = [[x - g * y for x, y in zip(mix[c], sd["pumpe"][c])] for c in range(2)]
    pumpe = [[g * y for y in c] for c in sd["pumpe"]]
    chor = [[g * y for y in c] for c in sd["chor"]]

    eingebaut = tmp / "eingebaut.ogg"
    eingebaut.write_bytes(subprocess.run(["git", "-C", str(REPO), "show", BASIS + ":assets/audio/musik-boss-r43.ogg"],
                                         capture_output=True, check=True, timeout=60).stdout)
    alt = lies(eingebaut)
    assert len(alt[0]) == 34 * BAR, len(alt[0])

    # Nachweis, dass die Spuren das eingebaute Stück ergeben: dieselbe Kette mit Pumpe
    mit_wav = kette(mix, tmp, "mit")
    mit_ogg = tmp / "mit-q6.ogg"
    ffmpeg("-i", mit_wav, "-c:a", "libvorbis", "-q:a", "6", *BITGENAU, mit_ogg)
    nachbau = lies(mit_ogg)
    ohne_laut = lies(kette(ohne, tmp, "ohne"))
    neu_teil = takte(ohne_laut, 25, 32)

    # Takte 1-34 bleiben unverändert: kodiert wird derselbe Eingang wie beim eingebauten Stück (q6), nur länger. Vorbis
    # arbeitet der Reihe nach, also entstehen für 1-34 dieselben Samples.
    mit_takte = lies(mit_wav)
    ganz = [mit_takte[c] + neu_teil[c] for c in range(2)]
    wav = tmp / "neu.wav"
    schreibe_float(wav, ganz)
    ziel_ogg = tmp / "musik-boss-r43.ogg"
    ffmpeg("-i", wav, "-c:a", "libvorbis", "-q:a", "6", *BITGENAU, ziel_ogg)
    neu = lies(ziel_ogg)
    assert len(neu[0]) == 42 * BAR, len(neu[0])

    # Film: dieselben Takte in der Reihenfolge des Spiels, sample-genau aneinander
    stueck = [array.array("f"), array.array("f")]
    marken, film_takt = [], 0
    for i, (name, erster, n) in enumerate(ABLAUF):
        for c in range(2):
            stueck[c] += takte(neu, erster, erster + n - 1)[c]
        if i:
            t = film_takt * 2
            marken.append(f"{t // 60}:{t % 60:02d}.000\tNAHT\t{ABLAUF[i - 1][0]} -> {name}")
        film_takt += n
    ton = tmp / "film-ton.wav"
    schreibe_float(ton, stueck)
    film(ton, aus / "bossmusik-1591-r3.mp4", tmp)
    gehoert = lies(aus / "bossmusik-1591-r3.mp4")

    # Messung im fertigen Film: Rest = Filmton minus (Stück mit Pumpe minus Pumpenspur); was davon ist Pumpe?
    pumpe_laut = [[x - y for x, y in zip(mit_takte[c], ohne_laut[c])] for c in range(2)]
    nackt = [[x - y for x, y in zip(ohne[c], chor[c])] for c in range(2)]
    ref = lies(kette(nackt, tmp, "nackt"))  # Stück ohne Pumpe und ohne Chor-Riser
    chor_laut = [[x - y for x, y in zip(ohne_laut[c], ref[c])] for c in range(2)]
    werte_je = {"pumpe": (pumpe_laut, range(17, 33)), "chor_riser": (chor_laut, range(9, 17))}
    im_film = {k: {} for k in werte_je}
    film_takt = 0
    for name, erster, n in ABLAUF:
        datei = erster - 10 if erster >= 35 else erster
        for k, (spur, herkunft) in werte_je.items():
            gefunden = []
            for i in range(n):
                ist = takte(gehoert, film_takt + i + 1, film_takt + i + 1)
                grund = takte(ref, datei + i, datei + i)
                rest = [[x - y for x, y in zip(p, q)] for p, q in zip(ist, grund)]
                if name.startswith(("Phase 1", "Percussion")):  # gegen jeden Takt, in dem die Spur klingt
                    gefunden.append(max(abs(anteil(rest, takte(spur, t, t))) for t in herkunft))
                else:
                    if datei + i in herkunft:
                        gefunden.append(anteil(rest, takte(spur, datei + i, datei + i)))
            if gefunden:
                phase1 = name.startswith(("Phase 1", "Percussion"))
                im_film[k][name] = round(max(gefunden) if phase1 else sum(gefunden) / len(gefunden), 3)
        film_takt += n

    marks = tmp / "marken.txt"
    marks.write_text("\n".join(marken) + "\n", encoding="utf-8")
    film_wav = tmp / "film-dekodiert.wav"
    proben.schreibe_wav(film_wav, gehoert)
    naht = subprocess.run([sys.executable, str(REPO / "tools" / "audio" / "naht_pruefen.py"), "--wav", str(film_wav), "--marks", str(marks)],
                          capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=300)
    werte = {
        "frames": len(neu[0]),
        "nachbau_gegen_eingebaut_db": unterschied(nachbau, alt),
        "takte_1_34_nach_neukodierung_db": unterschied(takte(neu, 1, 34), alt),
        "takte_1_34_groesste_abweichung": round(max(abs(x - y) for p, q in zip(takte(neu, 1, 34), alt) for x, y in zip(p, q)), 4),
        "lufs": {"takte 3-8": lufs(takte(neu, 3, 8), tmp), "neu 35-42": lufs(takte(neu, 35, 42), tmp),
                 "alt 25-32 mit Pumpe": lufs(takte(neu, 25, 32), tmp), "takte 1-8": lufs(takte(neu, 1, 8), tmp)},
        "pumpe_anteil_im_film": im_film["pumpe"],
        "chor_riser_anteil_im_film": im_film["chor_riser"],
        "spitze_in_den_quellspuren_takte_1_8_und_25_32_bzw_35_42": {
            "chor": max(abs(x) for c in takte(chor, 1, 8) + takte(chor, 25, 32) for x in c),
            "pumpe_1_8": max(abs(x) for c in takte(pumpe, 1, 8) for x in c),
        },
        "erste_abweichung_1_34_takt": next((1 + i // BAR for i in range(34 * BAR) if neu[0][i] != alt[0][i] or neu[1][i] != alt[1][i]), None),
        "naehte_exit": naht.returncode,
        "naehte": naht.stdout,
    }
    (aus / "messwerte.json").write_text(json.dumps(werte, indent=1, ensure_ascii=False), encoding="utf-8")
    print(json.dumps(werte, indent=1, ensure_ascii=False))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
