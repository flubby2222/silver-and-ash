"""Schattenstaerke mit Hoehenverlauf fuer bewegliche Stoffteile (Issue #1074, Mantelschoesse des Jaegers).

Warum: Gebackene Schattierung (Ecken-AO, Schattenband unter dem Guertel, Saumverdunkelung) steht fest in der Textur. Faltet
sich der Stoff, wandern die Flaechen, der Schatten bleibt in der Textur und zerfaellt in dunkle Splitter. Je weiter oben
(Huefte, Hand), desto auffaelliger. Darum wird die gemalte Schattierung dort schwaecher angesetzt und laeuft nach unten
(Saum, wo ohnehin Schmutz sitzt) auf die volle Staerke aus.

Parameter (alle auch als Umgebungsvariable lesbar, damit ein Erzeuger sie nicht fest verdrahtet):
  oben     Staerke am oberen Rand (Guertel), 0 = keine Schattierung, 1 = unveraendert        MANTEL_SCHATTEN_OBEN
  unten    Staerke am Ende des Auslaufs und darunter                                         MANTEL_SCHATTEN_UNTEN
  halt     (nur faktor_vom_saum) Strecke ab dem Saum mit voller Staerke                      <praefix>HALT
  auslauf  Laenge in Metern von oben nach unten, auf der die Staerke von `oben` auf `unten`  MANTEL_SCHATTEN_AUSLAUF
           steigt (glatt, Hermite)

Benutzung (numpy-Arrays je Texel):
    f = faktor(y, y_oben, STAERKE)                      # 0..1 je Texel
    schattiert = mischen(ungeschattet, schattiert, f)   # ungeschattet + f * (schattiert - ungeschattet)
"""
import os
from dataclasses import dataclass

import numpy as np


@dataclass(frozen=True)
class Staerke:
    oben: float = 1.0
    unten: float = 1.0
    auslauf: float = 0.35
    halt: float = 0.0     # nur faktor_vom_saum: Strecke ab dem Saum (m), auf der `unten` voll gilt, bevor der Auslauf beginnt


def aus_umgebung(vorgabe=Staerke(), praefix="MANTEL_SCHATTEN_"):
    """Liest oben, unten, auslauf aus <praefix>OBEN usw.; fehlende Werte bleiben bei `vorgabe`."""
    def lies(name, std):
        return float(os.environ.get(praefix + name, std))
    return Staerke(lies("OBEN", vorgabe.oben), lies("UNTEN", vorgabe.unten), max(1e-6, lies("AUSLAUF", vorgabe.auslauf)),
                   lies("HALT", vorgabe.halt))


def faktor(y, y_oben, s):
    """Staerke 0..1 je Hoehe y (m). Bei y >= y_oben gilt s.oben, nach `s.auslauf` Metern darunter s.unten."""
    t = np.clip((y_oben - np.asarray(y, float)) / s.auslauf, 0.0, 1.0)
    t = t * t * (3.0 - 2.0 * t)
    return s.oben + (s.unten - s.oben) * t


def faktor_vom_saum(d, s):
    """Staerke 0..1 je Hoehe d (m) ueber dem Saum: bis `s.halt` gilt s.unten voll, danach glatt auf s.oben nach `s.auslauf` Metern.
    So sitzt der Schatten nur am unteren Rand, egal wie hoch der Gurt liegt."""
    t = np.clip((np.asarray(d, float) - s.halt) / s.auslauf, 0.0, 1.0)
    t = t * t * (3.0 - 2.0 * t)
    return s.unten + (s.oben - s.unten) * t


def mischen(ungeschattet, geschattet, f):
    """Gemalte Schattierung mit Staerke f (0 = ungeschattet, 1 = voll)."""
    u = np.asarray(ungeschattet, float)
    return u + np.asarray(f, float) * (np.asarray(geschattet, float) - u)
