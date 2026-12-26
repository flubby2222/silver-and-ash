# Gorms Lebensbalken: Rechteck mit festem Rahmen (vor #1711)

**Woher:** `HudLayout` (`ArrangeBoss`, `BossBottom`) und die Atlasteile `frame_boss`, `boss_empty`, `boss_full`.

- `HudLayout-Auszug.cs`: die entfallenen Teile aus `HudLayout.cs`, Stand `9e016dc6`. Wird nicht kompiliert.
- `teile/`: die Ausschnitte aus `hud_parts.png` und `hud_parts_x2.png` (`*_x2.png`) und ihre Einträge (`teile.json`).

**Warum weg:** Urteil des Menschen vom 26.12. (#1711): Fassung A. Gorms Balken ist eine Lanze in der Bildmitte, deren Breite
dem Platz folgt; der Name steht darunter.

**Beim Wiederverwenden zu beachten:** `boss_empty` und `boss_full` erzeugt weiterhin `tools/hud/hud_teile.py`;
`tools/hud/hud_boss.py` nimmt sie am Ende der Kette aus der Teile-Tabelle. Ihre Bildpunkte bleiben ungenutzt im Atlas stehen,
damit sich kein anderes Teil verschiebt.
