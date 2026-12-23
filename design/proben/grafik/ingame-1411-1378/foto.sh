#!/bin/sh
# Fotografiert Szenen verborgen, mit den Nah-Kameras auf den Jaeger aus StartupHook.cs.
# Aufruf: sh foto.sh <Spiel.exe> <Ausgabeordner> <Nah.dll> <szene>...
# Nah.dll bauen: dotnet build nah.csproj -p:CoreDll=<Pfad zu SilverAndAsh.Core.dll> -o <Ordner ausserhalb von design/>
# Fuer den "neuen" Stand: den Build-Ordner kopieren, in der Kopie die Modelle tauschen und die Pruefsummen
# mit tools/models/checksums.py (write_lists(assets=<Kopie>/assets)) neu schreiben.
exe=$1; out=$2; hook=$3; shift 3
export DOTNET_STARTUP_HOOKS="$(cygpath -wa "$hook")"
# name,Azimut in Grad (0 = von vorn),Abstand,Versatz zur Seite,Blickhoehe[,Kamera absenken]
export NAH_SCENES="nah-front,0,2.4,0,0.95;nah-schraeg,40,2.4,0,0.95;nah-oberkoerper,12,1.05,0,1.42;nah-gesicht,0,0.7,0,1.66;nah-pistole,25,0.32,0.43,1.37;nah-pistole-seite,80,0.34,0.43,1.37;nah-pistole-innen,-40,0.34,0.43,1.37;nah-linke,-30,0.34,-0.26,0.84,0.55;nah-linke-seite,-85,0.38,-0.26,0.84,0.55"
for s in "$@"; do
  "$exe" --photo "$s" --hidden --window 854x480 --out "$(cygpath -wa "$out")\\$s" || echo "FAIL $s"
done
