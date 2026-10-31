namespace BallisticLock;

/// <summary>Where the edge arrow for an off screen target goes: position in screen pixels (y up) and angle.</summary>
public readonly struct EdgePlacement
{
    public readonly bool OnScreen;
    public readonly float X, Y, AngleDegrees; // Angle: 0 points right, 90 points up.

    public EdgePlacement(bool onScreen, float x, float y, float angleDegrees)
    {
        OnScreen = onScreen;
        X = x;
        Y = y;
        AngleDegrees = angleDegrees;
    }
}

/// <summary>Screen edge placement of the arrow that points at a locked target outside the viewport.</summary>
public static class EdgeArrow
{
    /// <summary>
    /// Takes a Camera.WorldToScreenPoint result (sx, sy, sz). A point in front of the camera and inside the
    /// screen is OnScreen. Otherwise the arrow sits on the line from the screen centre toward the target,
    /// clamped to <paramref name="margin"/> pixels inside the screen. A point behind the camera projects
    /// mirrored through the centre, so its direction is flipped.
    /// </summary>
    public static EdgePlacement Place(float sx, float sy, float sz, float width, float height, float margin)
    {
        float cx = width * 0.5f, cy = height * 0.5f;
        float dx = sx - cx, dy = sy - cy;
        if (sz > 0f && sx >= 0f && sx <= width && sy >= 0f && sy <= height)
            return new EdgePlacement(true, sx, sy, Angle(dx, dy));

        if (sz <= 0f)
        {
            dx = -dx;
            dy = -dy;
        }
        if (System.Math.Abs(dx) < 1e-3f && System.Math.Abs(dy) < 1e-3f)
            dx = 1f; // Straight behind: either way is as short a turn.

        float hx = System.Math.Max(cx - margin, 0f), hy = System.Math.Max(cy - margin, 0f);
        float t = float.MaxValue;
        if (dx != 0f)
            t = System.Math.Min(t, hx / System.Math.Abs(dx));
        if (dy != 0f)
            t = System.Math.Min(t, hy / System.Math.Abs(dy));
        return new EdgePlacement(false, cx + dx * t, cy + dy * t, Angle(dx, dy));
    }

    private static float Angle(float dx, float dy) => (float)(System.Math.Atan2(dy, dx) * 180.0 / System.Math.PI);
}
