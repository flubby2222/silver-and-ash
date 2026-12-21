# Runde 14 – Klinge mit Hand im echten Spiel (Probe-Zweig, nicht fuer main)

- Env: `SA_KLINGE_STUFE=A|B` (ohne = Runde 12), `SA_KLINGE_LANGSAM=1` (Klingenstoss x1,3).
- Stufe A: Gier 3 Grad, Vor 0,06 m, dy -0,01. Stufe B: Gier 6 Grad, Vor 0,10 m, dy -0,03. Blenden mit dem Stoss aus (`WeaponPose.BladeStageOffset`).
- Dauer: `WeaponPose.FixedSwingSeconds` 0,28 s = 16,8 Ticks; langsamer 0,364 s ~ 21,8 Ticks. Abklingzeit (balance.json blade.cooldown 0,4 s = 24 Ticks) unveraendert.
- Rote Tests durch die Probe (nicht angepasst): `WeaponPictureTests.The_silver_blades_picture_reads_the_straight_file_the_hand_keeps_its_own` (Dateiname blade_fist.glb), `MeleeGripPoseTests.The_blade_and_the_axe_keep_the_grip_of_the_blade_in_every_phase(SilverBlade)` (GripShift).
- Falle: Blender-Knoten hiessen `sword.001` etc. (Namenskollision mit den Quellobjekten) – das Spiel lud die Dateien stillschweigend nicht (Platzhalterkisten). Waffen-Atlas muss oben den blade_whole-Atlas, unten die Handfarben enthalten.
