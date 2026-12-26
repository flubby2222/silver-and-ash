#!/usr/bin/env bash
# Phasenblatt aus gedrehten Einzelbildern: blatt.sh <Bildordner> <Ziel.png> <Spalten> <Breite> <Bild> [Bild ...]
set -euo pipefail
o=$1; z=$2; s=$3; b=$4; shift 4; w=""; for i in "$@"; do w+="+eq(n\,$i)"; done
ffmpeg -v error -y -start_number 0 -i "$o/frame-%04d.png" -vf "select='${w:1}',scale=$b:-2,tile=${s}x$(( ($# + s - 1) / s )):padding=2" -frames:v 1 "$z"
