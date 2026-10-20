using UnityEngine;

namespace BallisticLock;

/// <summary>
/// How far away a creature can be seen: the live fog, the light on the creature (the value the game
/// uses for stealth) and the Mistlands mist. Bosses and large creatures are seen from farther away.
/// </summary>
internal static class Visibility
{
    private const float FogTransmittance = 0.25f; // Fog that lets through less than this hides the creature.
    private const float LargeHeight = 3f;          // Taller than this counts as a large creature.
    private const float LargeWeight = 0.5f;        // How much darkness, fog and mist count for large creatures.

    /// <summary>Lock distance for c, starting from baseRange in clear daylight.</summary>
    internal static float Range(Character c, float baseRange)
    {
        float w = Large(c) ? LargeWeight : 1f;
        float range = baseRange;
        StealthSystem stealth = StealthSystem.instance;
        if (stealth != null)
        {
            float dark = Mathf.Lerp(Plugin.DarkRangeFactor.Value, 1f, stealth.GetLightFactor(c.GetCenterPoint()));
            range *= Soften(dark, w);
        }
        return Mathf.Min(range, FogLimit(w));
    }

    /// <summary>
    /// False when fog or Mistlands mist hides c from the camera at its distance. Light does not count:
    /// it limits locking on, not keeping a lock.
    /// </summary>
    internal static bool ThroughWeather(Vector3 from, Character c, float distance)
    {
        if (!Plugin.WeatherLimits.Value)
            return true;
        float w = Large(c) ? LargeWeight : 1f;
        if (distance > FogLimit(w))
            return false;
        Player p = Player.m_localPlayer;
        return p == null || p.GetCurrentBiome() != Heightmap.Biome.Mistlands
            || distance <= Plugin.MistRange.Value / w
            || !ParticleMist.IsMistBlocked(from, c.GetCenterPoint());
    }

    /// <summary>How far the current fog lets you lock a normal-sized creature; infinity in clear weather.</summary>
    internal static float FogRange() => FogLimit(1f);

    private static bool Large(Character c) => c.IsBoss() || c.GetHeight() > LargeHeight;

    private static float Soften(float factor, float w) => 1f - (1f - factor) * w;

    private static float FogLimit(float w)
    {
        if (!Plugin.WeatherLimits.Value)
            return float.PositiveInfinity;
        return FogDistance() / w;
    }

    /// <summary>Distance at which the current fog lets through FogTransmittance of the light.</summary>
    private static float FogDistance()
    {
        if (!RenderSettings.fog)
            return float.PositiveInfinity;
        float density = RenderSettings.fogDensity;
        switch (RenderSettings.fogMode)
        {
            case FogMode.Linear:
                return Mathf.Lerp(RenderSettings.fogStartDistance, RenderSettings.fogEndDistance, 1f - FogTransmittance);
            case FogMode.Exponential:
                return density > 1e-6f ? -Mathf.Log(FogTransmittance) / density : float.PositiveInfinity;
            default: // ExponentialSquared
                return density > 1e-6f ? Mathf.Sqrt(-Mathf.Log(FogTransmittance)) / density : float.PositiveInfinity;
        }
    }
}
