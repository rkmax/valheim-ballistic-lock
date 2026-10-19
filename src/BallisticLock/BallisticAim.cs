using HarmonyLib;
using UnityEngine;

namespace BallisticLock;

/// <summary>
/// Replaces the aim direction of the local player's projectiles while locked, so the shot,
/// fired the way Attack.FireProjectileBurst fires it, lands on the target.
/// </summary>
[HarmonyPatch(typeof(Attack), "GetProjectileSpawnPoint")]
internal static class BallisticAim
{
    private const int LeadIterations = 3;
    private const float MaxLeadSeconds = 3f;

    private static readonly AccessTools.FieldRef<Attack, Humanoid> AttackCharacter =
        AccessTools.FieldRefAccess<Attack, Humanoid>("m_character");
    private static readonly AccessTools.FieldRef<Attack, ItemDrop.ItemData> AttackWeapon =
        AccessTools.FieldRefAccess<Attack, ItemDrop.ItemData>("m_weapon");
    private static readonly AccessTools.FieldRef<Attack, ItemDrop.ItemData> AttackAmmo =
        AccessTools.FieldRefAccess<Attack, ItemDrop.ItemData>("m_ammoItem");
    private static readonly AccessTools.FieldRef<Attack, float> AttackDraw =
        AccessTools.FieldRefAccess<Attack, float>("m_attackDrawPercentage");

    private static void Postfix(Attack __instance, ref Vector3 spawnPoint, ref Vector3 aimDir)
    {
        Character target = TargetLock.Target;
        Player player = Player.m_localPlayer;
        if (target == null || player == null || CameraFollow.Manual || AttackCharacter(__instance) != player)
            return;
        WeaponProfile shot = WeaponProfile.Build(__instance, AttackWeapon(__instance), AttackAmmo(__instance));
        if (shot == null)
            return;

        float draw = AttackDraw(__instance);
        float speed = shot.SpeedAt(draw);
        Vector3 velocity = Plugin.LeadMovingTargets.Value ? target.GetVelocity() : Vector3.zero;
        if (!target.IsFlying())
            velocity.y = 0f;

        Vector3 aimPoint = target.GetCenterPoint();
        float elevation = 0f, time = 0f;
        bool reachable = false;
        Vector3 delta = Vector3.zero;
        for (int i = 0; i < LeadIterations; i++)
        {
            delta = aimPoint + velocity * Mathf.Min(time, MaxLeadSeconds) - spawnPoint;
            float horizontal = new Vector2(delta.x, delta.z).magnitude;
            if (horizontal < 0.25f)
                return;
            reachable = Solver.Solve(speed, shot.Gravity, shot.Drag, WeaponProfile.Dt, shot.Steps, horizontal, delta.y,
                out elevation, out time);
            if (velocity.sqrMagnitude < 0.01f)
                break;
        }

        // The game tilts aimDir down by m_launchAngle before firing; pre-tilt it up by the same amount.
        float aimElevation = Mathf.Clamp(elevation + __instance.m_launchAngle, -89f, 89f);
        float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
        aimDir = Quaternion.Euler(-aimElevation, yaw, 0f) * Vector3.forward;

        if (Plugin.DebugLog.Value)
            Plugin.Log.LogInfo($"Shot at {target.m_name}: speed {speed:0.0}, gravity {shot.Gravity:0.00}, " +
                $"drag {shot.Drag:0.0000}, draw {draw:0.00}, elevation {elevation:0.0}, " +
                $"flight {time:0.00}s, lead {velocity.magnitude:0.0} m/s{(reachable ? "" : ", OUT OF RANGE")}");
    }
}
