using BallisticLock;
using Xunit;

// Values extracted from the game files: arrows and bolts have gravity 5, bombs 10, no drag, 20 s lifetime;
// the basic bow fires at 35 m/s at full draw and 2 m/s undrawn, with a linear draw curve.
public class ReachTests
{
    private const float Dt = 0.0199999929f;
    private const int Steps = 1000;

    private static float BasicBow(float draw) => 2f + (35f - 2f) * draw;

    [Theory]
    [InlineData(35f, 5f, 245f)]  // basic bow
    [InlineData(60f, 5f, 720f)]  // best bows
    [InlineData(20f, 10f, 40f)]  // bombs
    public void Level_range_matches_the_drag_free_v2_over_g(float speed, float gravity, float expected)
    {
        Assert.InRange(Reach.MaxLevelRange(speed, gravity, 0f, Dt, Steps), expected * 0.98f, expected * 1.01f);
    }

    [Fact]
    public void Bomb_does_not_reach_a_target_at_60_m()
    {
        Assert.False(Reach.Reaches(20f, 10f, 0f, Dt, Steps, 60f, 0f));
    }

    [Fact]
    public void Min_draw_is_the_lowest_draw_that_still_lands_on_the_target()
    {
        float draw = Reach.MinDraw(BasicBow, 5f, 0f, Dt, Steps, 60f, 0f);

        // Drag-free minimum speed for 60 m is sqrt(g x) = 17.3 m/s, i.e. a draw of about 0.46.
        Assert.InRange(draw, 0.44f, 0.48f);
        Assert.True(Reach.Reaches(BasicBow(draw), 5f, 0f, Dt, Steps, 60f, 0f));
        Assert.False(Reach.Reaches(BasicBow(draw - 0.02f), 5f, 0f, Dt, Steps, 60f, 0f));
    }

    [Fact]
    public void Min_draw_is_nan_when_a_full_draw_falls_short()
    {
        Assert.True(float.IsNaN(Reach.MinDraw(BasicBow, 5f, 0f, Dt, Steps, 300f, 0f)));
    }

    [Fact]
    public void One_degree_of_spread_reaches_one_metre_at_57_m()
    {
        Assert.InRange(Reach.SpreadLimit(1f, 1f), 57f, 57.5f);
        Assert.True(float.IsPositiveInfinity(Reach.SpreadLimit(0f, 1f)));
    }
}
