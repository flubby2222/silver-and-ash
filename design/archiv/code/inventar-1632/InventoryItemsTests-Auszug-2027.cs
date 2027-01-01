// Auszug aus tests/SilverAndAsh.Core.Tests/Presentation/InventoryItemsTests.cs, Stand e1ae2c9f3 (archiviert mit #1651). Wird nicht kompiliert.

    [Fact]
    public void A_list_longer_than_the_room_says_which_lines_are_in_view()
    {
        var canvas = MenuCanvas.For(1280, 800);
        var page = Layout.Equipment(canvas, EveryItem, 2);

        Assert.InRange(page.ItemCapacity, 1, Enum.GetValues<ItemKind>().Length - 1);
        Assert.Equal(page.ItemCapacity, page.Items.Count);
        Assert.Equal(2, page.FirstItem);
        Assert.Equal(EveryItem[2].Label, page.Items[0].Name.Text);
        Assert.Contains(page.Frame.Texts, text => text.Text == $"Wheel: 3-{2 + page.ItemCapacity} of 8");
    }

    [Fact]
    public void The_effects_start_in_one_column_that_does_not_move_with_the_wheel()
    {
        var canvas = MenuCanvas.For(1280, 800);
        var rows = EveryItem;
        var top = Layout.Equipment(canvas, rows);
        var bottom = Layout.Equipment(canvas, rows, 99);

        var column = Assert.Single(top.Items.Concat(bottom.Items).Select(line => line.Effect.X).Distinct());
        Assert.All(rows, row => Assert.True(column > top.Items[0].Name.X + Font.Width(row.Label, 1)));
    }

    [Fact]
    public void Without_items_the_page_says_so()
    {
        var page = Layout.Equipment(MenuCanvas.For(854, 480), []);

        Assert.Empty(page.Items);
        Assert.Contains(page.Frame.Texts, text => text.Text == "No items yet");
    }
