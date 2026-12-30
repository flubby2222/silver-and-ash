# Prüfung „kleines Stück neben der Nachbarzelle“ (Issue #1815)

`SmallPropPlacementTests.cs`, unverändert vom Stand `0afc808d3`, nicht kompiliert. Die Prüfung zählte Nachbarzellen: Ein
Kürbis eine Zelle vor dem Fass galt als Teil der Gruppe, stand aber 2,7 m von der Wand und 2 m vom Fass – so stand er
in der L-Halle, und genau das hatte der Spieltest bemängelt. Ersetzt durch die Messung in Metern in
`tests/SilverAndAsh.Core.Tests/World/SmallPropPlacementTests.cs`.
