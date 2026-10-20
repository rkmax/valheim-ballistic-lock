using System;

namespace BallisticLock;

/// <summary>Shots needed to kill, and a correction learnt from the damage hits really do.</summary>
public static class KillEstimate
{
    /// <summary>
    /// Shots needed to take <paramref name="health"/> away at <paramref name="perShot"/> damage each, the
    /// first one multiplied by <paramref name="firstShotMultiplier"/> (sneak attack). -1 when shots do no damage.
    /// </summary>
    public static int Shots(float health, float perShot, float firstShotMultiplier)
    {
        if (perShot <= 0f)
            return -1;
        if (health <= 0f)
            return 0;
        float first = perShot * Math.Max(firstShotMultiplier, 1f);
        if (first >= health)
            return 1;
        return 1 + (int)Math.Ceiling((health - first) / perShot - 1e-4f);
    }
}

/// <summary>
/// Ratio between the damage hits really do and the damage predicted from weapon, ammo and resistances.
/// It absorbs what the prediction leaves out: skill, buffs, world-level armour. The first hit sets it;
/// later hits average in.
/// </summary>
public sealed class DamageCalibration
{
    private const float Blend = 0.5f;

    public float Factor { get; private set; } = 1f;
    public int Samples { get; private set; }

    public void Add(float predicted, float actual)
    {
        if (predicted <= 0f || actual <= 0f)
            return;
        float ratio = actual / predicted;
        Factor = Samples == 0 ? ratio : Factor + (ratio - Factor) * Blend;
        Samples++;
    }

    public void Reset()
    {
        Factor = 1f;
        Samples = 0;
    }
}
