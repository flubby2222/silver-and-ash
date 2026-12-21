# Runde 18 – Handschuh an der Manschette abschneiden

- Zudeckung der Runde 11 zurueckgenommen: kragen_zurueck (Kragen und Mundring um 0,064 m nach hinten, dabei Manschetten-Dreiecke samt Textur gedehnt) und faust_in_aermel (Unterarm-Schlauch radial unter die Huelle gequetscht) entfallen. Manschette = angenommener Arm von Runde 10.
- Ursache: Ruecken (und hilt) des Handschuhs reichen bis 0,063 m hinter die Muendung (Radius bis 0,093; Mundring 0,03 bis 0,06). Schnitt: bisect an der Muendungsebene, 0,010 m innerhalb des Aermels; alles dahinter entfaellt (Ruecken 102 auf 74 Ecken, hilt unveraendert).
- Pruefung per Skript (tail18.py): von 79 Handschuh-Ecken zwischen Muendung und Schnitt liegen 16 am Muendungsrand ausserhalb der Huelle (dort tritt der Handschuh sichtbar aus dem Kragen); hinter dem Schnitt keine.
- E1 ist Standard (BladeThrust.Variant = "E1" ohne Umgebungsvariable).
- Bekannte rote Tests unveraendert: WeaponPicture...straight_file..., MeleeGripPose...SilverBlade.
- Einschaetzung Zeichenreihenfolge: Raylib-cs hat Tiefenpuffer; "Aermel nach der Hand ohne Tiefentest" verdeckt den Handschuh auch dort, wo er zu Recht vor dem Bund liegt (Faust im Stoss), sauber nur per Stencil-Maske. Aufwand mittel, Nebenwirkung Handschuh-Verlust; die feste Schnittkante im Modell ist sicherer, da Arm, Hand und Klinge starr gekoppelt sind.
