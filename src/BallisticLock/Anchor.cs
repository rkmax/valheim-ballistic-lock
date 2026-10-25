using HarmonyLib;
using UnityEngine;

namespace BallisticLock;

/// <summary>
/// The surface point locked with a grappling hook in hand: what is under the crosshair when the lock key
/// is pressed. It moves with the object it sits on, and lets go once the hook attaches.
/// </summary>
internal static class Anchor
{
    private static int _mask;
    private static Transform _on;
    private static Vector3 _local;

    // Projectile.s_rayMaskSolids without the character layers: the hook is aimed at surfaces only.
    private static int Mask => _mask != 0 ? _mask : _mask = LayerMask.GetMask("Default", "static_solid",
        "Default_small", "piece", "piece_nonsolid", "terrain", "vehicle");

    internal static bool Active => _on != null;
    internal static Vector3 Point => _on.TransformPoint(_local);

    /// <summary>False when the game would not attach the hook to the locked surface (see CanAttach).</summary>
    internal static bool Attachable { get; private set; }

    /// <summary>Distance at which the rope breaks (GrapplingPoint.m_maxLength).</summary>
    internal static float RopeLength(WeaponProfile w) => w.Grapple.m_maxLength;

    /// <summary>Locks the surface under the crosshair within MaxRange. False when there is none.</summary>
    internal static bool Acquire(WeaponProfile w)
    {
        GameCamera cam = GameCamera.instance;
        if (cam == null)
            return false;
        Transform t = cam.transform;
        if (!Physics.Raycast(t.position, t.forward, out RaycastHit hit, Plugin.MaxRange.Value, Mask,
                QueryTriggerInteraction.Ignore))
            return false;
        _on = hit.collider.transform;
        _local = _on.InverseTransformPoint(hit.point);
        Attachable = CanAttach(w.Projectile, hit.collider);
        CameraFollow.Reset();
        return true;
    }

    internal static void Clear() => _on = null;

    /// <summary>
    /// Whether a hook landing on collider spawns its rope point, with the checks of Projectile.OnHit,
    /// Projectile.SpawnOnHit and GrapplingPoint.CanAttach.
    /// </summary>
    private static bool CanAttach(Projectile proj, Collider collider)
    {
        GameObject go = Projectile.FindHitObject(collider);
        bool terrain = collider.GetComponent<Heightmap>() != null;
        if (terrain && !proj.m_spawnOnTerrain)
            return false;
        if (go.GetComponent<WearNTear>() != null && !proj.m_spawnOnWearNTear)
            return false;
        if (proj.m_groundHitOnly && go.GetComponent<Heightmap>() == null)
            return false;
        if (proj.m_staticHitOnly && (collider.attachedRigidbody != null || go.GetComponent<IDestructible>() != null))
            return false;
        return go.GetComponent<GrapplingBlocker>() == null;
    }

    /// <summary>The hook has attached: the shot is done, so the camera stops turning toward the point.</summary>
    [HarmonyPatch(typeof(GrapplingPoint), nameof(GrapplingPoint.Activate))]
    private static class ActivatePatch
    {
        private static void Postfix(Character character)
        {
            if (character != null && character == Player.m_localPlayer)
                Clear();
        }
    }
}
