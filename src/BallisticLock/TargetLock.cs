using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace BallisticLock;

internal static class TargetLock
{
    private const float BreakRangeFactor = 1.2f;

    private static readonly Func<Player, bool> TakeInput =
        AccessTools.MethodDelegate<Func<Player, bool>>(AccessTools.Method(typeof(Player), "TakeInput"));

    private static readonly HashSet<string> _allowed = new(StringComparer.OrdinalIgnoreCase);
    private static string _allowedRaw;
    private static int _sightMask;
    private static float _lastSeen;
    private static readonly List<Candidate> _candidates = new();
    private static readonly List<Character> _candidateChars = new();

    internal static Character Target { get; private set; }

    /// <summary>The lock was set through LockApi: it does not depend on the lock key being held.</summary>
    internal static bool ByApi { get; private set; }

    /// <summary>A creature or, with a grappling hook, a surface point (see Anchor).</summary>
    internal static bool Locked => Target != null || Anchor.Active;

    /// <summary>Where the camera turns while locked.</summary>
    internal static Vector3 LookPoint => Target != null ? Target.GetCenterPoint() : Anchor.Point;

    internal static void Tick(Player p)
    {
        if (p == null || p.IsDead())
        {
            Target = null;
            ByApi = false;
            Anchor.Clear();
            return;
        }

        if (Target != null && !Keep(p, out string reason))
            Release(p, reason);
        if (Anchor.Active && !KeepAnchor(p, out string anchorReason))
            Release(p, anchorReason);

        if (!TakeInput(p))
            return;
        KeyCode key = Plugin.ToggleKey.Value;
        bool hold = Plugin.Mode.Value == LockMode.Hold;
        if (ZInput.GetKeyDown(key, false))
        {
            Plugin.ReloadIfEdited();
            ByApi = false; // The player takes over; the usual lock rules apply from here.
            if (Locked && !hold)
                Release(p, Lang.T("Lock-on off", "Lock-on desactivado"));
            else if (!Locked)
                Acquire(p);
        }
        else if (hold && Locked && !ByApi && !ZInput.GetKey(key, false))
        {
            // Letting go of the key is the release; no message needed.
            Target = null;
            Anchor.Clear();
        }
        else if (Target != null && !ByApi)
        {
            if (Pressed(Plugin.NextTargetKey.Value))
                Cycle(p, 1);
            else if (Pressed(Plugin.PrevTargetKey.Value))
                Cycle(p, -1);
        }
    }

    private static bool Pressed(KeyCode key) => key != KeyCode.None && ZInput.GetKeyDown(key, false);

    private static void Acquire(Player p)
    {
        WeaponProfile w = WeaponProfile.ForEquipped(p);
        if (w?.Grapple != null)
        {
            AcquireAnchor(p, w);
            return;
        }

        Character best = FindBest(p, anyWild: false);
        if (best != null)
        {
            Set(p, best);
            return;
        }

        // Say why nothing locked when a creature is in view but missing from Targets.
        Character unlisted = FindBest(p, anyWild: true);
        if (unlisted == null)
        {
            float reach = Mathf.Min(WeaponRange(p), Plugin.MaxRange.Value);
            string why = Lang.T($"range {reach:0} m", $"alcance {reach:0} m");
            float fog = Visibility.FogRange();
            if (fog < reach)
                why += Lang.T($" · fog {fog:0} m", $" · niebla {fog:0} m");
            string missing = WeaponProfile.MissingAmmo(p);
            if (missing != null)
                why += Lang.T($" · no {missing}", $" · sin {missing}");
            p.Message(MessageHud.MessageType.Center, Lang.T($"Lock-on: no target ({why})", $"Lock-on: sin objetivo ({why})"));
            return;
        }
        string prefab = Utils.GetPrefabName(unlisted.gameObject);
        p.Message(MessageHud.MessageType.Center,
            Lang.T($"Lock-on: {Localization.instance.Localize(unlisted.m_name)} is not in Targets ({prefab})",
                   $"Lock-on: {Localization.instance.Localize(unlisted.m_name)} no está en Targets ({prefab})"));
        Plugin.Log.LogInfo($"Not in Targets: {prefab}");
    }

    /// <summary>With a grappling hook, the lock goes on the surface under the crosshair instead of a creature.</summary>
    private static void AcquireAnchor(Player p, WeaponProfile w)
    {
        if (!Anchor.Acquire(w))
        {
            p.Message(MessageHud.MessageType.Center, Lang.T($"Lock-on: no surface (range {Plugin.MaxRange.Value:0} m)", $"Lock-on: sin superficie (alcance {Plugin.MaxRange.Value:0} m)"));
            return;
        }
        float dist = Vector3.Distance(p.transform.position, Anchor.Point);
        p.Message(MessageHud.MessageType.Center, Lang.T($"Lock-on: point at {dist:0} m", $"Lock-on: punto a {dist:0} m"));
    }

    private static void Set(Player p, Character c)
    {
        Target = c;
        ByApi = false;
        _lastSeen = Time.time;
        CameraFollow.Reset();
        p.Message(MessageHud.MessageType.Center, "Lock-on: " + Localization.instance.Localize(c.m_name));
    }

    /// <summary>
    /// Moves the lock to the creature next to the current one, on its right (dir 1) or left (dir -1).
    /// See Neighbor.Pick for how "next to" is decided.
    /// </summary>
    private static void Cycle(Player p, int dir)
    {
        GameCamera cam = GameCamera.instance;
        if (cam == null)
            return;

        RefreshAllowed();
        Vector3 origin = cam.transform.position;
        Vector3 forward = Flat(cam.transform.forward);
        float minDot = Mathf.Cos(Plugin.SwitchAngle.Value * Mathf.Deg2Rad);
        float weaponRange = WeaponRange(p);

        _candidates.Clear();
        _candidateChars.Clear();
        foreach (Character c in Character.GetAllCharacters())
        {
            if (c == Target || !Lockable(c, p))
                continue;
            if (!InLockRange(p, c, weaponRange))
                continue;
            Vector3 to = c.GetCenterPoint() - origin;
            if (Vector3.Dot(cam.transform.forward, to.normalized) < minDot || !InSight(origin, c))
                continue;
            _candidates.Add(ToCandidate(c.GetCenterPoint(), origin, forward));
            _candidateChars.Add(c);
        }

        Candidate current = ToCandidate(Target.GetCenterPoint(), origin, forward);
        int pick = Neighbor.Pick(current, _candidates, dir, Plugin.SwitchRadius.Value);
        Character chosen = pick >= 0 ? _candidateChars[pick] : null;
        _candidateChars.Clear();

        if (chosen == null)
            p.Message(MessageHud.MessageType.Center, Lang.T("Lock-on: no other target nearby", "Lock-on: no hay otro objetivo cerca"));
        else
            Set(p, chosen);
    }

    private static Candidate ToCandidate(Vector3 point, Vector3 origin, Vector3 forward) =>
        new(Vector3.SignedAngle(forward, Flat(point - origin), Vector3.up), point.x, point.y, point.z);

    private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

    /// <summary>Locks c for LockApi. Null on success, else why it was refused.</summary>
    internal static string SetByApi(Player p, Character c)
    {
        if (!Wild(c, p))
            return "not a valid target";
        Anchor.Clear();
        Set(p, c);
        ByApi = true;
        return null;
    }

    /// <summary>Drops any lock, whoever set it.</summary>
    internal static void ReleaseAll()
    {
        Target = null;
        ByApi = false;
        Anchor.Clear();
    }

    private static void Release(Player p, string message)
    {
        Target = null;
        ByApi = false;
        Anchor.Clear();
        p.Message(MessageHud.MessageType.Center, message);
    }

    private static bool Keep(Player p, out string reason)
    {
        reason = null;
        Character t = Target;
        if (t == null || t.IsDead())
        {
            reason = Lang.T("Lock-on: target dead", "Lock-on: objetivo eliminado");
            return false;
        }
        float maxRange = Plugin.MaxRange.Value * BreakRangeFactor;
        if (!ByApi && (t.transform.position - p.transform.position).sqrMagnitude > maxRange * maxRange)
        {
            reason = Lang.T("Lock-on: target out of range", "Lock-on: objetivo fuera de alcance");
            return false;
        }
        GameCamera cam = GameCamera.instance;
        if (ByApi)
            return true; // The agent decides; only death or unloading ends an API lock.
        if (cam == null || InSight(cam.transform.position, t))
            _lastSeen = Time.time;
        else if (Time.time - _lastSeen > Plugin.LostSightSeconds.Value)
        {
            reason = Lang.T("Lock-on: target lost from sight", "Lock-on: objetivo perdido de vista");
            return false;
        }
        return true;
    }

    private static bool KeepAnchor(Player p, out string reason)
    {
        reason = null;
        if (WeaponProfile.ForEquipped(p)?.Grapple == null)
        {
            reason = Lang.T("Lock-on off", "Lock-on desactivado");
            return false;
        }
        float maxRange = Plugin.MaxRange.Value * BreakRangeFactor;
        if ((Anchor.Point - p.transform.position).sqrMagnitude > maxRange * maxRange)
        {
            reason = Lang.T("Lock-on: point out of range", "Lock-on: punto fuera de alcance");
            return false;
        }
        return true;
    }

    private static Character FindBest(Player p, bool anyWild)
    {
        GameCamera cam = GameCamera.instance;
        if (cam == null)
            return null;

        RefreshAllowed();
        Vector3 origin = cam.transform.position;
        Vector3 forward = cam.transform.forward;
        float minDot = Mathf.Cos(Plugin.LockAngle.Value * Mathf.Deg2Rad);
        float weaponRange = WeaponRange(p);

        Character best = null;
        float bestScore = float.MinValue;
        foreach (Character c in Character.GetAllCharacters())
        {
            if (!(anyWild ? Wild(c, p) : Lockable(c, p)))
                continue;
            float dist = Vector3.Distance(p.transform.position, c.transform.position);
            if (!InLockRange(p, c, weaponRange))
                continue;
            float dot = Vector3.Dot(forward, (c.GetCenterPoint() - origin).normalized);
            if (dot < minDot)
                continue;
            // Prefer what is under the crosshair; distance only breaks near ties.
            float score = dot - 0.1f * dist / Plugin.MaxRange.Value;
            if (score <= bestScore || !InSight(origin, c))
                continue;
            best = c;
            bestScore = score;
        }
        return best;
    }

    private static bool Wild(Character c, Player p) =>
        c != null && c != p && !c.IsDead() && !c.IsPlayer() && !c.IsTamed();

    private static bool Lockable(Character c, Player p) =>
        Wild(c, p) && (_allowed.Contains("*") || _allowed.Contains(Utils.GetPrefabName(c.gameObject)));

    /// <summary>
    /// Lock distance for c: the weapon's reach, cut by fog, darkness and the MaxRange cap.
    /// </summary>
    private static bool InLockRange(Player p, Character c, float weaponRange)
    {
        float range = Visibility.Range(c, Mathf.Min(weaponRange, Plugin.MaxRange.Value));
        return Vector3.Distance(p.transform.position, c.transform.position) <= range;
    }

    /// <summary>Effective range of the ranged weapon in hand, or MeleeRange for anything else.</summary>
    internal static float WeaponRange(Player p)
    {
        WeaponProfile w = WeaponProfile.ForEquipped(p);
        return w != null ? w.EffectiveRange(p, Plugin.MaxSpreadMeters.Value) : Plugin.MeleeRange.Value;
    }

    private static bool InSight(Vector3 from, Character c)
    {
        if (!Visibility.ThroughWeather(from, c, Vector3.Distance(from, c.GetCenterPoint())))
            return false;
        if (_sightMask == 0)
            _sightMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
        return !Physics.Linecast(from, c.GetCenterPoint(), _sightMask, QueryTriggerInteraction.Ignore);
    }

    private static void RefreshAllowed()
    {
        string raw = Plugin.Targets.Value;
        if (raw == _allowedRaw)
            return;
        _allowedRaw = raw;
        _allowed.Clear();
        foreach (string name in (raw ?? "").Split(','))
        {
            string trimmed = name.Trim();
            if (trimmed.Length > 0)
                _allowed.Add(trimmed);
        }
    }
}
