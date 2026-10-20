using BallisticLock;
using Xunit;

public class KillEstimateTests
{
    [Theory]
    [InlineData(100f, 30f, 1f, 4)]  // 30+30+30 leaves 10: a fourth shot
    [InlineData(90f, 30f, 1f, 3)]   // exact kill needs no extra shot
    [InlineData(100f, 30f, 3f, 2)]  // sneak attack: 90 first, then 30
    [InlineData(80f, 30f, 3f, 1)]   // sneak attack alone kills
    public void Counts_shots_with_the_sneak_attack_on_the_first(float health, float perShot, float first, int expected)
    {
        Assert.Equal(expected, KillEstimate.Shots(health, perShot, first));
    }

    [Fact]
    public void No_estimate_when_shots_do_no_damage()
    {
        Assert.Equal(-1, KillEstimate.Shots(100f, 0f, 1f));
    }

    [Fact]
    public void First_hit_sets_the_correction_and_later_hits_average_in()
    {
        var c = new DamageCalibration();

        c.Add(predicted: 40f, actual: 30f);
        Assert.Equal(0.75f, c.Factor, 3);

        c.Add(predicted: 40f, actual: 40f);
        Assert.Equal(0.875f, c.Factor, 3);
    }

    [Fact]
    public void Misses_and_immune_hits_do_not_move_the_correction()
    {
        var c = new DamageCalibration();

        c.Add(predicted: 40f, actual: 0f);

        Assert.Equal(1f, c.Factor);
        Assert.Equal(0, c.Samples);
    }
}
