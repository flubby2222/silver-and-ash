"""Gegenprobe fuer Erweiterungen von mantel_lib: zwei Fassungen (etwa main und Branch) mit Standardwerten rechnen und alle Ergebnisse per md5 vergleichen.

Aufruf: blender --background --factory-startup --python tools/models/mantel_bitvergleich.py -- <jaeger.glb> <mantel_lib_alt.py> <mantel_lib_neu.py>
        [--symmetrie rechts|links] [--szenarien ruhe,lauf,...]
Alte Fassung holen: git show origin/main:tools/models/mantel_lib.py > <ordner>/mantel_lib.py (sie braucht nur math und numpy).
Laufzeit: etwa 40 Minuten fuer beide Fassungen und alle acht Szenarien, weil folge_cache ohne Cache rechnet (mit --szenarien
auf mehrere Prozesse verteilen). Geprueft wird eine Symmetrie (--symmetrie, Vorgabe "rechts"; "links" = coat_r wird Spiegelbild
von coat_l, Issue #1134), grenzen=True und die Standardwerte; neue Schalter muessen per Vorgabe aus sein.
Ausgabe: je Szenario "GP <name> BITGLEICH|UNGLEICH", am Ende "GP FEHLER n". (Entstanden zu #937.)
"""
import importlib.util, sys, os, hashlib
import numpy as np
import argparse
ap = argparse.ArgumentParser()
ap.add_argument("glb"); ap.add_argument("lib_alt"); ap.add_argument("lib_neu")
ap.add_argument("--symmetrie", default="rechts", choices=("rechts", "links"))
ap.add_argument("--szenarien", default="ruhe,wind_vorn,wind_hinten,wind_links,wind_rechts,boeig,lauf,drehung")
opt = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
glb, lib_alt, lib_neu, SYM = opt.glb, opt.lib_alt, opt.lib_neu, opt.symmetrie
def lade(name, pfad):
    sys.path.insert(0, os.path.dirname(pfad))
    s = importlib.util.spec_from_file_location(name, pfad); m = importlib.util.module_from_spec(s); s.loader.exec_module(m)
    sys.path.pop(0); return m
def flach(x, pre=""):
    if isinstance(x, dict):
        for k in sorted(x): yield from flach(x[k], pre + "." + str(k))
    elif isinstance(x, (list, tuple)):
        for i, v in enumerate(x): yield from flach(v, pre + "[%d]" % i)
    elif isinstance(x, np.ndarray): yield pre, x.tobytes() + str(x.dtype).encode() + str(x.shape).encode()
    elif isinstance(x, (int, float, str, bool, type(None), np.generic)): yield pre, repr(x).encode()
def hashe(ml, name):
    p = ml.param_lesen("")
    fig = ml.Figur(os.path.abspath(glb), SYM)
    rig, ausn = ml.rig_bauen(fig, p)
    res = ml.simuliere(rig, ml.szenario(name), grenzen=True)
    folge = ml.folge_cache(fig, rig, res, ausn, "", ml.cache_name(name, p, False, SYM))
    h = hashlib.md5()
    for k, b in flach(res): h.update(k.encode()); h.update(b)
    h2 = hashlib.md5(np.ascontiguousarray(np.asarray(folge)).tobytes())
    return h.hexdigest(), h2.hexdigest(), len(folge)
A, N = lade("ml_alt", lib_alt), lade("ml_neu", lib_neu)
fehler = 0
for name in opt.szenarien.split(","):
    a, n = hashe(A, name), hashe(N, name)
    fehler += a != n
    print("GP %-7s %-12s %s res=%s folge=%s ticks=%d" % (SYM, name, "BITGLEICH" if a == n else "UNGLEICH", a[0][:12], a[1][:12], a[2]), flush=True)
print("GP FEHLER", fehler)
