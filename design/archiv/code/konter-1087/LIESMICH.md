# Archiv: Test „Taumeln bricht ein Ausholen nicht ab“ (#1087)

`StaggerTests.Ausholen.cs.txt` ist der Test `A_charged_blow_into_a_ghoul_s_wind_up_does_not_break_it_off` aus
`tests/SilverAndAsh.Core.Tests/Gameplay/StaggerTests.cs` unverändert, Stand `47e9afb8` (#1086). Er hielt die Zwischenregel
fest, dass ein Ghul trotz Taumeln zuschlägt. Der Konter (#1087) kehrt genau das um; an seiner Stelle steht
`A_charged_blow_at_the_end_of_a_ghoul_s_wind_up_breaks_it_off`, die übrigen Regeln prüft `CounterTests.cs`.

`CounterTests.Waechter.cs.txt` ist der Test `A_push_slides_the_warden_but_its_warning_keeps_its_length`, Stand `55674b53`
(nie auf `main`). Damals schob auch ein einfacher Keulenschlag den Gruftwächter. Seit der Entscheidung der Leitung vom
2026-12-26 bewegt ihn nur ein Konter, und der bricht seinen Angriff ab: Gleiten während einer Ankündigung kommt nicht mehr
vor. An seiner Stelle steht `Without_a_counter_no_blow_of_the_club_moves_the_warden`.
