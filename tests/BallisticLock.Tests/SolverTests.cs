using System;
using BallisticLock;
using Xunit;

public class SolverTests
{
    private const float Dt = 0.02f;
    private const int Steps = 1000;

    // Flies the shot exactly as Projectile.FixedUpdate does and returns the height at distance x.
    private static double HeightAt(float speed, float elevationDeg, float gravity, float drag, float x)
    {
        double rad = elevationDeg * Math.PI / 180.0;
        double vx = speed * Math.Cos(rad), vy = speed * Math.Sin(rad), px = 0, py = 0;
        for (int i = 0; i < Steps; i++)
        {
            vy -= gravity * Dt;
            double mag = Math.Sqrt(vx * vx + vy * vy);
            double loss = mag * mag * drag * Dt;
            vx -= vx / mag * loss;
            vy -= vy / mag * loss;
            double nx = px + vx * Dt, ny = py + vy * Dt;
            if (nx >= x)
                return py + (ny - py) * (x - px) / (nx - px);
            px = nx;
            py = ny;
        }
        return double.NaN;
    }

    [Theory]
    [InlineData(60f, 5f, 0.005f, 40f, 0f)]    // bow, level target
    [InlineData(60f, 5f, 0.005f, 70f, 12f)]   // bow, target uphill
    [InlineData(60f, 5f, 0.005f, 50f, -15f)]  // bow, target downhill
    [InlineData(25f, 9.81f, 0f, 20f, -1f)]    // thrown bomb, no drag
    [InlineData(40f, 0f, 0f, 30f, 3f)]        // staff projectile without gravity
    [InlineData(35f, 7f, 0.02f, 30f, 2f)]     // heavy drag
    public void Shot_at_solved_elevation_passes_through_the_target(
        float speed, float gravity, float drag, float x, float y)
    {
        bool reachable = Solver.Solve(speed, gravity, drag, Dt, Steps, x, y, out float elevation, out _);

        Assert.True(reachable);
        Assert.InRange(HeightAt(speed, elevation, gravity, drag, x), y - 0.05, y + 0.05);
    }

    [Fact]
    public void Picks_the_flat_arc_when_two_arcs_reach_the_target()
    {
        Solver.Solve(30f, 9.81f, 0f, Dt, Steps, 40f, 0f, out float elevation, out _);

        Assert.InRange(elevation, 0f, 45f);
    }

    [Fact]
    public void Target_beyond_max_range_is_reported_unreachable()
    {
        bool reachable = Solver.Solve(20f, 9.81f, 0f, Dt, Steps, 200f, 0f, out _, out _);

        Assert.False(reachable);
    }
}
