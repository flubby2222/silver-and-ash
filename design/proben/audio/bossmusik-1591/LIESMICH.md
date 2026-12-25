# Bossmusik Phase 1: Wechsel-Abschnitt Takte 9–16 (Issue #1591)

Werkzeuge für den Film und die Messungen. Nichts davon gehört ins Spiel, nichts wird abgespielt, kein Fenster sichtbar;
alles Gebaute liegt in `tmp/` des Worktrees.

    bash design/proben/audio/bossmusik-1591/aufbauen.sh

- `KampfHook.cs`: Clip-Szene mit Gorm-Kampf; Gorms Leben sinkt nach Plan, die Musik rechnen die Klassen des Spiels.
- `film.py`: Fassung 1 (Takte 9–16, wie im Spiel) und Fassung 2 (Takte 9–12, nur Film) hintereinander, mit Uhr,
  Gorms Leben, Abschnittsname und Hinweis an jeder Naht.
- `messen.py`: Pegelsprung an den Nähten (aus der Musikdatei) und je Takt des Films der Vergleich des Tons mit der
  Musikdatei.

Die Ursachensuche (Sonde, erster Film) liegt auf dem Branch `fix/bossmusik-1591`.
