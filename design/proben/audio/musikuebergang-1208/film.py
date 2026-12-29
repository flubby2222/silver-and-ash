#!/usr/bin/env python3
"""Baut die vier Uebergangs-Filme (Heute, A, B, C) und ihre Messwerte (Issue #1208). Nichts wird abgespielt.

    python -X utf8 design/proben/audio/musikuebergang-1208/film.py --spuren tmp/spuren --clip tmp/clip --ziel tmp/film

Braucht spuren.py und aufnehmen.py vorher. Alle vier Filme zeigen dasselbe Bild und dieselben Spiel-Geraeusche
(SoundCues der Aufnahme x 0,7); nur die Musik ab dem Kampfende ist verschieden (bei C die ganze Musik im Kampf).
Schreibt je Film <name>.mp4 und <name>.png (Spektrogramm) und messwerte.md in --ziel.
"""
import argparse
import math
import subprocess
from array import array
from pathlib import Path

import lib as L

FPS, B, H = 30, 960, 540
RUHE_S = 3.0                      # Gang vor dem Kampf
NACHLAUF = 360                    # Ticks ohne Zeichen und ohne Verfolger (MusicBalance.CombatAfterTicks)
ZEICHEN = {"GhoulNoticed", "GhoulWindUp", "BatScreeched", "BatSpitWindUp", "CryptWardenWindUp",
           "CryptWardenRingWindUp", "GormWindUp", "RoomSealed"}          # CombatWatch.Signs
VORLAUF = 14                      # Ticks vom ersten Zeichen bis zum Einsatz (leadTicks)
FONT = r"C\:/Windows/Fonts/arialbd.ttf"
AUDIO = L.REPO / "assets" / "audio"
NACHSPIEL = 6.0                   # so lange laeuft der Film weiter, wenn die Ruhe erreicht ist
FILME = [("0-heute", "Heute", "4 s Überblendung an der nächsten Taktgrenze"),
         ("a-schlussschlag", "Weg A  Schlussschlag", "Trommeln laufen an, ein Schlag, Ausklang, Katakomben von vorn"),
         ("b-auslaufen", "Weg B  Auslaufen", "erst die Trommeln weg, dann Bass, dann die Melodie"),
         ("c-boden", "Weg C  Durchlaufender Boden", "die ruhige Musik hört nie auf, im Kampf kommt etwas darauf")]


def lies_protokoll(pfad):
    ev, cues, tot = [], [], None
    for z in Path(pfad).read_text(encoding="utf-8").splitlines():
        t = z.split()
        if t[0] == "EV":
            ev.append((int(t[1]), t[2]))
        elif t[0] == "CUE":
            cues.append((int(t[1]), t[3], float(t[4]), float(t[5]), t[6] == "1"))
        elif t[0] == "ALLDEAD":
            tot = int(t[1])
    return ev, cues, tot


def mono(pfad, cache={}):
    if pfad not in cache:
        roh = subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-i", str(pfad), "-ar", str(L.SR), "-ac", "1", "-f",
                              "f32le", "-"], check=True, capture_output=True, timeout=120).stdout
        cache[pfad] = array("f", roh)
    return cache[pfad]


def geraeusche(lang, teile):
    """Die Klaenge der Aufnahmen auf ihren Ticks; wie im Spiel hat jede Datei nur eine Stimme.
    teile: [(Startsekunde im Film, Cues, Dauer der Aufnahme im Film)]."""
    stimmen = []
    for ab, cues, dauer in teile:
        for tick, datei, laut, seite, stopp in cues:
            t = tick / 60
            if stopp or t >= dauer or not (AUDIO / datei).exists():
                continue
            start = round((ab + t) * L.SR)
            stimmen = [(s, x if k != datei else x[:max(0, start - s)], gl, gr, k) for s, x, gl, gr, k in stimmen]
            g = laut * 0.7
            stimmen.append((start, mono(AUDIO / datei), g * (1 - max(0.0, seite)), g * (1 + min(0.0, seite)), datei))
    out = L.stille(lang)
    n = len(out) // 2
    for s, x, gl, gr, _ in stimmen:
        for i in range(min(len(x), n - s)):
            out[2 * (s + i)] += x[i] * gl
            out[2 * (s + i) + 1] += x[i] * gr
    return out


def raster(ab, takt, fruehestens):
    """Erste Sekunde >= fruehestens im Raster ab + n x takt."""
    return ab + math.ceil((fruehestens - ab) / takt - 1e-9) * takt


def musik(name, z, k):
    """Die Musikspur eines Films und die Zeiten (Uebergang ab, Ruhe ab). z: Zeiten, k: Klaenge."""
    lang, c0, n = z["lang"], z["einsatz"], z["nachlauf"]
    out = L.stille(lang)
    ein = lambda s: L.rampe(0.0, 1.0, 0.0, s)
    if name == "c-boden":
        T = raster(0.0, 2.0, n)                         # Taktgrenze der Katakomben (laufen seit Filmbeginn)
        ruhe = T + 2.0
        duck = 10 ** (k["duck_db"] / 20)
        huelle = L.mal(L.rampe(1.0, duck, c0, 1.0), L.rampe(1.0, 1 / duck, T, 1.0))    # zurueck in 1 s, sonst sackt es ab
        L.lege(out, 0.0, k["kata"], huelle=huelle)
        L.lege(out, c0, k["boden"], ab=c0 % 64, dauer=ruhe - c0, huelle=L.mal(ein(1.0), L.rampe(1.0, 0.0, T - c0, 2.0, "cos")))
        return out, T, ruhe

    T = raster(c0, 2.0, n)                              # Taktgrenze des Kampfstuecks
    L.lege(out, 0.0, k["kata"], dauer=c0 + 1.0, huelle=L.rampe(1.0, 0.0, c0, 1.0))
    jagd_bis = T + (4.0 if name == "0-heute" else 0.25)
    aus = L.rampe(1.0, 0.0, T - c0, jagd_bis - T)
    L.lege(out, c0, k["jagd"], dauer=jagd_bis - c0, huelle=L.mal(ein(1.0), aus))
    if name == "0-heute":
        L.lege(out, T, k["kata"], ab=T % 64, huelle=ein(4.0))
        return out, T, T + 4.0
    if name == "a-schlussschlag":
        L.lege(out, T, k["schluss"], schleife=False)
        L.lege(out, T + 2.5, k["kata"], huelle=L.rampe(0.0, 1.0, 0.0, 2.5, "cos"))     # von vorn
        return out, T, T + 5.0
    L.lege(out, T, k["abstieg"], schleife=False)
    L.lege(out, T + 2.0, k["kata"], huelle=L.rampe(0.0, 1.0, 0.0, 4.0, "cos"))          # von vorn
    return out, T, T + 6.0


def phasen(name, z, T, ruhe):
    kampf = "Kampfmusik (Platzhalter, der Track kommt neu)"
    if name == "c-boden":
        kampf = "ruhige Musik etwas leiser, darauf die Kampfschicht (Platzhalter)"
    return [(0.0, z["einsatz"], "RUHE", "0x8fa6d8", "ruhige Musik der Katakomben"),
            (z["einsatz"], z["tot_s"], "KAMPF", "0xe05050", kampf),
            (z["tot_s"], T, "KAMPF VORBEI", "0xe09030", "die Kampfmusik läuft noch: das Spiel wartet 6 s"),
            (T, ruhe, "ÜBERGANG", "0xc080f0", "die Stelle, um die es geht"),
            (ruhe, z["lang"], "RUHE", "0x8fa6d8", "ruhige Musik der Katakomben")]


def video(name, ordner, ziel, z, ton, titel, unter, liste):
    ziel.parent.mkdir(parents=True, exist_ok=True)
    (ordner / "ton.f32").write_bytes(ton.tobytes())
    filt = ["fps=30", f"drawbox=x=0:y=0:w={B}:h=62:color=black@0.62:t=fill",
            f"drawbox=x=0:y={H - 70}:w={B}:h=70:color=black@0.62:t=fill"]
    def schreib(nr, text):
        (ordner / f"t{nr}.txt").write_text(text, encoding="utf-8")
        return f"t{nr}.txt"
    filt.append(f"drawtext=fontfile='{FONT}':expansion=none:textfile={schreib('a', titel)}:fontcolor=white:fontsize=26:x=(w-tw)/2:y=8")
    filt.append(f"drawtext=fontfile='{FONT}':expansion=none:textfile={schreib('b', unter)}:fontcolor=0xd8d0c0:fontsize=16:x=(w-tw)/2:y=39")
    for i, (von, bis, wort, farbe, zeile) in enumerate(phasen(name, z, z["T"], z["ruhe"])):
        wann = f"enable='between(t,{von:.3f},{bis - 0.001:.3f})'"
        filt.append(f"drawbox=x=0:y={H - 70}:w=14:h=70:color={farbe}:t=fill:{wann}")
        filt.append(f"drawtext=fontfile='{FONT}':expansion=none:textfile={schreib(f'w{i}', wort)}:fontcolor={farbe}:fontsize=30:"
                    f"borderw=1:bordercolor=black:x=28:y={H - 60}:{wann}")
        filt.append(f"drawtext=fontfile='{FONT}':expansion=none:textfile={schreib(f'z{i}', zeile)}:fontcolor=white:fontsize=17:x=28:"
                    f"y={H - 25}:{wann}")
    filt.append("format=yuv420p")
    subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-y", "-f", "concat", "-safe", "0", "-i", str(liste.resolve()),
                    "-f", "f32le", "-ar", str(L.SR), "-ac", "2", "-i", "ton.f32", "-vf", ",".join(filt), "-t",
                    f"{z['lang']:.3f}", "-c:v", "libx264", "-preset", "medium", "-crf", "24", "-c:a", "aac", "-b:a", "192k",
                    "-movflags", "+faststart", str(ziel.resolve())], cwd=ordner, check=True, timeout=900)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--spuren", required=True)
    p.add_argument("--clip", required=True)
    p.add_argument("--ziel", required=True)
    o = p.parse_args()
    S, C, Z = Path(o.spuren), Path(o.clip).resolve(), Path(o.ziel).resolve()
    arbeit = Z / "arbeit"
    arbeit.mkdir(parents=True, exist_ok=True)

    ev_r, cues_r, _ = lies_protokoll(C / "mu-ruhe.txt")
    ev, cues, tot = lies_protokoll(C / "mu-kampf.txt")
    zeichen = [t for t, n in ev if n in ZEICHEN]
    erstes, letztes = zeichen[0], zeichen[-1]
    z = dict(einsatz=RUHE_S + (erstes + VORLAUF) / 60, tot_s=RUHE_S + tot / 60,
             nachlauf=RUHE_S + (max(letztes, tot) + NACHLAUF) / 60)
    print(f"erstes Zeichen Tick {erstes}, letztes Zeichen Tick {letztes}, alle tot Tick {tot}", flush=True)

    k = dict(kata=L.lies(AUDIO / "musik-katakomben.ogg", L.SPIEL))
    for name in ("jagd", "schluss", "abstieg"):
        k[name] = L.lies(S / f"{name}.wav", L.SPIEL)
    # Das Auslaufen soll so laut einsetzen wie das Stueck ohne Schlagzeug (-26 LUFS in der Datei); gerendert liegt es darunter.
    k["abstieg"] = array("f", (v * 10 ** (5 / 20) for v in k["abstieg"]))
    boden = L.stille(64.0)
    for name in ("schlagzeug", "bass", "melodie"):
        L.lege(boden, 0.0, L.lies(S / f"boden-{name}.wav", L.SPIEL))
    # Weg C: im Kampf die Katakomben um 4 dB leiser, die Schicht so laut, dass beide zusammen so laut sind wie heute.
    k["duck_db"] = -4.0
    ziel_lufs, kata_lufs, boden_lufs = L.lufs(k["jagd"]), L.lufs(k["kata"]), L.lufs(boden)
    rest = 10 ** (ziel_lufs / 10) - 10 ** ((kata_lufs + k["duck_db"]) / 10)
    anheben = 10 * math.log10(rest) - boden_lufs
    k["boden"] = array("f", (v * 10 ** (anheben / 20) for v in boden))
    print(f"Weg C: Schicht {anheben:+.1f} dB, Katakomben im Kampf {k['duck_db']:+.1f} dB", flush=True)

    # Filmlaenge: bis 6 s nach der spaetesten Ruhe, hoechstens 40 s
    spaet = raster(z["einsatz"], 2.0, z["nachlauf"]) + 6.0
    z["lang"] = round(min(40.0, spaet + NACHSPIEL) * FPS) / FPS
    bilder_ruhe = sorted((C / "mu-ruhe").glob("frame-*.png"))[:round(RUHE_S * FPS)]
    bilder_kampf = sorted((C / "mu-kampf").glob("frame-*.png"))[:round((z["lang"] - RUHE_S) * FPS)]
    liste = arbeit / "bilder.txt"
    liste.write_text("".join(f"file '{f.as_posix()}'\nduration {1 / FPS:.8f}\n" for f in bilder_ruhe + bilder_kampf),
                     encoding="utf-8")
    fx = geraeusche(z["lang"], [(0.0, cues_r, RUHE_S), (RUHE_S, cues, z["lang"] - RUHE_S)])

    zeilen = ["# Messwerte der Uebergangs-Filme (Issue #1208)", "",
              f"Zeiten im Film: Kampfmusik ab {z['einsatz']:.2f} s, letzter Gegner tot {z['tot_s']:.2f} s, "
              f"Nachlauf zu Ende {z['nachlauf']:.2f} s. Weg C: Schicht {anheben:+.1f} dB, Katakomben im Kampf "
              f"{k['duck_db']:+.1f} dB.", "",
              "| Film | Laenge s | Uebergang ab s | Ruhe ab s | Spitze dBFS | mittel LUFS (mit Geraeuschen) | "
              "Musik: Kampf LUFS | Musik: Uebergang LUFS | Musik: Ruhe LUFS | groesster Sprung 100 ms dB |",
              "|---|---|---|---|---|---|---|---|---|---|"]
    for name, titel, unter in FILME:
        m, T, ruhe = musik(name, z, k)
        z["T"], z["ruhe"] = T, ruhe
        ton = array("f", (a + b for a, b in zip(m, fx)))
        video(name, arbeit, Z / f"{name}.mp4", z, ton, titel, unter, liste)
        teil = lambda a, b: m[2 * round(a * L.SR):2 * round(b * L.SR)]
        mom = dict((round(t, 1), v) for t, v in L.momentan(m))
        # groesste Aenderung der momentanen Lautheit von einem 100-ms-Schritt zum naechsten rund um den Uebergang
        werte = [v for t, v in sorted(mom.items()) if T - 0.5 <= t <= ruhe + 1.0]
        sprung = max(abs(b - a) for a, b in zip(werte, werte[1:]))
        sp = L.spitze_rms(ton)[0]
        zeilen.append(f"| {name}.mp4 | {z['lang']:.1f} | {T:.2f} | {ruhe:.2f} | {sp:.1f} | {L.lufs(ton):.1f} | "
                      f"{L.lufs(teil(z['einsatz'] + 2, z['tot_s'])):.1f} | {L.lufs(teil(T, ruhe)):.1f} | "
                      f"{L.lufs(teil(ruhe, z['lang'])):.1f} | {sprung:.1f} |")
        # Spektrogramm nur der Musik, 8 s vor dem Uebergang bis Filmende
        subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-y", "-f", "f32le", "-ar", str(L.SR), "-ac", "2", "-i", "-",
                        "-lavfi", "showspectrumpic=s=900x360:legend=1:scale=log:stop=8000", "-frames:v", "1",
                        str(Z / f"{name}.png")], input=teil(T - 8, z["lang"]).tobytes(), check=True, timeout=300)
        print(f"{name}: Uebergang {T:.2f} s, Ruhe {ruhe:.2f} s, Spitze {sp:.1f} dBFS", flush=True)
    zeilen += ["", "Spektrogramm je Film: <name>.png, nur die Musik, ab 8 s vor dem Uebergang."]
    (Z / "messwerte.md").write_text("\n".join(zeilen) + "\n", encoding="utf-8")
    (arbeit / "ton.f32").unlink()
    print("FERTIG")


if __name__ == "__main__":
    main()
