using System.Collections.Generic;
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
    private const int MaxSteps = 1000;

    private static readonly AccessTools.FieldRef<Attack, Humanoid> AttackCharacter =
        AccessTools.FieldRefAccess<Attack, Humanoid>("m_character");
    private static readonly AccessTools.FieldRef<Attack, ItemDrop.ItemData> AttackAmmo =
        AccessTools.FieldRefAccess<Attack, ItemDrop.ItemData>("m_ammoItem");
    private static readonly AccessTools.FieldRef<Attack, float> AttackDraw =
        AccessTools.FieldRefAccess<Attack, float>("m_attackDrawPercentage");

    private static readonly Dictionary<GameObject, Projectile> _projectiles = new();

    private static void Postfix(Attack __instance, ref Vector3 spawnPoint, ref Vector3 aimDir)
    {
        Character target = TargetLock.Target;
        Player player = Player.m_localPlayer;
        if (target == null || player == null || CameraFollow.Manual || AttackCharacter(__instance) != player)
            return;
        if (!TryBuild(__instance, out float speed, out Projectile proj))
            return;

        float dt = Time.fixedDeltaTime;
        int steps = proj.m_ttl > 0f ? Mathf.Min(Mathf.CeilToInt(proj.m_ttl / dt), MaxSteps) : MaxSteps;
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
            reachable = Solver.Solve(speed, proj.m_gravity, proj.m_drag, dt, steps, horizontal, delta.y,
                out elevation, out time);
            if (velocity.sqrMagnitude < 0.01f)
                break;
        }

        // The game tilts aimDir down by m_launchAngle before firing; pre-tilt it up by the same amount.
        float aimElevation = Mathf.Clamp(elevation + __instance.m_launchAngle, -89f, 89f);
        float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
        aimDir = Quaternion.Euler(-aimElevation, yaw, 0f) * Vector3.forward;

        if (Plugin.DebugLog.Value)
            Plugin.Log.LogInfo($"Shot at {target.m_name}: speed {speed:0.0}, gravity {proj.m_gravity:0.00}, " +
                $"drag {proj.m_drag:0.0000}, draw {AttackDraw(__instance):0.00}, elevation {elevation:0.0}, " +
                $"flight {time:0.00}s, lead {velocity.magnitude:0.0} m/s{(reachable ? "" : ", OUT OF RANGE")}");
    }

    /// <summary>Launch speed and projectile prefab, computed as Attack.FireProjectileBurst does.</summary>
    private static bool TryBuild(Attack atk, out float speed, out Projectile proj)
    {
        speed = 0f;
        proj = null;
        if (atk.m_attackType != Attack.AttackType.Projectile)
            return false;

        GameObject prefab = atk.m_attackProjectile;
        float vel = atk.m_projectileVel;
        float velMin = atk.m_projectileVelMin;
        AnimationCurve curve = atk.m_drawVelocityCurve;
        ItemDrop.ItemData ammo = AttackAmmo(atk);
        if (ammo != null && ammo.m_shared.m_attack.m_attackProjectile != null)
        {
            Attack ammoAtk = ammo.m_shared.m_attack;
            prefab = ammoAtk.m_attackProjectile;
            vel += ammoAtk.m_projectileVel;
            velMin += ammoAtk.m_projectileVelMin;
            curve = ammoAtk.m_drawVelocityCurve;
        }
        if (prefab == null)
            return false;

        if (atk.m_bowDraw)
            speed = Mathf.Lerp(velMin, vel, curve.Evaluate(AttackDraw(atk)));
        else if (atk.m_randomVelocity)
            speed = (velMin + vel) * 0.5f; // The game rolls Random.Range(min, max); aim for the middle.
        else
            speed = vel;

        if (!_projectiles.TryGetValue(prefab, out proj))
        {
            proj = prefab.GetComponent<Projectile>();
            _projectiles[prefab] = proj;
        }
        return proj != null && speed > 0.1f;
    }
}
