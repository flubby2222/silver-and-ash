# Ghul kriechen, Runde 2 (#981, 2026-12-20)

Urteil des Menschen zu Runde 1: "Die ellenbogen knicken in die falsche richtung. Waer auch cool, wenn er die hueften etwas hoeher hat und auf den fuessen kriecht."
Probestueck ausserhalb des Spiels, Grundlage ist A "Pirsch". Bilder und GIFs in `ergebnis-r2/`, Messwerte in `ergebnis-r2/zahlen.txt` und `messung.json`.

## Ellbogen
Ursache: Die Gauss-Newton-Suche in `ik_arm` kennt zwei Loesungen (Ellbogen hinten oder vorn-oben) und sprang im Schwung auf die falsche. Die Ruhehaltung des Modells hat den Ellbogen hinten (Beugung -35/-31 Grad in der Seitenebene).
Jetzt: `ik_arm2`/`ik_bein2` halten die Beugerichtung der Ruhehaltung (Arm nach hinten, Knie nach vorn) fest; ein Schritt, der kippen wuerde, haelt das Gelenk an der Grenze (mindestens 8 Grad) und fuehrt nur die Wurzel nach. Variante `a` ist unveraendert (Runde 1), `e` ist `a` nur mit dieser Aenderung.

## Hueften
- `h1` "etwas hoeher": Hueftgelenk 0,56 m statt 0,44 (+0,12), Knie im Kriechen frei (mittlerer tiefster Knie 0,17 m).
- `h2` "deutlich hoeher": Hueftgelenk 0,70 m (+0,26), Knie 0,31 m.
Rumpfnicken (-17 bzw. -35 Grad) haelt die Schultern auf 0,67 m; der Kopf gleicht zu 80 % aus. Die Zehen sitzen weiter unter der Huefte (+0,10 / +0,20 m). Hueftanhebung wird ueber 10 Ticks eingeblendet (Anlauf) und in 12 Ticks wieder gesenkt (Auslauf) in die kniende Ankuendigungshaltung. WindUp 1 ist exakt wie heute (Abweichung 0,000 Grad).

## Skripte
`kriech_haltung.py` (Bewegung, Parameter `fix`, `hoch`, `schulter_y`, `leg_z`), `ghul_kriechen.py` (Blender: Bilder, Messung), `bauen_r2.sh` (Blaetter und GIFs). Runde 1: `bauen.sh`, `ergebnis/`.
