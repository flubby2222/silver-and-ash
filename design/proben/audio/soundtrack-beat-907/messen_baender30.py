"""Pegel je Frequenzband nur ueber die Bass-Takte (Runde 30, Issue #907), und Differenzsignal zweier Dateien.

Aufruf:  python messen_baender30.py <datei1> <datei2> ...            Tabelle Band-RMS (dBFS) der Dateien
         python messen_baender30.py --diff <a> <b>                    Pegel von (a minus b) relativ zu a und zu b, ueber die Bass-Takte
Optionen: --bpm 120 (Takt 240/BPM), --takte 6-15,20-28 (0-basiert, einschliesslich), --durchlaeufe 2 (Stuecke werden doppelt gerendert)
Alle Dateipfade im Format D:/... (ffmpeg aus Python).
"""
import re
import subprocess
import sys

BAENDER = [(20, 60), (60, 120), (120, 250), (250, 500), (500, 1000), (1000, 2000)]


def bereiche(bpm, takte, durchlaeufe, dauer):
    bar = 240.0 / bpm
    out = []
    for k in range(durchlaeufe):
        for a, e in takte:
            out.append((k * dauer + a * bar, k * dauer + (e + 1) * bar))
    return out


def ausdruck(be):
    return "+".join("between(t,%.3f,%.3f)" % b for b in be)


def rms(filtergraph, dateien):
    cmd = ["ffmpeg", "-nostdin", "-hide_banner"]
    for d in dateien:
        cmd += ["-i", d]
    cmd += ["-filter_complex", filtergraph, "-map", "[o]", "-f", "null", "-"]
    p = subprocess.run(cmd, capture_output=True, text=True)
    teile = p.stderr.split("Overall")
    m = re.search(r"RMS level dB:\s*(-?[\d.]+|-inf)", teile[-1])
    return float(m.group(1)) if m else float("nan")


def main():
    args = sys.argv[1:]
    bpm, takte, dl, diff = 120, [(6, 15), (20, 28)], 2, False
    dateien = []
    i = 0
    while i < len(args):
        a = args[i]
        if a == "--bpm":
            bpm = int(args[i + 1]); i += 2
        elif a == "--takte":
            takte = [tuple(int(x) for x in t.split("-")) for t in args[i + 1].split(",")]; i += 2
        elif a == "--durchlaeufe":
            dl = int(args[i + 1]); i += 2
        elif a == "--diff":
            diff = True; i += 1
        else:
            dateien.append(a); i += 1
    dauer = 32 * 240.0 / bpm
    be = bereiche(bpm, takte, dl, dauer)
    sel = "aselect='%s',astats=metadata=0:reset=0" % ausdruck(be)
    if diff:
        a, b = dateien
        pa = rms("[0:a]%s[o]" % sel, [a])
        pb = rms("[0:a]%s[o]" % sel, [b])
        pd = rms("[1:a]volume=-1[n];[0:a][n]amix=inputs=2:normalize=0,%s[o]" % sel, [a, b])
        print("Bass-Takte %s: RMS a %.1f dBFS, b %.1f dBFS, a minus b %.1f dBFS -> Differenz relativ zu a %.1f dB, relativ zu b %.1f dB" % (takte, pa, pb, pd, pd - pa, pd - pb))
        return
    print("Datei | " + " | ".join("%d-%d" % b for b in BAENDER) + " | gesamt")
    for d in dateien:
        zeilen = []
        for lo, hi in BAENDER:
            f = "[0:a]highpass=f=%d:p=2,highpass=f=%d:p=2,lowpass=f=%d:p=2,lowpass=f=%d:p=2,%s[o]" % (lo, lo, hi, hi, sel)
            zeilen.append("%.1f" % rms(f, [d]))
        ges = rms("[0:a]%s[o]" % sel, [d])
        print("%s | %s | %.1f" % (d.split("/")[-1], " | ".join(zeilen), ges))


if __name__ == "__main__":
    main()
