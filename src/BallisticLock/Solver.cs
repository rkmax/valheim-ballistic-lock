using System;

namespace BallisticLock;

/// <summary>
/// Launch elevation for a projectile under Valheim's integrator (Projectile.FixedUpdate):
/// per fixed step, v += down * g * dt; v -= v̂ * |v|² * drag * dt; p += v * dt.
/// Motion stays in the vertical plane, so the problem is 2D: horizontal distance x, height y.
/// </summary>
public static class Solver
{
    public const float MaxElevation = 85f;
    private const float ScanStep = 2.5f;
    private const int Bisections = 20;

    /// <summary>
    /// Finds the lowest elevation (degrees, up positive) whose path passes through (x, y).
    /// Returns false when the target is out of reach; elevation is then the angle that gets closest.
    /// </summary>
    public static bool Solve(float speed, float gravity, float drag, float dt, int maxSteps,
        float x, float y, out float elevation, out float flightTime)
    {
        float prevAngle = -MaxElevation;
        float prevError = HeightError(speed, prevAngle, x, y, gravity, drag, dt, maxSteps, out flightTime);
        float bestAngle = prevAngle;
        float bestError = prevError;

        if (prevError >= 0f)
        {
            elevation = prevAngle;
            return true;
        }

        for (float angle = prevAngle + ScanStep; angle <= MaxElevation + 0.001f; angle += ScanStep)
        {
            float error = HeightError(speed, angle, x, y, gravity, drag, dt, maxSteps, out _);
            if (error > bestError)
            {
                bestError = error;
                bestAngle = angle;
            }
            if (error >= 0f)
            {
                float lo = prevAngle, hi = angle;
                for (int i = 0; i < Bisections; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (HeightError(speed, mid, x, y, gravity, drag, dt, maxSteps, out _) >= 0f)
                        hi = mid;
                    else
                        lo = mid;
                }
                elevation = hi;
                HeightError(speed, elevation, x, y, gravity, drag, dt, maxSteps, out flightTime);
                return true;
            }
            prevAngle = angle;
        }

        elevation = bestAngle;
        HeightError(speed, elevation, x, y, gravity, drag, dt, maxSteps, out flightTime);
        return false;
    }

    /// <summary>
    /// Height of the path when it crosses horizontal distance x, minus y.
    /// Negative infinity when the projectile never gets that far.
    /// </summary>
    public static float HeightError(float speed, float elevationDeg, float x, float y,
        float gravity, float drag, float dt, int maxSteps, out float time)
    {
        double rad = elevationDeg * Math.PI / 180.0;
        float vx = speed * (float)Math.Cos(rad);
        float vy = speed * (float)Math.Sin(rad);
        float px = 0f, py = 0f;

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
            float nx = px + vx * dt;
            float ny = py + vy * dt;
            if (nx >= x)
            {
                float f = (x - px) / (nx - px);
                time = (i + f) * dt;
                return py + (ny - py) * f - y;
            }
            if (vx <= 0.0001f)
                break;
            px = nx;
            py = ny;
        }

        time = 0f;
        return float.NegativeInfinity;
    }
}
