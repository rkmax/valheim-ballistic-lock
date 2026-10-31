using HarmonyLib;
using UnityEngine;

namespace BallisticLock;

/// <summary>
/// Learns how much damage the player's shots really do: when one of them hits the locked target, it
/// compares the health the target loses over the next half second with the predicted damage the hit
/// deals at once (fire, poison and spirit burn on afterwards, so they are left out).
/// </summary>
[HarmonyPatch(typeof(Projectile), nameof(Projectile.OnHit))]
internal static class HitTracker
{
    private const float SettleSeconds = 0.5f;

    private static readonly AccessTools.FieldRef<Projectile, Character> Owner =
        AccessTools.FieldRefAccess<Projectile, Character>("m_owner");

    private static readonly DamageCalibration _calibration = new();
    private static ItemDrop.ItemData _weapon, _ammo;
    private static Character _pending;
    private static bool _hasPending;
    private static float _healthBefore, _predicted, _due;

    /// <summary>The correction for this weapon and ammo; starts over when either changes.</summary>
    internal static DamageCalibration For(WeaponProfile w)
    {
        if (w.Weapon != _weapon || w.Ammo != _ammo)
        {
            _weapon = w.Weapon;
            _ammo = w.Ammo;
            _calibration.Reset();
        }
        return _calibration;
    }

    private static void Prefix(Projectile __instance, Collider collider)
    {
        Player p = Player.m_localPlayer;
        Character target = TargetLock.Target;
        if (_hasPending || p == null || target == null || collider == null || Owner(__instance) != p)
            return;
        if (collider.GetComponentInParent<Character>() != target)
            return;
        WeaponProfile w = WeaponProfile.ForEquipped(p);
        if (w == null)
            return;

        // Damage scales with draw (Attack.FireProjectileBurst multiplies the skill factor by it).
        float draw = w.BowDraw ? BallisticAim.LastDraw : 1f;
        _predicted = AimPlan.BaseDamage(target, w, collider.GetComponent<WeakSpot>(), immediate: true) * draw
            * Bonuses.Sneak(target, w.Weapon) * Bonuses.Stagger(target);
        _healthBefore = target.GetHealth();
        _pending = target;
        _hasPending = true;
        _due = Time.time + SettleSeconds;
    }

    internal static void Tick(Player p)
    {
        if (!_hasPending || Time.time < _due)
            return;
        Character t = _pending;
        _pending = null;
        _hasPending = false;
        if (t == null || t.IsDead() || p == null)
            return; // A kill tells nothing about overkill damage.
        WeaponProfile w = WeaponProfile.ForEquipped(p);
        if (w == null)
            return;
        float lost = _healthBefore - t.GetHealth();
        For(w).Add(_predicted, lost);
        Diag(t, lost);
    }

    private static void Diag(Character t, float lost)
    {
        if (Plugin.DebugLog.Value)
            Plugin.Log.LogInfo($"Hit on {t.m_name}: predicted {_predicted:0.0}, lost {lost:0.0}, " +
                $"correction x{_calibration.Factor:0.00} after {_calibration.Samples} hit(s)");
    }
}
