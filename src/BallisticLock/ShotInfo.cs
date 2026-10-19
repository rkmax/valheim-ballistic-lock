using System.Collections.Generic;
using UnityEngine;

namespace BallisticLock;

/// <summary>Whether the shot in hand reaches the locked target, recomputed a few times per second.</summary>
internal static class ShotInfo
{
    internal enum State { None, Reaches, NeedsMoreDraw, OutOfRange, Blocked }

    private const float Interval = 0.1f;
    private const float PathSpacing = 1f;

    private static readonly List<(float X, float Y)> _path = new();
    private static int _solidMask;
    private static float _next;

    internal static State Status { get; private set; }
    internal static string Text { get; private set; } = "";

    internal static void Update(Player p, Character target)
    {
        if (Time.time < _next)
            return;
        _next = Time.time + Interval;

        WeaponProfile w = WeaponProfile.ForEquipped(p);
        if (w == null)
        {
            Status = State.None;
            Text = "";
            return;
        }

        Vector3 delta = target.GetCenterPoint() - p.m_eye.position;
        float x = new Vector2(delta.x, delta.z).magnitude;
        float dist = delta.magnitude;
        bool drawing = w.BowDraw && p.IsDrawingBow();
        float draw = w.BowDraw ? (drawing ? p.GetAttackDrawPercentage() : 0f) : 1f;

        float dt = WeaponProfile.Dt;
        bool full = Reach.Reaches(w.SpeedAt(1f), w.Gravity, w.Drag, dt, w.Steps, x, delta.y);
        float minDraw = w.BowDraw && full ? Reach.MinDraw(w.SpeedAt, w.Gravity, w.Drag, dt, w.Steps, x, delta.y) : float.NaN;
        bool now = w.BowDraw ? full && draw >= minDraw : full;
        Status = !full ? State.OutOfRange : now ? State.Reaches : State.NeedsMoreDraw;

        string line1;
        if (full)
        {
            // The shot that would leave now, or at full draw if this draw falls short.
            float speed = w.SpeedAt(now ? draw : 1f);
            Solver.Solve(speed, w.Gravity, w.Drag, dt, w.Steps, x, delta.y, out float elevation, out float time);
            if (PathBlocked(w, speed, elevation, p.m_eye.position, delta, x, target.GetRadius()))
            {
                Status = State.Blocked;
                line1 = $"{dist:0} m · obstáculo en el camino";
            }
            else
            {
                float spread = Reach.SpreadAt(dist, w.AccuracyAt(w.BowDraw ? Mathf.Max(draw, minDraw) : 1f, p));
                line1 = $"{dist:0} m · {time:0.0} s" + (spread >= 0.05f ? $" · ±{spread:0.0} m" : "");
            }
        }
        else
            line1 = $"{dist:0} m · fuera de alcance (máx {w.LevelRange:0} m)";

        string line2 = w.BowDraw && full && Status != State.Blocked ? $"\ntensado {draw * 100f:0}% (mín. {minDraw * 100f:0}%)" : "";
        string name = Localization.instance.Localize(w.Weapon.m_shared.m_name);
        if (w.Ammo != null)
            name += " · " + Localization.instance.Localize(w.Ammo.m_shared.m_name);
        Text = line1 + line2 + "\n" + name;
    }

    /// <summary>
    /// True when terrain, trees, rocks or buildings cut the flight path before it reaches the target.
    /// Creatures do not count. The path stops at the target's edge, so the ground it stands on is ignored.
    /// </summary>
    private static bool PathBlocked(WeaponProfile w, float speed, float elevation, Vector3 origin, Vector3 delta,
        float x, float targetRadius)
    {
        if (_solidMask == 0)
            _solidMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
        float until = Mathf.Max(0f, x - targetRadius);
        if (until <= 0f)
            return false;

        Reach.Path(speed, elevation, w.Gravity, w.Drag, WeaponProfile.Dt, w.Steps, until, PathSpacing, _path);
        Vector3 across = new Vector3(delta.x, 0f, delta.z).normalized;
        Vector3 prev = origin;
        for (int i = 1; i < _path.Count; i++)
        {
            Vector3 next = origin + across * _path[i].X + Vector3.up * _path[i].Y;
            if (Physics.Linecast(prev, next, _solidMask, QueryTriggerInteraction.Ignore))
                return true;
            prev = next;
        }
        return false;
    }
}
