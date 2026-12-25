// Auszug aus src/SilverAndAsh.Core/Presentation/GearCards.cs (archiviert mit #1632). Wird nicht kompiliert.

    // "53", or "18 x 9" for a weapon with pellets. Only ranged weapons have a "Critical" row: a melee swing hits no head.
    private static string PerShot(int damage, int pellets) => pellets > 1 ? Text($"{damage} x {pellets}") : Text($"{damage}");
