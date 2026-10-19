using System;
using System.Collections.Generic;

namespace BallisticLock;

/// <summary>How far a shot can go and what it takes to get there, under the game's integrator (see Solver).</summary>
public static class Reach
{
    private const float ScanStep = 0.5f;
    private const int Bisections = 14;

    /// <summary>Farthest horizontal distance a shot lands at launch height, over every elevation.</summary>
    public static float MaxLevelRange(float speed, float gravity, float drag, float dt, int maxSteps)
    {
        float best = 0f;
        for (float elev = 0f; elev <= Solver.MaxElevation; elev += ScanStep)
            best = Math.Max(best, LevelDistance(speed, elev, gravity, drag, dt, maxSteps));
        return best;
    }

    /// <summary>
    /// Lowest draw in [0, 1] that reaches (x, y), given launch speed as a function of draw.
    /// Returns NaN when even a full draw falls short.
    /// </summary>
    public static float MinDraw(Func<float, float> speedAtDraw, float gravity, float drag, float dt, int maxSteps,
        float x, float y)
    {
        if (!Reaches(speedAtDraw(1f), gravity, drag, dt, maxSteps, x, y))
            return float.NaN;
        float lo = 0f, hi = 1f;
        for (int i = 0; i < Bisections; i++)
        {
            float mid = (lo + hi) * 0.5f;
            if (Reaches(speedAtDraw(mid), gravity, drag, dt, maxSteps, x, y))
                hi = mid;
            else
                lo = mid;
        }
        return hi;
    }

    public static bool Reaches(float speed, float gravity, float drag, float dt, int maxSteps, float x, float y) =>
        speed > 0.1f && Solver.Solve(speed, gravity, drag, dt, maxSteps, x, y, out _, out _);

    /// <summary>Worst-case miss, in metres, from the game's random ±accuracy degrees at distance x.</summary>
    public static float SpreadAt(float x, float accuracyDeg) => x * (float)Math.Tan(accuracyDeg * Math.PI / 180.0);

    /// <summary>Distance at which the spread reaches maxSpread metres; infinity for a weapon with no spread.</summary>
    public static float SpreadLimit(float accuracyDeg, float maxSpread) =>
        accuracyDeg <= 0.001f ? float.PositiveInfinity : maxSpread / (float)Math.Tan(accuracyDeg * Math.PI / 180.0);

    /// <summary>
    /// Points along the flight path, as (horizontal distance, height) from the launch point, at least
    /// <paramref name="spacing"/> metres apart (plus up to one physics step). Starts at (0, 0) and ends exactly at horizontal distance
    /// <paramref name="untilX"/>, or where the shot's lifetime runs out if it never gets that far.
    /// </summary>
    public static void Path(float speed, float elevationDeg, float gravity, float drag, float dt, int maxSteps,
        float untilX, float spacing, List<(float X, float Y)> points)
    {
        points.Clear();
        double rad = elevationDeg * Math.PI / 180.0;
        float vx = speed * (float)Math.Cos(rad), vy = speed * (float)Math.Sin(rad), px = 0f, py = 0f;
        float lastX = 0f, lastY = 0f;
        points.Add((0f, 0f));
        for (int i = 0; i < maxSteps; i++)
        {
            vy -= gravity * dt;
            float mag = (float)Math.Sqrt(vx * vx + vy * vy);
            if (mag > 0f)
            {
                float loss = mag * mag * drag * dt;
                vx -= vx / mag * loss;
                vy -= vy / mag * loss;
            }
            float nx = px + vx * dt, ny = py + vy * dt;
            if (nx >= untilX)
            {
                float f = (untilX - px) / (nx - px);
                points.Add((untilX, py + (ny - py) * f));
                return;
            }
            px = nx;
            py = ny;
            float dx = px - lastX, dy = py - lastY;
            if (dx * dx + dy * dy >= spacing * spacing)
            {
                points.Add((px, py));
                lastX = px;
                lastY = py;
            }
        }
        points.Add((px, py));
    }

    private static float LevelDistance(float speed, float elevDeg, float gravity, float drag, float dt, int maxSteps)
    {
        double rad = elevDeg * Math.PI / 180.0;
        float vx = speed * (float)Math.Cos(rad), vy = speed * (float)Math.Sin(rad), px = 0f, py = 0f;
        for (int i = 0; i < maxSteps; i++)
        {
            vy -= gravity * dt;
            float mag = (float)Math.Sqrt(vx * vx + vy * vy);
            if (mag > 0f)
            {
                float loss = mag * mag * drag * dt;
                vx -= vx / mag * loss;
                vy -= vy / mag * loss;
            }
            float nx = px + vx * dt, ny = py + vy * dt;
            if (ny < 0f && i > 0)
                return px + (nx - px) * (py / (py - ny));
            px = nx;
            py = ny;
        }
        return px; // Still airborne when its lifetime ends.
    }
}
