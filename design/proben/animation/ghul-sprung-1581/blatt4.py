"""Standbilder der Runde 4: r4-armhaltungen.png (von der Seite) und r4-armhaltungen-vorn.png (Spielersicht, 4 m). Aufruf: blatt4.py <Zielordner>
Gerendert ausserhalb des Spiels aus dem echten Modell samt Haut (textur.py), nicht im Spiel fotografiert."""
import os
import subprocess
import sys

import numpy as np

import bild
import runde4
import textur
from figur import GROESSE

SPALTEN = [("Ansage", 32), ("Absprung", 42), ("Flug", 56), ("Zuschlagen", 70), ("Landung", 78)]
ZEILEN = [("X", "A   Klauen hinter dem Rücken hochgezogen"), ("Y", "B   Arme angelegt, Kopf voran"), ("Z", "C   ein Arm ausgeholt, der andere angelegt")]
B, H, KOPF, BAND = 392, 392, 56, 46      # Zelle, Spaltenkoepfe, Zeilenband
SCHRIFT = "C\\:/Windows/Fonts/arialbd.ttf"


def zusammen(zellen, spalten, koepfe, h, ziel):
    b = zellen[0].shape[1]
    reihen = [np.full((KOPF, b * spalten, 3), 24, np.uint8)]
    for i in range(0, len(zellen), spalten):
        reihe = np.concatenate(zellen[i:i + spalten], 1)
        reihe[:, b::b] = 24
        reihen += [np.full((BAND, b * spalten, 3), 24, np.uint8), reihe]
    bild.png(ziel + ".roh.png", np.concatenate(reihen, 0))
    text = [(k, f"{b * i + b // 2}-text_w/2", 12, 34, "0xf0e8d0") for i, k in enumerate(koepfe)]
    text += [(z, "14", KOPF + i * (BAND + h) + 8, 30, "0xe0b060") for i, (_, z) in enumerate(ZEILEN)]
    filt = ",".join(f"drawtext=fontfile='{SCHRIFT}':text='{t}':x={x}:y={y}:fontsize={g}:fontcolor={f}" for t, x, y, g, f in text)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", ziel + ".roh.png", "-vf", filt, "-frames:v", "1", ziel], check=True)
    os.remove(ziel + ".roh.png")


def main(ordner):
    haut, seite, vorn = textur.Haut(), [], []
    bew = [runde4.FASSUNGEN[k]("treffer") for k, _ in ZEILEN]
    ecken = {}
    for b in bew:
        for _, t in SPALTEN:
            e = [p.copy() for p in b.mod.ecken(b.haltungen[t])]
            for p in e:
                p[:, 1] += b.hoehe(t)
            ecken[b, t] = e
    # Ein Massstab je Spalte, damit die Zeilen vergleichbar sind; jede Figur mittig.
    for b in bew:
        for name, t in SPALTEN:
            alle = [np.concatenate(ecken[x, t]) * GROESSE for x in bew]
            m = min((B - 24) / max(np.ptp(a[:, 2]) for a in alle), (H - 34) / max(np.ptp(a[:, 1]) for a in alle))
            a = np.concatenate(ecken[b, t]) * GROESSE
            mitte, tief, hoch = (a[:, 2].min() + a[:, 2].max()) / 2 / GROESSE, a[:, 1].min(), a[:, 1].max()
            boden = 18 if tief < .06 else H / 2 - (tief + hoch) / 2 * m
            seite.append(textur.seite(haut, b.mod, ecken[b, t], B, H, m, mitte, boden).clip(0, 255).astype(np.uint8))
        for t, fov, ziel in ((SPALTEN[0][1], 26, .72), (SPALTEN[2][1], 30, 1.55)):
            vorn.append(textur.vorn(haut, b.mod, ecken[b, t], 480, 420, 4, 0, fov=fov, ziel=ziel).clip(0, 255).astype(np.uint8))
    zusammen(seite, 5, [n for n, _ in SPALTEN], H, ordner + "/r4-armhaltungen.png")
    zusammen(vorn, 2, ["Ansage", "Flug"], 420, ordner + "/r4-armhaltungen-vorn.png")


if __name__ == "__main__":
    main(sys.argv[1])
