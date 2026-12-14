using SilverAndAsh.Core.Gameplay;

namespace SilverAndAsh.Core.Tests.Gameplay;

public class CooldownTests
{
    [Fact]
    public void A_new_cooldown_is_ready()
    {
        var cooldown = new Cooldown(0.4f);

        Assert.True(cooldown.IsReady);
        Assert.Equal(0f, cooldown.RemainingFraction);
    }

    [Fact]
    public void After_use_it_waits_exactly_its_duration()
    {
        var cooldown = new Cooldown(0.4f);
        Assert.Equal(24, cooldown.DurationTicks);

        Assert.True(cooldown.TryUse());
        for (var tick = 1; tick < 24; tick++)
        {
            cooldown.Tick();
            Assert.False(cooldown.IsReady, $"Ready again after only {tick} ticks.");
        }

        cooldown.Tick();
        Assert.True(cooldown.IsReady);
    }

    [Fact]
    public void Using_it_while_waiting_does_nothing()
    {
        var cooldown = new Cooldown(0.4f);
        cooldown.TryUse();
        cooldown.Tick();
        var before = cooldown.RemainingFraction;

        Assert.False(cooldown.TryUse());
        Assert.Equal(before, cooldown.RemainingFraction);
    }

    [Fact]
    public void The_remaining_fraction_goes_from_one_to_zero()
    {
        var cooldown = new Cooldown(0.4f);
        cooldown.TryUse();
        Assert.Equal(1f, cooldown.RemainingFraction);

        for (var i = 0; i < 12; i++)
        {
            cooldown.Tick();
        }

        Assert.Equal(0.5f, cooldown.RemainingFraction, 0.001f);
        Assert.Equal(0.2f, cooldown.RemainingSeconds, 0.001f);
    }

    [Fact]
    public void Used_twice_as_fast_it_waits_half_as_long()
    {
        var cooldown = new Cooldown(0.4f);

        Assert.True(cooldown.TryUse(speed: 2f));
        for (var tick = 0; tick < 11; tick++)
        {
            cooldown.Tick();
        }

        Assert.False(cooldown.IsReady);
        cooldown.Tick();
        Assert.True(cooldown.IsReady);
    }

    [Fact]
    public void A_faster_wait_still_shows_its_fraction_from_one_to_zero()
    {
        // The HUD bar must start full, not half full, even when the wait is only half as long.
        var cooldown = new Cooldown(0.4f);
        cooldown.TryUse(speed: 2f);
        Assert.Equal(1f, cooldown.RemainingFraction);

        for (var i = 0; i < 6; i++)
        {
            cooldown.Tick();
        }

        Assert.Equal(0.5f, cooldown.RemainingFraction, 0.001f);
    }

    [Fact]
    public void Ticking_a_ready_cooldown_keeps_it_ready()
    {
        var cooldown = new Cooldown(0.4f);
        cooldown.Tick();
        cooldown.Tick();

        Assert.True(cooldown.IsReady);
        Assert.Equal(0f, cooldown.RemainingFraction);
    }

    [Fact]
    public void Ending_within_fewer_ticks_shortens_the_wait_to_them()
    {
        var cooldown = new Cooldown(1f);
        cooldown.TryUse();

        cooldown.EndWithin(3);

        cooldown.Tick();
        cooldown.Tick();
        Assert.False(cooldown.IsReady);
        cooldown.Tick();
        Assert.True(cooldown.IsReady);
    }

    [Fact]
    public void Ending_within_more_ticks_than_are_left_changes_nothing()
    {
        var cooldown = new Cooldown(0.1f);
        cooldown.TryUse();
        var left = cooldown.RemainingSeconds;

        cooldown.EndWithin(cooldown.DurationTicks + 10);

        Assert.Equal(left, cooldown.RemainingSeconds);
    }

    [Fact]
    public void Ending_within_zero_ticks_makes_it_ready_at_once()
    {
        var cooldown = new Cooldown(1f);
        cooldown.TryUse();

        cooldown.EndWithin(0);

        Assert.True(cooldown.IsReady);
    }

    [Fact]
    public void A_ready_cooldown_stays_ready_when_ended_within_some_ticks()
    {
        var cooldown = new Cooldown(1f);

        cooldown.EndWithin(5);

        Assert.True(cooldown.IsReady);
    }

    [Fact]
    public void Ending_within_a_negative_number_of_ticks_is_refused()
    {
        var cooldown = new Cooldown(1f);
        cooldown.TryUse();

        Assert.Throws<ArgumentOutOfRangeException>(() => cooldown.EndWithin(-1));
        Assert.False(cooldown.IsReady);
    }

    // Put away (issue #1146): the wait stops in the pocket; a rest in the buffer counts as over, an earlier one starts again.
    private static Cooldown UsedWithTicksLeft(int ticksLeft)
    {
        var cooldown = new Cooldown(1f);   // 60 ticks
        cooldown.TryUse();
        for (var tick = 0; tick < cooldown.DurationTicks - ticksLeft; tick++)
        {
            cooldown.Tick();
        }

        return cooldown;
    }

    [Fact]
    public void Put_away_with_more_than_the_buffer_left_the_wait_starts_again_in_full()
    {
        var cooldown = UsedWithTicksLeft(13);   // 13 / 60 > 0.2

        cooldown.PutAway(0.2f);

        Assert.False(cooldown.IsReady);
        Assert.Equal(1f, cooldown.RemainingFraction);
    }

    [Fact]
    public void Put_away_with_the_buffer_left_or_less_the_weapon_is_ready()
    {
        var edge = UsedWithTicksLeft(12);   // exactly the last fifth
        var inside = UsedWithTicksLeft(1);

        edge.PutAway(0.2f);
        inside.PutAway(0.2f);

        Assert.True(edge.IsReady);
        Assert.True(inside.IsReady);
    }

    [Fact]
    public void Put_away_without_a_buffer_only_a_finished_wait_is_over()
    {
        var running = UsedWithTicksLeft(1);
        var done = UsedWithTicksLeft(0);

        running.PutAway(0f);
        done.PutAway(0f);

        Assert.False(running.IsReady);
        Assert.True(done.IsReady);
    }

    [Fact]
    public void A_restarted_wait_keeps_the_length_of_the_shot_it_belongs_to()
    {
        var cooldown = new Cooldown(1f);
        cooldown.TryUse(2f);   // consecrated: 30 ticks
        cooldown.Tick();

        cooldown.PutAway(0.2f);

        Assert.Equal(1f, cooldown.RemainingFraction);
        for (var tick = 0; tick < 29; tick++)
        {
            cooldown.Tick();
            Assert.False(cooldown.IsReady);
        }

        cooldown.Tick();
        Assert.True(cooldown.IsReady);
    }
}
