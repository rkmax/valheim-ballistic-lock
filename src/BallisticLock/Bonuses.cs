using HarmonyLib;
using UnityEngine;

namespace BallisticLock;

/// <summary>Damage multipliers the game adds on a hit, as Character.ApplyDamage applies them.</summary>
internal static class Bonuses
{
    private const float SneakCooldown = 300f;

    private static readonly AccessTools.FieldRef<Character, float> BackstabTime =
        AccessTools.FieldRefAccess<Character, float>("m_backstabTime");

    /// <summary>
    /// Sneak attack: the weapon's backstab bonus on a creature that is not alerted, at most once every
    /// five minutes per creature. The alert state is synced; the five-minute timer lives on whichever
    /// client owns the creature, so on someone else's creature this may promise a bonus already spent.
    /// </summary>
    internal static float Sneak(Character target, ItemDrop.ItemData weapon)
    {
        BaseAI ai = target.GetBaseAI();
        float bonus = weapon.m_shared.m_backstabBonus;
        if (ai == null || ai.IsAlerted() || bonus <= 1f || Time.time - BackstabTime(target) <= SneakCooldown)
            return 1f;
        return bonus;
    }

    /// <summary>Hits on a staggering creature do double damage.</summary>
    internal static float Stagger(Character target) => target.IsStaggering() ? 2f : 1f;
}
