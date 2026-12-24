"""Starker Ghul, ueberholt: Buckel und Kamm (Fassung C) auf derselben Anatomie (Issue #248). blender --background --python-exit-code 1 --python ghoul_strong.py -- [--ausgabe <Ordner>] [--ohne-schattierung]"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ghul_bau  # noqa: E402

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
out = args[args.index("--ausgabe") + 1] if "--ausgabe" in args else os.path.join(ghul_bau.HERE, "modelle")
ghul_bau.baue("ghoul_strong", True, os.path.abspath(out), "--ohne-schattierung" not in args)
