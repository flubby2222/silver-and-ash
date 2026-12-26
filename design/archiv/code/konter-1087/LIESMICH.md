# Archiv: Test „Taumeln bricht ein Ausholen nicht ab“ (#1087)

`StaggerTests.Ausholen.cs.txt` ist der Test `A_charged_blow_into_a_ghoul_s_wind_up_does_not_break_it_off` aus
`tests/SilverAndAsh.Core.Tests/Gameplay/StaggerTests.cs` unverändert, Stand `47e9afb8` (#1086). Er hielt die Zwischenregel
fest, dass ein Ghul trotz Taumeln zuschlägt. Der Konter (#1087) kehrt genau das um; an seiner Stelle steht
`A_charged_blow_into_a_ghoul_s_wind_up_breaks_it_off`, die übrigen Regeln prüft `CounterTests.cs`.
