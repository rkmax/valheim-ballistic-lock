using UnityEngine;

namespace BallisticLock;

/// <summary>Whether the shot in hand reaches the locked target, recomputed a few times per second.</summary>
internal static class ShotInfo
{
    internal enum State { None, Reaches, NeedsMoreDraw, OutOfRange }

    private const float Interval = 0.1f;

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
            Solver.Solve(w.SpeedAt(now ? draw : 1f), w.Gravity, w.Drag, dt, w.Steps, x, delta.y, out _, out float time);
            float spread = Reach.SpreadAt(dist, w.AccuracyAt(w.BowDraw ? Mathf.Max(draw, minDraw) : 1f, p));
            line1 = $"{dist:0} m · {time:0.0} s" + (spread >= 0.05f ? $" · ±{spread:0.0} m" : "");
        }
        else
            line1 = $"{dist:0} m · fuera de alcance (máx {w.LevelRange:0} m)";

        string line2 = w.BowDraw && full ? $"\ntensado {draw * 100f:0}% (mín. {minDraw * 100f:0}%)" : "";
        string name = Localization.instance.Localize(w.Weapon.m_shared.m_name);
        if (w.Ammo != null)
            name += " · " + Localization.instance.Localize(w.Ammo.m_shared.m_name);
        Text = line1 + line2 + "\n" + name;
    }
}
