using UnityEngine;

namespace BallisticLock;

/// <summary>Whether the shot in hand reaches the locked target, recomputed a few times per second.</summary>
internal static class ShotInfo
{
    internal enum State { None, Reaches, NeedsMoreDraw, OutOfRange, Blocked, NoAmmo }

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
            string missing = WeaponProfile.MissingAmmo(p);
            Status = missing != null ? State.NoAmmo : State.None;
            Text = missing != null ? $"sin {missing}" : "";
            return;
        }

        Vector3 origin = p.m_eye.position;
        bool drawing = w.BowDraw && p.IsDrawingBow();
        float draw = w.BowDraw ? (drawing ? p.GetAttackDrawPercentage() : 0f) : 1f;
        float dt = WeaponProfile.Dt;

        // Choose the point with a full-draw shot, then see what the current draw does there.
        AimPlan.Shot best = AimPlan.Make(p, target, w, w.SpeedAt(1f), origin);
        Vector3 delta = best.Delta;
        float x = new Vector2(delta.x, delta.z).magnitude;
        float dist = (best.Point - origin).magnitude;
        bool full = best.Reachable;
        float minDraw = w.BowDraw && full ? Reach.MinDraw(w.SpeedAt, w.Gravity, w.Drag, dt, w.Steps, x, delta.y) : float.NaN;
        bool now = w.BowDraw ? full && draw >= minDraw : full;
        AimPlan.Shot shot = now && w.BowDraw ? AimPlan.SolveTo(target, w, w.SpeedAt(draw), origin, best.Point) : best;

        string line1;
        if (!full)
        {
            Status = State.OutOfRange;
            line1 = $"{dist:0} m · fuera de alcance (máx {w.LevelRange:0} m)";
        }
        else if (shot.Blocked)
        {
            Status = State.Blocked;
            line1 = $"{dist:0} m · obstáculo en el camino";
        }
        else
        {
            Status = now ? State.Reaches : State.NeedsMoreDraw;
            float spread = Reach.SpreadAt(dist, w.AccuracyAt(w.BowDraw ? Mathf.Max(draw, minDraw) : 1f, p));
            line1 = $"{dist:0} m · {shot.Time:0.0} s" + (spread >= 0.05f ? $" · ±{spread:0.0} m" : "");
        }

        string line2 = w.BowDraw && full && Status != State.Blocked ? $"\ntensado {draw * 100f:0}% (mín. {minDraw * 100f:0}%)" : "";
        if (best.Spot != null)
            line2 += $"\npunto débil: {best.Spot} ×{best.Gain:0.0}";
        string name = Localization.instance.Localize(w.Weapon.m_shared.m_name);
        if (w.Ammo != null)
            name += " · " + Localization.instance.Localize(w.Ammo.m_shared.m_name);
        Text = line1 + line2 + "\n" + name;
    }
}
