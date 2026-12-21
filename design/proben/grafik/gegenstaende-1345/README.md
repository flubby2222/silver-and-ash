# Gegenstands-Modelle (Issue #1345, Teil 2)

Probestücke außerhalb des Spiels. Erzeuger: `tools/models/gegenstaende.py`, Blatt: `tools/models/gegenstandsblatt.py`.

## Referenzen (nur angesehen, nichts gespeichert, nichts nachgezeichnet)

Gelesen wurden Museumseinträge und Händlerbeschreibungen als Text, etwa die Sammlungen der Londoner Museen, des Met Museum
und des MFA Boston zu Reitstiefeln des 18. Jahrhunderts sowie Beschreibungen von Klappen- und Schlaufenholstern
(centerofthewest.org, historynet.com, ima-usa.com). Bilder habe ich nicht herunterladen können und auch nicht übernommen.

- **Stiefel:** Steifes Leder, gerader hoher Schaft ohne Goldplatten. Oben eine ausgestellte, hellere Stulpe (weit wie ein Eimerrand).
  Dicke Sohle mit Rand und hoher gestapelter Blockabsatz aus zwei Lagen. Runde Spitze, Naht hinten am Schaft. Ein schmaler
  Riemen unterm Knie mit einer Eisenschnalle; Metall nur dort.
- **Holster:** Das Leder ist als Tasche um den Lauf genäht, am Rücken sitzt eine breite aufgenähte Gürtelschlaufe. Ein Riemen mit
  Druckknopf sichert den Rahmen hinter der Hülle. Die Pistole (Form wie im Spiel) liegt waagerecht, der Griff zeigt nach hinten
  und ragt heraus. Die Hülle hat eine Naht und einen dunklen Mundsaum; die Mündung steckt in der Hülle.
- **Eisenflasche:** Blutstropfen entfernt; Kratzer, matte Dellen und helle Schrammen (`abnutzen()`), Form unverändert.

## Runde 3 (nur zum Ansehen, nichts gespeichert)

Von null neu: `tools/models/gegenstaende3.py` (Stiefel, Holster, Parierschild, Aschenherz, Egel), Bildfolgen `tools/bildfolge3.sh`, Umrissvergleich `tools/models/silhouetten.py`, Render `tools/rendern3.sh` mit `ansichten3.json`.
Vorbilder (nur angesehen): hoher Reitstiefel (Eimerstulpe, Absatz mit Gewoelbe, Zehenaufschwung, Schnallenriemen), Pistolen-Lederhuelle (Haube ueber dem Rahmen, schmaler Laufkoecher, Griff ragt oben heraus), Buckler (Eisenreif, Buckel mit Dorn, Nieten), anatomisches Herz (Kammern, Vorhof, Aortenbogen, Lungenarterie, Hohlvene, Herzkranzgefaesse).
Bildfolgen: `herz.mp4` (12 Bilder, 10 B/s, Puls als Doppelschlag), `egel.mp4` (12 Bilder, 6 B/s, langsames Wellen); Einzelbilder unter `folge/`.

## Runde 4 (nur zum Ansehen)

Stiefel und Parierschild neu, je A/B: `tools/models/gegenstaende4.py`, Render `tools/rendern4.sh` mit `ansichten4.json`, Blatt `blatt-runde4.png`.
Vorbilder (nur angesehen, Texte und Museumsbeschreibungen): Cavalier-/Jack-Stiefel des 17. Jh. (Eimerstulpe, eckige Spitze, Block-Absatz, Sporn), Buckler und Tartschen des 15./16. Jh. (Eisenreif, Buckel, Messingnieten).
Runde 5: Stiefel B als Paar in zwei Fassungen (B1 hintereinander versetzt, B2 nach aussen gedreht): tools/models/gegenstaende5.py, tools/rendern5.sh, blatt-runde5.png.

## Runde 6: Aschenherz nach Anatomie (Variante)

`tools/models/gegenstaende6.py` baut `AshenHeartAnat` als neue Form (Kammerfurchen, Vorhoefe mit Herzohren, Aorta mit Bogen, Lungenarterie, Hohlvenen, Glutadern als Herzkranzgefaesse). Das angenommene Herz bleibt unveraendert. Blatt: `blatt-herz-anatomie.png` (bisher oben, korrigiert unten; schraeg, von vorn, in der Karte; erzeugt mit `tools/models/herz_blatt.py`, Sichten in `ansichten6.json`). Kartenbild und Bodenmodell werden erst getauscht, wenn der Mensch die Variante annimmt.
