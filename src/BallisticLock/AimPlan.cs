using System.Collections.Generic;
using UnityEngine;

namespace BallisticLock;

/// <summary>
/// Where a shot at the locked target goes and how: the best weak spot for the weapon in hand if one is
/// in view and its flight path is clear, else the creature's centre. Shared by the aim patch and the HUD,
/// so both always agree on the point.
/// </summary>
internal static class AimPlan
{
    internal struct Shot
    {
        public Vector3 Point;     // Point aimed at, before leading a moving target.
        public Vector3 Delta;     // From the launch point to the led aim point.
        public float Elevation;   // Launch elevation, degrees, after the game's launch angle.
        public float Time;        // Flight time, seconds.
        public bool Reachable;
        public bool Blocked;      // Terrain, trees, rocks or buildings cut the flight path.
        public string Spot;       // Weak spot name, or null for the centre.
        public WeakSpot SpotObject;
        public float Gain;        // Damage on the spot over damage on the body.
    }

    private const int LeadIterations = 3;
    private const float MaxLeadSeconds = 3f;
    private const float PathSpacing = 1f;
    private const float AnchorMargin = 0.3f; // The surface aimed at does not count as blocking its own shot.

    private static readonly List<(float X, float Y)> _path = new();
    private static readonly List<float> _damage = new();
    private static readonly List<WeakSpot> _spots = new();
    private static readonly List<int> _order = new();
    private static int _solidMask;

    private static int SolidMask => _solidMask != 0 ? _solidMask
        : _solidMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");

    /// <summary>The shot at whatever is locked: the anchor point with a grappling hook, else the target.</summary>
    internal static Shot ForLock(Player shooter, WeaponProfile w, float speed, Vector3 origin) =>
        Anchor.Active ? SolveToPoint(w, speed, origin, Anchor.Point) : Make(shooter, TargetLock.Target, w, speed, origin);

    /// <summary>Solves the shot at a still point, such as a surface for the grappling hook.</summary>
    internal static Shot SolveToPoint(WeaponProfile w, float speed, Vector3 origin, Vector3 point) =>
        Solve(w, speed, origin, point, Vector3.zero, AnchorMargin);

    /// <summary>Picks the aim point for a shot fired at <paramref name="speed"/> from <paramref name="origin"/>.</summary>
    internal static Shot Make(Player shooter, Character target, WeaponProfile w, float speed, Vector3 origin)
    {
        Shot fallback = default;
        bool haveFallback = false;
        if (Plugin.AimWeakSpots.Value)
        {
            RankSpots(shooter, target, w);
            Vector3 eye = GameCamera.instance != null ? GameCamera.instance.transform.position : origin;
            foreach (int i in _order)
            {
                WeakSpot spot = _spots[i];
                Vector3 point = SpotPoint(spot);
                if (Physics.Linecast(eye, point, SolidMask, QueryTriggerInteraction.Ignore))
                    continue; // Out of view from the camera.
                Shot s = SolveTo(target, w, speed, origin, point);
                s.Spot = SpotLabel(spot.gameObject.name);
                s.SpotObject = spot;
                s.Gain = _damage[i];
                if (s.Reachable && !s.Blocked)
                    return s;
                if (!haveFallback && s.Reachable)
                {
                    fallback = s;
                    haveFallback = true;
                }
            }
        }
        Shot centre = SolveTo(target, w, speed, origin, target.GetCenterPoint());
        // A blocked weak spot is still a better fallback than a blocked centre.
        return centre.Reachable && !centre.Blocked || !haveFallback ? centre : fallback;
    }

    /// <summary>Solves the shot at one point, leading a moving target, and checks its flight path.</summary>
    internal static Shot SolveTo(Character target, WeaponProfile w, float speed, Vector3 origin, Vector3 point)
    {
        Vector3 velocity = Plugin.LeadMovingTargets.Value ? target.GetVelocity() : Vector3.zero;
        if (!target.IsFlying())
            velocity.y = 0f;
        return Solve(w, speed, origin, point, velocity, Mathf.Min(target.GetRadius(), 0.5f));
    }

    private static Shot Solve(WeaponProfile w, float speed, Vector3 origin, Vector3 point, Vector3 velocity, float margin)
    {
        var s = new Shot { Point = point, Gain = 1f };
        for (int i = 0; i < LeadIterations; i++)
        {
            s.Delta = point + velocity * Mathf.Min(s.Time, MaxLeadSeconds) - origin;
            float x = new Vector2(s.Delta.x, s.Delta.z).magnitude;
            if (x < 0.25f)
            {
                s.Reachable = true;
                s.Elevation = Mathf.Atan2(s.Delta.y, Mathf.Max(x, 0.001f)) * Mathf.Rad2Deg;
                return s;
            }
            s.Reachable = Solver.Solve(speed, w.Gravity, w.Drag, WeaponProfile.Dt, w.Steps, x, s.Delta.y,
                out s.Elevation, out s.Time);
            if (velocity.sqrMagnitude < 0.01f)
                break;
        }
        s.Blocked = s.Reachable && PathBlocked(w, speed, s.Elevation, origin, s.Delta, margin);
        return s;
    }

    /// <summary>
    /// True when terrain, trees, rocks or buildings cut the flight path before the aim point. Creatures
    /// do not count. The path stops <paramref name="margin"/> short, so the ground under a target is ignored.
    /// </summary>
    private static bool PathBlocked(WeaponProfile w, float speed, float elevation, Vector3 origin, Vector3 delta,
        float margin)
    {
        float x = new Vector2(delta.x, delta.z).magnitude;
        float until = x - margin;
        if (until <= 0f)
            return false;

        Reach.Path(speed, elevation, w.Gravity, w.Drag, WeaponProfile.Dt, w.Steps, until, PathSpacing, _path);
        Vector3 across = new Vector3(delta.x, 0f, delta.z).normalized;
        Vector3 prev = origin;
        for (int i = 1; i < _path.Count; i++)
        {
            Vector3 next = origin + across * _path[i].X + Vector3.up * _path[i].Y;
            if (Physics.Linecast(prev, next, SolidMask, QueryTriggerInteraction.Ignore))
                return true;
            prev = next;
        }
        return false;
    }

    /// <summary>
    /// Fills _spots, _damage (as gain over the body) and _order with the weak spots worth aiming at, using
    /// the game's own damage math: weapon plus ammo damage through HitData.ApplyResistance with the body's
    /// or the spot's modifiers, exactly as Character.ApplyDamage does on a hit.
    /// </summary>
    private static void RankSpots(Player shooter, Character target, WeaponProfile w)
    {
        _spots.Clear();
        _damage.Clear();
        _order.Clear();
        if (target.m_weakSpots == null || target.m_weakSpots.Length == 0)
            return;

        HitData hit = BaseHit(w);
        float body = DamageWith(hit, target.GetDamageModifiers());
        if (body <= 0f)
            return;

        foreach (WeakSpot spot in target.m_weakSpots)
        {
            if (spot == null || spot.m_collider == null || !spot.m_collider.enabled || !spot.gameObject.activeInHierarchy)
                continue;
            _spots.Add(spot);
            _damage.Add(DamageWith(hit, target.GetDamageModifiers(spot)));
        }
        SpotRanking.Rank(body, _damage, _order);
        for (int i = 0; i < _damage.Count; i++)
            _damage[i] /= body;
    }

    /// <summary>
    /// Damage of a full-draw hit on the body (spot null) or on a weak spot, from weapon and ammo damage and
    /// the target's resistances. Leaves out skill, buffs and armour; DamageCalibration corrects for those.
    /// With <paramref name="immediate"/>, only the part the hit takes at once: Character.Damage turns fire,
    /// poison and spirit into status effects that deal it over the following seconds.
    /// </summary>
    internal static float BaseDamage(Character target, WeaponProfile w, WeakSpot spot, bool immediate = false) =>
        DamageWith(BaseHit(w), spot != null ? target.GetDamageModifiers(spot) : target.GetDamageModifiers(), immediate);

    private static HitData BaseHit(WeaponProfile w)
    {
        var hit = new HitData();
        hit.m_damage.Add(w.Weapon.GetDamage());
        if (w.Ammo != null)
            hit.m_damage.Add(w.Ammo.GetDamage());
        return hit;
    }

    private static float DamageWith(HitData hit, HitData.DamageModifiers mods, bool immediate = false)
    {
        HitData h = hit.Clone();
        h.ApplyResistance(mods, out _);
        if (immediate)
            h.m_damage.m_fire = h.m_damage.m_poison = h.m_damage.m_spirit = 0f;
        return h.GetTotalDamage();
    }

    private static Vector3 SpotPoint(WeakSpot spot) => spot.m_collider.bounds.center;

    /// <summary>English API name for the weak spot objects the game has (trolls, Gjall, Seeker Soldier, the Hive).</summary>
    private static string SpotLabel(string objectName)
    {
        string n = objectName.ToLowerInvariant();
        if (n.Contains("head")) return "head";
        if (n.Contains("eggs")) return "eggs";
        if (n.Contains("ass")) return "tail";
        if (n.Contains("eye")) return "eye";
        return objectName;
    }

    /// <summary>Weak spot name for the player; <see cref="SpotLabel"/> stays as the API value.</summary>
    internal static string SpotDisplay(WeakSpot spot)
    {
        string name = spot.gameObject.name;
        string n = name.ToLowerInvariant();
        if (n.Contains("head")) return Lang.T("head", "cabeza");
        if (n.Contains("eggs")) return Lang.T("eggs", "huevos");
        if (n.Contains("ass")) return Lang.T("tail", "cola");
        if (n.Contains("eye")) return Lang.T("eye", "ojo");
        return name;
    }
}
