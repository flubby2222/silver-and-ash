using System.Numerics;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

namespace SilverAndAsh.Core.Gameplay;

/// <summary>Loot lying in the showroom from the start: <paramref name="Amount"/> of <paramref name="Kind"/> at <paramref name="Position"/>.</summary>
public sealed record ExhibitLoot(LootKind Kind, int Amount, Vector3 Position);

/// <summary>A consumable lying in the showroom from the start.</summary>
public sealed record ExhibitConsumable(ConsumableKind Kind, Vector3 Position);

/// <summary>A weapon lying in the showroom from the start.</summary>
public sealed record ExhibitWeapon(WeaponKind Kind, Vector3 Position);

/// <summary>An item lying in the showroom from the start (issue #317) - it can be taken with F, as in the game.</summary>
public sealed record ExhibitItem(ItemKind Kind, Vector3 Position);

/// <summary>
/// A crossbow skeleton standing in the showroom in <paramref name="Stance"/>, looking along <paramref name="Facing"/>
/// (issue #497). Only a figure: no body, no collision, no shots - the enemy itself comes with issue #334.
/// </summary>
public sealed record ExhibitCrossbowSkeleton(CrossbowSkeletonStance Stance, Vector3 Position, Vector3 Facing);

/// <summary>
/// A crypt warden standing in the showroom in <paramref name="Stance"/>, looking along <paramref name="Facing"/>
/// (issue #530). Only a figure: no body, no collision, no attack - the enemy itself comes with issue #335.
/// </summary>
public sealed record ExhibitCryptWarden(CryptWardenStance Stance, Vector3 Position, Vector3 Facing);

/// <summary>
/// The hunter standing in the showroom at <paramref name="Position"/>, looking along <paramref name="Facing"/> (issue
/// #948). Only a figure to check the look (<see cref="HunterLook"/>): no body, no collision, no rules.
/// </summary>
public sealed record ExhibitHunter(Vector3 Position, Vector3 Facing);

/// <summary>
/// A wall pillar standing in the showroom against a wall of <paramref name="Variant"/> under a ceiling of
/// <paramref name="CeilingHeight"/> metres, on the floor at <paramref name="Position"/> (the wall's face), looking along
/// <paramref name="Facing"/> (issue #536). Only decoration: no body, no collision (<see cref="WallPillarLook"/>).
/// </summary>
public sealed record ExhibitWallPillar(TextureVariant Variant, float CeilingHeight, Vector3 Position, Vector3 Facing);

/// <summary>
/// A ceiling arch standing in the showroom across a corridor one cell wide with walls of <paramref name="Variant"/>, on
/// the floor at <paramref name="Position"/> (the middle of the corridor), looking along the corridor
/// (<paramref name="Facing"/>, issue #537). Only decoration: no body, no collision (<see cref="CeilingArchLook"/>).
/// </summary>
public sealed record ExhibitCeilingArch(TextureVariant Variant, Vector3 Position, Vector3 Facing);

/// <summary>
/// A wall niche set on a wall of <paramref name="Variant"/> in the showroom, of <paramref name="Size"/>, on the floor at
/// <paramref name="Position"/> (the wall's face), looking along <paramref name="Facing"/> (issue #538). Only decoration:
/// no body, no collision (<see cref="WallNicheLook"/>).
/// </summary>
public sealed record ExhibitWallNiche(TextureVariant Variant, WallNicheSize Size, Vector3 Position, Vector3 Facing)
{
    /// <summary>
    /// How the niche is built (issue #553): flat on the wall, or deep in a hole of the wall face (the level carries the
    /// hole, <see cref="WallNicheLook.Cutout"/>).
    /// </summary>
    public WallNicheForm Form { get; init; } = WallNicheForm.Flat;

    /// <summary>
    /// What stands in the pocket of a deep niche (issue #553, <see cref="WallNicheFillingLook"/>): nothing by default.
    /// Only decoration as well.
    /// </summary>
    public WallNicheFilling Filling { get; init; } = WallNicheFilling.None;
}

/// <summary>
/// A portcullis in a normal door frame in the showroom, in the door cell (<paramref name="X"/>, <paramref name="Z"/>)
/// of a wall of <paramref name="Variant"/>, in the wall on <paramref name="Side"/> of the room in front, on the floor at
/// <paramref name="Position"/> (the middle of the cell). It falls and lifts in a loop (<see cref="SilverAndAsh.Core.Showroom.ShowroomGrateCycle"/>,
/// issue #540). Only a picture for now: the cell stays open, nothing is blocked or pushed (that comes with part 2).
/// </summary>
public sealed record ExhibitPortcullis(TextureVariant Variant, int X, int Z, RoomSide Side, Vector3 Position);

/// <summary>
/// A door that is not in the game yet (issue #1574, <see cref="ExhibitDoorLook"/>), placed like an
/// <see cref="ExhibitPortcullis"/>. It opens and closes in a loop (<see cref="SilverAndAsh.Core.Showroom.ShowroomDoorCycle"/>).
/// Only a picture: no lock, no F, the cell stays open.
/// </summary>
public sealed record ExhibitDoor(ExhibitDoorKind Kind, TextureVariant Variant, int X, int Z, RoomSide Side, Vector3 Position);

/// <summary>
/// A breaking column standing in the showroom's hall in <paramref name="Stage"/>, on the floor at
/// <paramref name="Position"/>, turned by <paramref name="Yaw"/> (issue #601, <see cref="ColumnBreakLook"/>). With
/// <see cref="ColumnStage.Falling"/> it breaks and stands again in a loop (<see cref="SilverAndAsh.Core.Showroom.ShowroomColumnCycle"/>).
/// Only a picture: no body, no collision, no cover - the level's own columns are the real ones.
/// </summary>
public sealed record ExhibitColumn(ColumnStage Stage, Vector3 Position, float Yaw);

/// <summary>
/// What the showroom (issue #283) puts into a world besides its level, doors, chests and enemies. A world with exhibits
/// is a showroom (<see cref="GameWorld.IsShowroom"/>): its enemies are exhibits that neither move, attack nor take damage,
/// and its staircase stands from the start but cannot be climbed. A normal game never has exhibits.
/// </summary>
/// <param name="Stairs">Bottom centre of the staircase, or null for none.</param>
public sealed record ShowroomExhibits(
    Vector3? Stairs,
    IReadOnlyList<ExhibitLoot> Loot,
    IReadOnlyList<ExhibitConsumable> Consumables,
    IReadOnlyList<ExhibitWeapon> Weapons,
    IReadOnlyList<ExhibitItem> Items)
{
    /// <summary>Crossbow skeletons standing as figures (issue #497).</summary>
    public IReadOnlyList<ExhibitCrossbowSkeleton> CrossbowSkeletons { get; init; } = [];

    /// <summary>Crypt wardens standing as figures (issue #530).</summary>
    public IReadOnlyList<ExhibitCryptWarden> CryptWardens { get; init; } = [];

    /// <summary>The hunter standing as a figure (issue #948).</summary>
    public IReadOnlyList<ExhibitHunter> Hunters { get; init; } = [];

    /// <summary>Wall pillars against the north walls of the sections (issue #536).</summary>
    public IReadOnlyList<ExhibitWallPillar> WallPillars { get; init; } = [];

    /// <summary>Ceiling arches across the arch corridors of the sections (issue #537).</summary>
    public IReadOnlyList<ExhibitCeilingArch> CeilingArches { get; init; } = [];

    /// <summary>Wall niches on the south walls of the sections, corridor and room (issue #538).</summary>
    public IReadOnlyList<ExhibitWallNiche> WallNiches { get; init; } = [];

    /// <summary>Portcullises in the north walls of the room parts, one per section (issue #540).</summary>
    public IReadOnlyList<ExhibitPortcullis> Portcullises { get; init; } = [];

    /// <summary>Doors without a place in the game yet, in the north walls of the room parts, one of each kind per section (issue #1574).</summary>
    public IReadOnlyList<ExhibitDoor> Doors { get; init; } = [];

    /// <summary>The stages of the breaking column in the hall's room half, and one breaking in a loop (issue #601).</summary>
    public IReadOnlyList<ExhibitColumn> Columns { get; init; } = [];
}
