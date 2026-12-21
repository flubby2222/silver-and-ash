# Eichtabelle: jede Achse einzeln ausschlagen lassen (Vorzeichen im Bild erkennen). Aufruf: python kalibrierung.py <ausgabe.csv> <spalten> <Zeilen>
import sys
out, cols, n = sys.argv[1], int(sys.argv[2]), int(sys.argv[3])
amp = [0.05, 0.05, 0.05, 12, 12, 30] if cols == 6 else [0.05, 0.05, 0.05, 20, 20, 20, 8]
seg = n // (cols + 1)
rows = []
for r in range(n + 1):
    k = r // seg
    row = [0.0] * cols
    if k < cols:
        u = (r % seg) / seg
        row[k] = amp[k] * min(1.0, 1 - abs(2 * u - 1) * 1.0 + 0.0 if False else (1 if 0.25 < u < 0.75 else (u / 0.25 if u <= 0.25 else (1 - u) / 0.25)))
    rows.append(row)
open(out, "w").write("\n".join(",".join("%.5f" % v for v in row) for row in rows) + "\n")
