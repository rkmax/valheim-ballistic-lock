using System.Collections.Generic;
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

    [Fact]
    public void Path_of_a_solved_shot_runs_from_the_shooter_to_the_target()
    {
        Solver.Solve(35f, 5f, 0f, Dt, Steps, 60f, 2f, out float elevation, out _);
        var points = new List<(float X, float Y)>();

        Reach.Path(35f, elevation, 5f, 0f, Dt, Steps, 60f, 1f, points);

        Assert.Equal((0f, 0f), points[0]);
        Assert.Equal(60f, points[^1].X, 3);
        Assert.InRange(points[^1].Y, 1.95f, 2.05f);
        // Rises above the straight line to the target, as an arcing shot must.
        Assert.Contains(points, pt => pt.Y > pt.X / 60f * 2f + 0.5f);
        // Consecutive points stay close (spacing plus at most one 0.7 m physics step), so straight
        // raycasts between them follow the arc.
        for (int i = 1; i < points.Count; i++)
            Assert.InRange(points[i].X - points[i - 1].X, 0f, 1.75f);
    }
}
