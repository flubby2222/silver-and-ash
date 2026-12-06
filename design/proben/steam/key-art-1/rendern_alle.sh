#!/bin/sh
# Alle drei Skizzen als Master (genau), nacheinander.
D="$(cd "$(dirname "$0")" && pwd)"
for s in a b c; do
  sh "$D/rendern.sh" "$s" genau 48
done
