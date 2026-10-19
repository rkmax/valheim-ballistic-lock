using System.Collections.Generic;

namespace BallisticLock;

/// <summary>Orders a creature's weak spots by how much more damage the shot in hand does there.</summary>
public static class SpotRanking
{
    /// <summary>Weak spots must beat the body by this factor to be worth aiming at.</summary>
    public const float MinGain = 1.05f;

    /// <summary>
    /// Indices of the spots whose damage beats <paramref name="bodyDamage"/> by MinGain, best first.
    /// </summary>
    public static void Rank(float bodyDamage, IReadOnlyList<float> spotDamage, List<int> order)
    {
        order.Clear();
        if (bodyDamage <= 0f)
            return;
        for (int i = 0; i < spotDamage.Count; i++)
            if (spotDamage[i] >= bodyDamage * MinGain)
                order.Add(i);
        order.Sort((a, b) => spotDamage[b].CompareTo(spotDamage[a]));
    }
}
