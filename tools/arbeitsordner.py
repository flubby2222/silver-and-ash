"""Temporary files of our Python tools go to tmp/t of this worktree, never to the temp folder on C: (issue #1563).

Importing this module redirects tempfile and TEMP, TMP, TMPDIR (child processes inherit them):
    import os, sys; sys.path.append(<folder tools>); import arbeitsordner
neu(prefix) makes a work folder that is removed when Python ends, also after an exception or Ctrl+C (not when the
process is killed). The same redirection for shells: tools/temp-umlenken.ps1 and .sh.
"""
import atexit
import os
import shutil
import tempfile

ORDNER = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "tmp", "t")


def umlenken():
    os.makedirs(ORDNER, exist_ok=True)
    ignore = os.path.join(ORDNER, ".gitignore")
    if not os.path.exists(ignore):
        with open(ignore, "w", encoding="ascii", newline="\n") as datei:
            datei.write("*\n")
    for name in ("TEMP", "TMP", "TMPDIR", "GIT_CEILING_DIRECTORIES"):
        os.environ[name] = ORDNER
    # No build servers are left running: they would keep this TEMP after the worktree is gone.
    os.environ.update(MSBUILDDISABLENODEREUSE="1", UseSharedCompilation="false", DOTNET_CLI_USE_MSBUILD_SERVER="0")
    tempfile.tempdir = ORDNER


def neu(prefix):
    pfad = tempfile.mkdtemp(prefix=prefix)
    atexit.register(shutil.rmtree, pfad, ignore_errors=True)
    return pfad


umlenken()
