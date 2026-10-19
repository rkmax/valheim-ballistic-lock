using System.Collections.Generic;

namespace BallisticLock;

/// <summary>A switch candidate: horizontal screen angle (degrees, right positive) and world position.</summary>
public readonly struct Candidate
{
    public readonly float Angle, X, Y, Z;

    public Candidate(float angle, float x, float y, float z)
    {
        Angle = angle;
        X = x;
        Y = y;
        Z = z;
    }

    public float DistanceTo(in Candidate o)
    {
        float dx = X - o.X, dy = Y - o.Y, dz = Z - o.Z;
        return (float)System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}

/// <summary>Chooses which creature a target switch moves to.</summary>
public static class Neighbor
{
    /// <summary>
    /// Among candidates within <paramref name="radius"/> metres of <paramref name="current"/>, picks the one
    /// physically closest to it on the requested side of the screen (dir 1 = right, -1 = left). With
    /// nobody on that side, wraps to the farthest one on the other side of the same group.
    /// Returns -1 when no candidate is close enough.
    /// </summary>
    public static int Pick(in Candidate current, IReadOnlyList<Candidate> candidates, int dir, float radius)
    {
        int next = -1, wrap = -1;
        float nextDist = float.MaxValue, wrapAngle = 0f;
        for (int i = 0; i < candidates.Count; i++)
        {
            Candidate c = candidates[i];
            float dist = c.DistanceTo(current);
            if (dist > radius)
                continue;
            float side = dir * (c.Angle - current.Angle);
            if (side > 0f)
            {
                if (dist < nextDist)
                {
                    next = i;
                    nextDist = dist;
                }
            }
            else if (wrap < 0 || side < wrapAngle)
            {
                wrap = i;
                wrapAngle = side;
            }
        }
        return next >= 0 ? next : wrap;
    }
}
