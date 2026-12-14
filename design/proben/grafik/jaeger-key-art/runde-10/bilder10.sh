#!/bin/bash
# Erzeugt das Modell und die Naheinstellungen der Runde 10.  Aufruf:  bash bilder10.sh [probe|alles|bilder] [Ausgabeordner]
#   probe  = Modell mit groeberen Netzen (JAEGER_SCHNELL) und alle Naheinstellungen
#   alles  = Modell in voller Aufloesung und alle Naheinstellungen
#   bilder = nur die Naheinstellungen (Modell unveraendert)
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
OUT="${2:-.}"
mkdir -p "$OUT"
if [ "$1" = "probe" ]; then export JAEGER_SCHNELL=1; fi
if [ "$1" != "bilder" ]; then
  "$BL" --background --python jaeger10.py 2>&1 | grep -E "DREIECKE|Error|Traceback|TEIL"
fi
nah() { # name dir target dist lens size
  "$BL" --background --python buehne10.py -- nah x "$OUT/$1.png" "$2" "$3" "$4" "$5" "$6" 2>&1 | grep -E "Error|Traceback"
  return 0
}
nah kopf_vorn   0.05,0.04,1      -0.01,1.70,0.02 0.85 85 600x700
nah kopf_seite  1,0.04,0         -0.01,1.70,0.02 0.85 85 600x700
nah kopf_hinten 0,0.06,-1        -0.01,1.70,0.02 0.85 85 600x700
nah kopf_schraeg -0.62,0.16,-0.78 -0.01,1.70,0.02 0.85 85 600x700
HUT_AUS=1 nah kopf_ohne_hut_vorn    0.05,0.04,1       -0.01,1.70,0.02 0.85 85 600x700
HUT_AUS=1 nah kopf_ohne_hut_seite   1,0.04,0          -0.01,1.70,0.02 0.85 85 600x700
HUT_AUS=1 nah kopf_ohne_hut_hinten  0,0.06,-1         -0.01,1.70,0.02 0.85 85 600x700
HUT_AUS=1 nah kopf_ohne_hut_schraeg -0.62,0.16,-0.78  -0.01,1.70,0.02 0.85 85 600x700
nah ganz_vorn   0,0.05,1         0,0.92,0        4.6 70 700x900
nah ganz_hinten 0,0.05,-1        0,0.92,0        4.6 70 700x900
nah ganz_schraeg -0.62,0.12,-0.78 0,0.92,0       4.6 70 700x900
nah ganz_seite  1,0.02,0         0,0.92,0        4.6 70 700x900
nah haende      0.35,0.1,-0.9    0.30,1.05,0.10  1.7 60 800x800
nah haende_vorn 0.2,0.1,1        0.15,1.05,0.15  1.7 60 800x800
nah haende_seite 1,0.05,0.1      0.30,1.20,0.10  1.5 60 800x800
nah stiefel     -0.6,0.2,-0.8    0,0.30,0        1.9 60 800x800
nah stiefel_seite 1,0.1,0        0,0.30,0.05     1.9 60 800x800
nah mantel_ruecken 0,0.1,-1      -0.05,1.0,-0.1  2.6 60 800x900
