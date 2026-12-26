// Archiv, wird nicht kompiliert. Wortlaut aus Commit 67fd9825.

// --- src/SilverAndAsh.Core/Presentation/TravelLayout.cs
    private TravelSpot Spot(TravelChoice choice, TravelMap map)
    {
        var centre = map.CellCentre(choice.Teleporter.Plan.X, choice.Teleporter.Plan.Z);
        var target = new MenuRect(centre.X - MarkReach, centre.Y - MarkReach, 2 * MarkReach, 2 * MarkReach);
        var name = new MenuText(Name(choice), (int)MathF.Round(centre.X + MarkReach + 3), TopFor(centre.Y, 1), 1, MenuTextColor.Second);
        return new TravelSpot(choice, centre, target, name);
    }

// --- src/SilverAndAsh.Core/Presentation/MapTravelLayout.cs
    // The name stands right of its mark, or left of it where it would leave the map area.
    private TravelSpot Spot(TravelChoice choice, Vector2 centre, MenuRect mapArea)
    {
        var reach = TravelLayout.MarkReach;
        var target = new MenuRect(centre.X - reach, centre.Y - reach, 2 * reach, 2 * reach);
        var name = TravelLayout.Name(choice);
        var width = _width(name, 1);
        var left = centre.X + reach + 3;
        if (left + width > mapArea.Right)
        {
            left = centre.X - reach - 3 - width;
        }

        var top = (int)MathF.Round(centre.Y - (_capHeight / 2f));
        return new TravelSpot(choice, centre, target, new MenuText(name, (int)MathF.Round(left), top, 1, MenuTextColor.Second));
    }
