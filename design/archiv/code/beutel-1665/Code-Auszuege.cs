// Auszüge aus Dateien, die bleiben (Stand 1fbb2f82, vor #1665). Wortlaut unverändert. Wird nicht kompiliert.

// ---- src/SilverAndAsh.Core/GiveOptions.cs
    private static void GivePiece(GameWorld world, Player player, Equipment piece)
    {
        world.Give(player, piece);
        if (piece.Weapon is { } weapon && Weapons.Info(weapon).Hand == WeaponHand.Melee)
        {
            world.Wield(player, weapon);
        }
    }

// ---- src/SilverAndAsh.Core/Discovery/PieceDiscovery.cs
    private static IEnumerable<Equipment> Carried(Player player)
    {
        yield return Equipment.Of(player.Melee);
        foreach (var slot in player.RangedSlots)
        {
            if (slot is not null)
            {
                yield return Equipment.Of(slot.Kind);
            }
        }

        foreach (var kind in player.Bag)
        {
            if (kind is { } weapon)
            {
                yield return Equipment.Of(weapon);
            }
        }

        foreach (var item in player.Items)
        {
            yield return Equipment.Of(item);
        }
    }

// ---- src/SilverAndAsh.Core/Showroom/ShowroomLayout.cs
    /// <summary>
    /// Gives <paramref name="player"/> every weapon: the blade stays in the hand, the club goes in the bag, pistol, rifle
    /// and blunderbuss on 1, 2, 3 - as in the showroom and on the test course (issue #718).
    /// </summary>
    public static void ArmFully(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        player.Equip(0, WeaponKind.Pistol);
        player.Equip(1, WeaponKind.Rifle);
        player.Equip(2, WeaponKind.Blunderbuss);
        player.Stow(WeaponKind.Club);
    }

// ---- src/SilverAndAsh.Core/Presentation/EquipmentCardText.cs
    /// <summary>What the piece does; an item's numbers come from <paramref name="values"/> (the game's own balancing).</summary>
    public static string Effect(Equipment piece, ItemsBalance? values = null)
    {
        ArgumentNullException.ThrowIfNull(piece);
        if (piece.Weapon is { } weapon)
        {
            var hand = Weapons.Info(weapon).Hand == WeaponHand.Melee ? "Melee weapon" : "Ranged weapon";
            return $"{hand} - now in your bag. Open it with G to take it in hand.";
        }

        return Items.Info(piece.Item!.Value, values).Effect;
    }

// ---- src/SilverAndAsh.Core/Presentation/WeaponPicture.cs
    /// <summary>The boxes of the inventory that show a weapon (the hands and the bag).</summary>
    public const int InventoryPlaces = HudPlaces + Player.InventorySlotCount;

// ---- src/SilverAndAsh.Core/Photos/PhotoScenes.cs
    // Every ranged place and every place of the bag taken, so a weapon from the floor can only swap (issue #1576).
    private static GameWorld NoRoom(GameWorld world)
    {
        world.Player.Equip(1, WeaponKind.Blunderbuss);
        world.Player.Equip(2, WeaponKind.StakeCrossbow);
        return FullBag(world);
    }

// ---- src/SilverAndAsh.Core/Photos/PhotoScenes.cs
    private static GameWorld FullBag(GameWorld world)
    {
        WeaponKind[] kinds = [WeaponKind.SilverBlade, WeaponKind.Pistol, WeaponKind.Rifle, WeaponKind.Blunderbuss, WeaponKind.Club, WeaponKind.Rifle];
        foreach (var kind in kinds)
        {
            world.Player.Stow(kind);
        }

        return world;
    }

// ---- src/SilverAndAsh.Core/Photos/WeaponEffectScenes.cs
    private static PhotoSetup Inventory(PhotoStudio studio)
    {
        var world = studio.StartRun();
        foreach (var (_, weapon, effect) in Cards())
        {
            world.WeaponEffects.Give(weapon, effect);
        }

        world.Player.EquipMelee(WeaponKind.Club);
        world.Player.Equip(1, WeaponKind.Rifle);
        world.Player.Equip(2, WeaponKind.Blunderbuss);
        // The card covers the places right of the one pointed at: the whip stands left of it, so every effect stays in view.
        world.Player.Stow(WeaponKind.Whip);
        world.Player.Stow(WeaponKind.HuntersAxe);
        return new PhotoSetup(world)
        {
            InventoryPointed = new InventoryClick(InventoryPlace.Bag, 1),
            Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
        };
    }

// ---- src/SilverAndAsh.Core/Photos/WeaponEffectScenes.cs
    // Every place is taken, so giving one more weapon swaps the club in the hand onto the floor, as F would (issue #1576).
    private static GameWorld InTheStartRoom(PhotoStudio studio)
    {
        var world = studio.StartRun();
        var player = world.Player;
        world.WeaponEffects.Give(WeaponKind.Club, StatusKind.Marked);
        player.EquipMelee(WeaponKind.Club);
        player.Equip(1, WeaponKind.Rifle);
        player.Equip(2, WeaponKind.Blunderbuss);
        while (player.HasRoomFor(WeaponKind.HuntersAxe))
        {
            player.Stow(WeaponKind.Rifle);
        }

        world.WeaponEffects.Give(WeaponKind.HuntersAxe, StatusKind.CleansingFlame);
        world.Give(player, Equipment.Of(WeaponKind.HuntersAxe));
        var lying = player.Position;
        var back = new Vector3(0f, 0f, -1.3f);   // the run starts looking south
        player.PlaceAt(lying - back);
        PhotoStudio.Face(player, lying + new Vector3(0f, EquipmentDrop.BoxHeight / 2f, 0f));
        return world;
    }

// ---- src/SilverAndAsh.Core/Photos/WeaponPictureScenes.cs
    // Every weapon of the game: four in the hands, the other five in the bag.
    private static GameWorld Everything(GameWorld world)
    {
        Models(world);
        WeaponKind[] bag = [WeaponKind.Club, WeaponKind.HuntersAxe, WeaponKind.Whip, WeaponKind.Rifle, WeaponKind.Blunderbuss];
        foreach (var kind in bag)
        {
            world.Player.Stow(kind);
        }

        return world;
    }

// ---- src/SilverAndAsh.Game/FrameInput.cs
    /// <summary>
    /// Reads this frame's input (after the menus have been updated): the mouse capture, looking around, and the windows -
    /// bonus choice, map and equipment page, destination choice, inventory click. What waits for a tick is kept.
    /// </summary>
    public void Collect(bool escClosedOverlay)
    {
        // The mouse is captured only while playing: free in the menu, on the end screen and while the bonus choice
        // is open (a click chooses; you walk on with the keys; only the player closes it, issue #346).
        Frozen = menus.MenuOpen || session.EndSummary is not null;
        var inventoryOpen = session.Player.IsInventoryOpen;

        // Both pages of the menu free the mouse, so it can click the tabs (issue #390).
        var playerMenuOpen = session.Player.Menu.IsOpen;
        var capture = FocusPause.CapturesMouse(menus.MenuOpen, session.EndSummary is not null, menus.OnTitle, BoonOpen || playerMenuOpen || TravelWindow.IsOpen);
        if (capture && !input.IsMouseCaptured)
        {
            input.CaptureMouse();
        }
        else if (!capture && input.IsMouseCaptured)
        {
            input.ReleaseMouse();
        }

        // 1. Input: looking around happens every frame, so it feels immediate.
        playerInput = input.Read(keysWithFreeMouse: (BoonOpen || playerMenuOpen || TravelWindow.IsOpen) && !Frozen);
        session.GameWorld.Look(session.Player, playerInput, menus.Settings.MouseSensitivity);
        interactPressed |= playerInput.Interact;
        slotChosen = playerInput.SelectSlot ?? slotChosen;
        wheelSteps += playerInput.CycleSlot;

        UpdateBoonWindow(escClosedOverlay);
        UpdatePlayerMenu(escClosedOverlay, playerMenuOpen);
        UpdateTravelWindow(escClosedOverlay);

        inventoryOpenSeconds = inventoryOpen ? inventoryOpenSeconds + Raylib.GetFrameTime() : 0f;
        ItemRow = inventoryOpen ? ItemRow : 0;
        if (inventoryOpen && !Frozen)
        {
            ItemRow = InventoryWindow.Turn(session.Player, ItemRow);
            inventoryClick ??= InventoryWindow.Pick(inventoryOpenSeconds);
        }
    }

// ---- src/SilverAndAsh.Game/FrameInput.cs
    /// <summary>
    /// The input for one tick: this frame's reading with what has been chosen and not yet taken. A chosen bonus is kept
    /// until a tick has taken it - not every frame has a tick. After this call the choices are cleared.
    /// </summary>
    public PlayerInput TickInput()
    {
        var tickInput = playerInput with
        {
            ChooseBoon = chosenBoon, Interact = interactPressed, Paused = Frozen,
            SelectSlot = slotChosen, CycleSlot = Math.Sign(wheelSteps),
            PressMenu = menuKey, InventoryClick = inventoryClick, TeleportTo = travelTo,
        };
        tickInput = menus.Settings.Applied(tickInput);   // the player's setting goes in as input (issue #1579)
        chosenBoon = null;
        travelTo = null;
        menuKey = null;
        inventoryClick = null;
        interactPressed = false;
        slotChosen = null;
        wheelSteps = 0;
        return tickInput;
    }
// ---- src/SilverAndAsh.Core/Input/PlayerInput.cs (der Parameter und seine Zeile der Beschreibung)
/// <param name="InventoryClick">A click into the open equipment page (equips what was clicked), or null.</param>
    int? SelectSlot = null, int CycleSlot = 0, Gameplay.MenuKey? PressMenu = null, Gameplay.InventoryClick? InventoryClick = null,

// ---- src/SilverAndAsh.Core/Photos/PhotoScenes.cs
        new("inventory", "The equipment page of the menu (G) open, every place of the bag taken (issue #348).",
            studio => new PhotoSetup(FullBag(AllWeapons(studio.StartRun())))
            {
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
            }),

// ---- src/SilverAndAsh.Core/Photos/PhotoScenes.cs
        new("inventory-card-weapon", "The equipment page with the pointer on the rifle in the bag: it stands in the window beside the worn one (issue #1632).",
            studio => new PhotoSetup(FullBag(AllWeapons(studio.StartRun())))
            {
                InventoryPointed = new InventoryClick(InventoryPlace.Bag, 2),
                Input = tick => PlayerInput.None with { PressMenu = tick == 0 ? MenuKey.Equipment : null },
            }),
