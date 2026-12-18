# Gorms Sturmangriff: Designer gegen Astra (#1231 / #982)

Gleicher Renderer (meiner), gleiche Kamera, gleiches Licht, gleicher Boden und Nebel. Astras Haltungen und Zeiten stehen
unveraendert in seiner `sturm.py`; `vergleich.py` loest nur seine Definitionen (`ready` bis `skid`, `ease`, `blend`, `run`,
`motion`) per `ast` heraus und wertet sie mit Tick/3 aus (seine Bilder sind 1/20 s = 3 Ticks).

Dateien: `vergleich.png` (Blatt), `vergleich-designer-leer.gif`, `vergleich-astra-leer.gif`, `vergleich.py` (Blender),
`vergleich-blatt.ps1`, `vergleich-gif.ps1`. Rohdaten der Messung: `vergleich_mess.json`.

## Deutungen (was ich entscheiden musste)

1. **Zwischenwerte:** Seine Haltungen gelten je Bild (1/20 s); ich werte `motion()` stetig bei Tick/3 aus, also mit
   gebrochenen Bildern. Seine Haltung wird so zwischen den Bildern weich weitergerechnet, nicht gestuft.
2. **Rig-Uebertragung:** Seine Winkel (Lift, Spread, Turn) sind auf mein Rig 1:1 abgebildet (Vorzeichen geprueft). Seine
   Oberschenkel-Ausrichtung `u` (Anteil Yaw) habe ich mit einer Slerp zur Wurzeldrehung nachgebaut; seine Rumpfneigung
   `Bank` als Drehung um die Laengsachse an der Wurzel. Kette und Haken bei mir wie in meinem Entwurf, mit seinem
   Schleppfaktor `drag` (ease((f-18)/6)*(1-ease((f-50)/12))).
3. **Wurzelhoehe:** Wie bei ihm aus den Beinwinkeln: tiefster Schienbeinpunkt auf den Boden plus sein Flug
   `0,09*max(0,-cos(2*pi*f/5))` zwischen Bild 20 und 50. Keine IK, die Fuesse stehen nicht fest.
4. **Weg:** Seine scene(): 6 m/s ab Bild 20 sofort, 11,45 m Start, Kontakt bei 2,45 m (Bild 50 = Tick 150), Fehlschlag
   mit 1,5 m Bremsweg und 13 Grad Kurs, Treffer mit 0,42 m Eindruecken. Gespiegelt wurde nichts am Gorm.
5. **Spielerverhalten (gleich fuer beide):** Treffer: Spieler weicht 0,8 m nach links aus und wird 1,2 m zurueckgestossen;
   Fehlschlag: Spieler weicht 2,5 m in 24 Ticks aus, 28 Ticks vor Kontakt beginnend, **nach links** (sonst wuerde Astras
   Kurs nach links in den Spieler laufen). Die bisherige Lieferung (nach rechts) bleibt unberuehrt; die Spiegelung
   gilt nur fuer diesen Vergleich. Sein Ausweichen im eigenen Blatt ist schneller (4,3 m in 0,5 s); ich habe meines fuer
   beide verwendet.
6. **Startabstand nicht gleich:** Astra startet bei 11,45 m und laeuft 9 m, ich starte bei ca. 13,4 m (Treffer) bzw. 15,2 m
   (Fehlschlag) und laufe ca. 12 m (Anlauf 60-120 Ticks inklusive). Gleich machen ginge nur durch Aendern von Weg oder
   Tempo eines Entwurfs; das habe ich nicht getan. Beide laufen auf den Spieler zu und starten im GIF am selben Tick
   (Ende des Bruellens), jeder mit seinem eigenen Abstand; der Abstand steht im Bild.
7. **Spezialbilder:** "Kurve" und "Durchbruch" nehme ich bei Astra aus seinen Blattzeilen (`curve`: Bild 32 mit
   run(2,14), Yaw -13; `wall`: Bild 30 mit seiner Saeulenhaltung). Im echten Ablauf liegt seine Kurve etwas spaeter
   und mit anderer Beinphase; bei mir sind es die staerkste Lenkhaltung (Tick 150, Lenken -1) bzw. die Durchbruchshaltung.
8. **Phasennamen im GIF** bei Astra aus seinem README (Ankuendigung 0-1,0 s, Lauf bis 2,5 s, Ins Leere bis 3,25 s,
   Erholung bis 4,5 s).

## Messverfahren (identisch fuer beide, Ticks 0 bis Ende der Szene)

- Tempo: Wurzelweg je Tick mal 60; Mittel und Spitze im Lauf (bei mir ab Ende des Anlaufs).
- Strecke: Weg der Wurzel von der ersten Geschwindigkeit ueber 0,05 m/s bis Kontakt bzw. Bremsbeginn.
- Zielfestlegung bis Start: bei mir Tick 30 (Schulter aufs Ziel) bis 60; bei ihm Bild 9 ("Ziel fixieren") bis 20.
- Lenkwinkel: groesster Kurswinkel und groesste Drehrate der Wurzel.
- Angreifbar: ab "Gorm steht" (Wurzel dauerhaft unter 0,05 m/s) bis "wieder bereit" (alle Rumpf-, Kopf-, Kiefer- und
  Armwinkel dauerhaft innerhalb 10 Grad der eigenen Endhaltung). Astras eigene Angaben (1,00 s und 1,25 s) beziehen sich auf
  seinen Zeitplan und weichen ab, weil er seine Erholung ab dem Treffer zaehlt.
- Hoechster/tiefster Punkt, Durchdringung: `messen()` je 2 Ticks (gleiche Funktion fuer beide).
- Fussrutschen: Stuetzfuss = Bein mit Sohle unter 2 cm fuer mindestens 4 Ticks; Weg des Sohlenpunkts in Weltkoordinaten
  zwischen Aufsetzen und Abheben.

## Messtabelle

| | Treffer Designer | Treffer Astra | Fehlschlag Designer | Fehlschlag Astra |
|---|---|---|---|---|
| Tempo Mittel / Spitze, m/s | 7,00 / 7,00 | 5,97 / 6,00 | 7,00 / 7,00 | 6,00 / 6,17 |
| Strecke bis Kontakt, m | 10,38 | 8,95 | 12,13 | 9,00 |
| Zielfestlegung bis Start | 0,50 s | 0,55 s | 0,50 s | 0,55 s |
| Kurswinkel max / Drehrate | 6,7 / 10 Grad/s | 0 | 19,3 / 24 Grad/s | 13,0 / 26 Grad/s |
| steht nach Kontakt, s | 0,18 | 0,22 | 0,88 | 0,52 |
| bereit nach Kontakt, s | 1,57 | 1,35 | 2,18 | 1,83 |
| angreifbar (steht bis bereit), s | 1,38 | 1,13 | 1,30 | 1,32 |
| hoechster Punkt gesamt / im Lauf, m | 2,79 / 2,40 | 3,00 / 2,79 | 2,79 / 2,40 | 3,00 / 2,79 |
| tiefster Punkt Koerper / Keule, m | 0,000 / 0,120 | 0,000 / 0,361 | 0,000 / 0,120 | 0,000 / 0,189 |
| Fussrutschen je Kontakt max / Mittel, m | 0,33 / 0,10 | 1,40 / 0,59 | 0,17 / 0,07 | 2,68 / 0,62 |
| Rutschstrecke je s Standzeit, m/s | 0,19 | 1,53 | 0,12 | 1,73 |
| Durchdringung Arm in Rumpf (Kasten), m | 0,094 | 0,095 | 0,100 | 0,094 |
| Bild voll ab Abstand, m | 4,40 | 3,91 | 4,33 | 4,03 |

Hinweis: Die Durchdringung von rund 9 bis 10 cm (Oberarm im Rumpfkasten) tritt bei beiden Fassungen gleich auf und
liegt in beiden Faellen auf demselben Wert; ich vermute die Teilegeometrie (Oberarm im Rumpfkasten) als Ursache, habe es nicht einzeln geprueft.

## Was an Astras Fassung besser ist

- **Kuerzere Erholung nach Treffer** (bereit nach 1,35 s statt 1,57 s) und ein klar lesbarer Schwung beim Stoss nach oben.
- **Einfachere Zeitstruktur:** Ankuendigung 1,0 s, 3 gleiche Laufwiederholungen, eine Erholung; leicht zu lesen und zu takten.
- **Hoeherer Auftritt im Lauf** (hoechster Punkt 2,79 m im Lauf gegen 2,40 m): der Gorm wirkt im Anlauf groesser; mit
  Flugphase im Doppelschritt entsteht ein deutlicher Rhythmus, den man im Takt mitzaehlt.
- **Fehlschlag:** Gegenstemmen und Auslaufen in 1,5 m Bremsweg ist kompakt; bis zum Stand 0,52 s gegen 0,88 s bei mir,
  also frueher wieder handlungsfaehig bei gleicher angreifbarer Zeit (1,32 s gegen 1,30 s).
- Die Kurve im Lauf ist bei ihm sofort als Kippen nach innen lesbar (Bank-Gelenk).

Schwaecher bei ihm in dieser Messung: Fuesse gleiten (bis 2,7 m je Kontakt, ohne IK), die Keule bleibt im Lauf
hoeher ueber dem Boden, Tempo springt bei Bild 20 sofort auf 6 m/s.
