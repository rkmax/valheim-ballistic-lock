using UnityEngine;

namespace BallisticLock;

/// <summary>Whether the shot in hand reaches the locked target or anchor point, recomputed a few times per second.</summary>
internal static class ShotInfo
{
    internal enum State { None, Reaches, NeedsMoreDraw, OutOfRange, Blocked, NoAmmo }

    private const float Interval = 0.1f;
    private static float _next;

    internal static State Status { get; private set; }
    internal static string Text { get; private set; } = "";

    /// <summary>Weak spot aimed at by the last update, or null for the centre.</summary>
    internal static string Spot { get; private set; }

    /// <summary>Target null means the anchor point of a grappling hook.</summary>
    internal static void Update(Player p, Character target)
    {
        if (Time.time < _next)
            return;
        _next = Time.time + Interval;

        Spot = null;
        WeaponProfile w = WeaponProfile.ForEquipped(p);
        if (w == null)
        {
            string missing = WeaponProfile.MissingAmmo(p);
            Status = missing != null ? State.NoAmmo : State.None;
            Text = missing != null ? Lang.T($"no {missing}", $"sin {missing}") : "";
            return;
        }

        Vector3 origin = p.m_eye.position;
        bool drawing = w.BowDraw && p.IsDrawingBow();
        float draw = w.BowDraw ? (drawing ? p.GetAttackDrawPercentage() : 0f) : 1f;
        float dt = WeaponProfile.Dt;

        // Choose the point with a full-draw shot, then see what the current draw does there.
        AimPlan.Shot best = target != null ? AimPlan.Make(p, target, w, w.SpeedAt(1f), origin)
            : AimPlan.SolveToPoint(w, w.SpeedAt(1f), origin, Anchor.Point);
        Vector3 delta = best.Delta;
        float x = new Vector2(delta.x, delta.z).magnitude;
        float dist = (best.Point - origin).magnitude;
        bool full = best.Reachable;
        float minDraw = w.BowDraw && full ? Reach.MinDraw(w.SpeedAt, w.Gravity, w.Drag, dt, w.Steps, x, delta.y) : float.NaN;
        bool now = w.BowDraw ? full && draw >= minDraw : full;
        AimPlan.Shot shot = !now || !w.BowDraw ? best
            : target != null ? AimPlan.SolveTo(target, w, w.SpeedAt(draw), origin, best.Point)
            : AimPlan.SolveToPoint(w, w.SpeedAt(draw), origin, best.Point);
        float rope = target == null && w.Grapple != null ? Anchor.RopeLength(w) : float.PositiveInfinity;

        string line1;
        if (target == null && !Anchor.Attachable)
        {
            Status = State.Blocked;
            line1 = $"{dist:0} m · " + Lang.T("the hook can't attach here", "el gancho no engancha aquí");
        }
        else if (Vector3.Distance(p.transform.position, best.Point) > rope)
        {
            Status = State.OutOfRange;
            line1 = $"{dist:0} m · " + Lang.T($"out of rope (max {rope:0} m)", $"fuera de la cuerda (máx {rope:0} m)");
        }
        else if (!full)
        {
            Status = State.OutOfRange;
            line1 = $"{dist:0} m · " + Lang.T($"out of range (max {w.LevelRange:0} m)", $"fuera de alcance (máx {w.LevelRange:0} m)");
        }
        else if (shot.Blocked)
        {
            Status = State.Blocked;
            line1 = $"{dist:0} m · " + Lang.T("obstacle in the way", "obstáculo en el camino");
        }
        else
        {
            Status = now ? State.Reaches : State.NeedsMoreDraw;
            float spread = Reach.SpreadAt(dist, w.AccuracyAt(w.BowDraw ? Mathf.Max(draw, minDraw) : 1f, p));
            line1 = $"{dist:0} m · {shot.Time:0.0} s" + (spread >= 0.05f ? $" · ±{spread:0.0} m" : "");
        }

        string line2 = w.BowDraw && full && Status != State.Blocked ? "\n" + Lang.T($"draw {draw * 100f:0}% (min {minDraw * 100f:0}%)", $"tensado {draw * 100f:0}% (mín. {minDraw * 100f:0}%)") : "";
        Spot = best.Spot;
        if (best.Spot != null)
            line2 += "\n" + Lang.T($"weak spot: {AimPlan.SpotDisplay(best.SpotObject)} ×{best.Gain:0.0}", $"punto débil: {AimPlan.SpotDisplay(best.SpotObject)} ×{best.Gain:0.0}");
        if (target != null)
            line2 += "\n" + Estimate(p, target, w, best);
        string name = Localization.instance.Localize(w.Weapon.m_shared.m_name);
        if (w.Ammo != null)
            name += " · " + Localization.instance.Localize(w.Ammo.m_shared.m_name);
        Text = line1 + line2 + "\n" + name;
    }

    /// <summary>
    /// "~3 flechas" at full draw on the aimed point, with sneak attack and stagger bonuses, corrected by
    /// what earlier hits really did. Marked "(estimado)" until a hit has been measured.
    /// </summary>
    private static string Estimate(Player p, Character target, WeaponProfile w, AimPlan.Shot best)
    {
        DamageCalibration cal = HitTracker.For(w);
        float sneak = Bonuses.Sneak(target, w.Weapon);
        float stagger = Bonuses.Stagger(target);
        float perShot = AimPlan.BaseDamage(target, w, best.SpotObject) * cal.Factor * stagger;
        int shots = KillEstimate.Shots(target.GetHealth(), perShot, sneak);

        string text = shots < 0 ? Lang.T("no damage", "sin daño")
            : $"~{shots} {ShotWord(w)}" + (cal.Samples == 0 ? Lang.T(" (estimated)", " (estimado)") : "");
        if (sneak > 1f)
            text += Lang.T($" · sneak ×{sneak:0.#}", $" · sigilo ×{sneak:0.#}");
        if (stagger > 1f)
            text += Lang.T(" · staggered ×2", " · aturdido ×2");
        return text;
    }

    private static string ShotWord(WeaponProfile w)
    {
        string ammo = w.Weapon.m_shared.m_ammoType ?? "";
        if (ammo.Contains("arrow"))
            return Lang.T("arrows", "flechas");
        if (ammo.Contains("bolt"))
            return Lang.T("bolts", "virotes");
        if (w.Weapon.m_shared.m_skillType == Skills.SkillType.Spears)
            return Lang.T("spears", "lanzas");
        return w.Attack.m_consumeItem ? Lang.T("bombs", "bombas") : Lang.T("shots", "tiros");
    }
}
