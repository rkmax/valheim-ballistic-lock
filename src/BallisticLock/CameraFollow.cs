using HarmonyLib;
using UnityEngine;

namespace BallisticLock;

/// <summary>
/// Turns the look direction toward the locked target. Moving the mouse hands the camera back to the
/// player; after ResumeDelay seconds without mouse input the camera follows the target again.
/// </summary>
internal static class CameraFollow
{
    private const float TakeOverDegrees = 0.5f; // Per-frame look input that counts as taking control.

    private static float _manualUntil;

    /// <summary>True while the player is steering the camera by hand during a lock.</summary>
    internal static bool Manual => TargetLock.Target != null && Time.time < _manualUntil;

    internal static void Reset() => _manualUntil = 0f;

    private static readonly AccessTools.FieldRef<Character, Quaternion> LookYaw =
        AccessTools.FieldRefAccess<Character, Quaternion>("m_lookYaw");
    private static readonly AccessTools.FieldRef<Player, float> LookPitch =
        AccessTools.FieldRefAccess<Player, float>("m_lookPitch");

    private static bool Active(Player p) =>
        Plugin.CameraFollow.Value && p != null && p == Player.m_localPlayer && TargetLock.Target != null;

    [HarmonyPatch(typeof(Player), nameof(Player.SetMouseLook))]
    private static class SetMouseLookPatch
    {
        private static void Prefix(Player __instance, ref Vector2 mouseLook)
        {
            if (!Active(__instance))
                return;
            // Moving the mouse takes the camera; running keeps it, so fleeing never swings it back.
            if (mouseLook.sqrMagnitude > TakeOverDegrees * TakeOverDegrees || Manual && __instance.IsRunning())
                _manualUntil = Time.time + Plugin.ResumeDelay.Value;
            else if (!Manual)
                mouseLook = Vector2.zero;
        }
    }

    [HarmonyPatch(typeof(PlayerController), "LateUpdate")]
    private static class LateUpdatePatch
    {
        private static void Postfix()
        {
            Player p = Player.m_localPlayer;
            GameCamera cam = GameCamera.instance;
            if (!Active(p) || Manual || cam == null)
                return;

            Vector3 to = TargetLock.Target.GetCenterPoint() - cam.transform.position;
            Vector3 flat = new(to.x, 0f, to.z);
            if (flat.magnitude < 0.5f)
                return;

            float t = 1f - Mathf.Exp(-Plugin.CameraSpeed.Value * Time.deltaTime);
            ref Quaternion yaw = ref LookYaw(p);
            yaw = Quaternion.Slerp(yaw, Quaternion.LookRotation(flat), t);
            ref float pitch = ref LookPitch(p);
            float targetPitch = -Mathf.Atan2(to.y, flat.magnitude) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(Mathf.LerpAngle(pitch, targetPitch, t), -89f, 89f);
        }
    }
}
