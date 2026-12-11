"""Die sechs Klaenge einzeln rendern, als WAV (mono) in einen Ordner schreiben und die Kennzahlen ausgeben (gleiche Messung wie bei den Vorlagen).
Aufruf: python klaenge_pruefen31.py <ordner>
"""
import sys
import time
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import klang_r31 as KL  # noqa: E402
import messen_vorlage31 as MV  # noqa: E402
from synth import write_wav  # noqa: E402

QUELLEN = {
    "kick": lambda: KL.kick(), "snare": lambda: KL.snare(), "hihat": lambda: KL.hihat(),
    "bass": lambda: KL.bass(40 - 12, 2.0), "lead": lambda: KL.lead(64, 1.5),
    "gitarre-gedaempft": lambda: KL.gitarre_gedaempft(40), "gitarre-offen": lambda: KL.gitarre_offen(40),
}

if __name__ == "__main__":
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    for k, fn in QUELLEN.items():
        t = time.time()
        x = fn()
        p = out / (k + ".wav")
        write_wav(p, [x])
        print("%s: %.1f s gerechnet" % (k, time.time() - t), flush=True)
        MV.messen(str(p).replace("\\", "/"))
