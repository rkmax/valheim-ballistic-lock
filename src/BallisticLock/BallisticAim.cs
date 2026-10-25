using HarmonyLib;
using UnityEngine;

namespace BallisticLock;

/// <summary>
/// Replaces the aim direction of the local player's projectiles while locked, so the shot,
/// fired the way Attack.FireProjectileBurst fires it, lands on the target or the anchor point.
/// </summary>
[HarmonyPatch(typeof(Attack), "GetProjectileSpawnPoint")]
internal static class BallisticAim
{
    private static readonly AccessTools.FieldRef<Attack, Humanoid> AttackCharacter =
        AccessTools.FieldRefAccess<Attack, Humanoid>("m_character");
    private static readonly AccessTools.FieldRef<Attack, ItemDrop.ItemData> AttackWeapon =
        AccessTools.FieldRefAccess<Attack, ItemDrop.ItemData>("m_weapon");
    private static readonly AccessTools.FieldRef<Attack, ItemDrop.ItemData> AttackAmmo =
        AccessTools.FieldRefAccess<Attack, ItemDrop.ItemData>("m_ammoItem");
    private static readonly AccessTools.FieldRef<Attack, float> AttackDraw =
        AccessTools.FieldRefAccess<Attack, float>("m_attackDrawPercentage");

    /// <summary>Draw of the local player's last shot, for HitTracker.</summary>
    internal static float LastDraw { get; private set; } = 1f;

    private static void Postfix(Attack __instance, ref Vector3 spawnPoint, ref Vector3 aimDir)
    {
        Player player = Player.m_localPlayer;
        if (player == null || AttackCharacter(__instance) != player)
            return;
        LastDraw = AttackDraw(__instance);
        if (!TargetLock.Locked || CameraFollow.Manual)
            return;
        WeaponProfile shot = WeaponProfile.Build(__instance, AttackWeapon(__instance), AttackAmmo(__instance));
        if (shot == null)
            return;

        float draw = AttackDraw(__instance);
        float speed = shot.SpeedAt(draw);
        AimPlan.Shot plan = AimPlan.ForLock(player, shot, speed, spawnPoint);
        Vector3 delta = plan.Delta;
        float elevation = plan.Elevation, time = plan.Time;
        bool reachable = plan.Reachable;
        if (new Vector2(delta.x, delta.z).magnitude < 0.25f)
            return;

        // The game tilts aimDir down by m_launchAngle before firing; pre-tilt it up by the same amount.
        float aimElevation = Mathf.Clamp(elevation + __instance.m_launchAngle, -89f, 89f);
        float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
        aimDir = Quaternion.Euler(-aimElevation, yaw, 0f) * Vector3.forward;

        if (Plugin.DebugLog.Value)
            Plugin.Log.LogInfo($"Shot at {(TargetLock.Target != null ? TargetLock.Target.m_name : "anchor")}: speed {speed:0.0}, gravity {shot.Gravity:0.00}, " +
                $"drag {shot.Drag:0.0000}, draw {draw:0.00}, elevation {elevation:0.0}, " +
                $"flight {time:0.00}s, at {plan.Spot ?? "centre"}{(plan.Spot != null ? $" x{plan.Gain:0.00}" : "")}" +
                $"{(plan.Blocked ? ", BLOCKED" : "")}{(reachable ? "" : ", OUT OF RANGE")}");
    }
}
