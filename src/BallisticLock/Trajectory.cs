using System.Collections.Generic;
using UnityEngine;

namespace BallisticLock;

/// <summary>
/// Draws the flight path of the shot in hand while aiming: always without a lock (the game aims along
/// the look direction), and with a lock only when the path is blocked (red up to where it hits) or the
/// weapon is a bomb (with a ring as wide as the blast where it lands).
/// </summary>
internal static class Trajectory
{
    private const float MaxDistance = 150f;
    private const float PathSpacing = 1f;
    private const float RingLift = 0.05f;
    private const int RingPoints = 48;

    private static readonly Color Free = new(1f, 1f, 1f, 0.55f);
    private static readonly Color Blocked = new(1f, 0.3f, 0.25f, 0.8f);

    private static readonly List<(float X, float Y)> _path = new();
    private static readonly List<Vector3> _points = new();
    private static readonly RaycastHit[] _hits = new RaycastHit[16];
    private static int _mask;
    private static GameObject _root;
    private static LineRenderer _line, _ring;
    private static bool _failed;
    private static Transform _joint;
    private static string _jointName;
    private static Player _jointOwner;

    private static int Mask => _mask != 0 ? _mask : _mask = LayerMask.GetMask("Default", "static_solid",
        "Default_small", "piece", "terrain", "vehicle", "character", "character_net", "character_ghost",
        "hitbox", "character_noenv");

    internal static void Tick(Player p)
    {
        if (!Plugin.ShowTrajectory.Value || p == null || p.IsDead() || Hud.IsUserHidden() || !Aiming(p, out WeaponProfile w))
        {
            Hide();
            return;
        }

        Vector3 origin = SpawnPoint(p, w.Attack);
        bool isBomb = w.Attack.m_consumeItem;
        float speed = w.SpeedAt(w.BowDraw ? p.GetAttackDrawPercentage() : 1f);
        Character target = TargetLock.Target;
        Vector3 across;
        float elevation;
        bool locked = target != null && !CameraFollow.Manual;
        if (locked)
        {
            AimPlan.Shot shot = AimPlan.Make(p, target, w, speed, origin);
            if (!shot.Reachable || !shot.Blocked && !isBomb)
            {
                Hide(); // The reticle already says it all.
                return;
            }
            across = new Vector3(shot.Delta.x, 0f, shot.Delta.z).normalized;
            elevation = shot.Elevation;
        }
        else
        {
            // As Attack.FireProjectileBurst: the look direction, tilted by the weapon's launch angle.
            Vector3 aim = p.m_eye.forward;
            if (w.Attack.m_launchAngle != 0f)
                aim = Quaternion.AngleAxis(w.Attack.m_launchAngle, Vector3.Cross(Vector3.up, aim)) * aim;
            across = new Vector3(aim.x, 0f, aim.z).normalized;
            elevation = Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        Reach.Path(speed, elevation, w.Gravity, w.Drag, WeaponProfile.Dt, w.Steps, MaxDistance, PathSpacing, _path);
        bool hit = Trace(p, origin, across, out RaycastHit hitInfo);
        if (_points.Count < 2 || !Ensure())
        {
            Hide();
            return;
        }

        Color color = locked ? Blocked : Free;
        _line.startColor = color;
        _line.endColor = new Color(color.r, color.g, color.b, color.a * 0.4f);
        _line.positionCount = _points.Count;
        for (int i = 0; i < _points.Count; i++)
            _line.SetPosition(i, _points[i]);
        _line.enabled = true;

        if (hit && isBomb && w.ImpactRadius > 0f)
            Ring(hitInfo.point, hitInfo.normal, w.ImpactRadius, color);
        else
            _ring.enabled = false;
    }

    /// <summary>A bow being drawn, a loaded crossbow, or bombs in hand.</summary>
    private static bool Aiming(Player p, out WeaponProfile w)
    {
        w = WeaponProfile.ForEquipped(p);
        if (w == null || p.IsAttached())
            return false;
        if (w.Attack.m_consumeItem)
            return true;
        if (w.BowDraw)
            return p.IsDrawingBow();
        return w.Attack.m_requiresReload && p.IsWeaponLoaded();
    }

    /// <summary>Where the game spawns the shot (Attack.GetProjectileSpawnPoint), facing the look direction.</summary>
    private static Vector3 SpawnPoint(Player p, Attack atk)
    {
        Quaternion body = p.GetLookYaw(); // Attack.Start turns the body there for projectile attacks.
        Vector3 joint = Joint(p, atk.m_attackOriginJoint)?.position ?? p.transform.position;
        return joint + Vector3.up * atk.m_attackHeight + body * Vector3.forward * atk.m_attackRange
            + body * Vector3.right * atk.m_attackOffset;
    }

    private static Transform Joint(Player p, string name)
    {
        if (string.IsNullOrEmpty(name))
            return null;
        if (_jointOwner != p || _jointName != name || _joint == null)
        {
            _jointOwner = p;
            _jointName = name;
            GameObject visual = p.GetVisual();
            _joint = visual != null ? Utils.FindChild(visual.transform, name) : null;
        }
        return _joint;
    }

    /// <summary>Turns _path into world points, stopping at the first thing the shot would hit.</summary>
    private static bool Trace(Player p, Vector3 origin, Vector3 across, out RaycastHit hitInfo)
    {
        hitInfo = default;
        _points.Clear();
        _points.Add(origin);
        Vector3 prev = origin;
        for (int i = 1; i < _path.Count; i++)
        {
            Vector3 next = origin + across * _path[i].X + Vector3.up * _path[i].Y;
            if (Cast(p, prev, next, out hitInfo))
            {
                _points.Add(hitInfo.point);
                return true;
            }
            _points.Add(next);
            prev = next;
        }
        return false;
    }

    private static bool Cast(Player p, Vector3 a, Vector3 b, out RaycastHit hit)
    {
        hit = default;
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.0001f)
            return false;
        int n = Physics.RaycastNonAlloc(a, d / len, _hits, len, Mask, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = _hits[i];
            if (h.distance >= best || h.collider == null || h.collider.transform.root == p.transform)
                continue; // Never stop on the shooter.
            best = h.distance;
            hit = h;
            found = true;
        }
        return found;
    }

    /// <summary>A ring lying on the surface hit, as wide as the blast.</summary>
    private static void Ring(Vector3 at, Vector3 normal, float radius, Color color)
    {
        Vector3 u = Vector3.Cross(normal, Mathf.Abs(normal.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
        Vector3 v = Vector3.Cross(normal, u);
        Vector3 centre = at + normal * RingLift;
        _ring.positionCount = RingPoints;
        for (int i = 0; i < RingPoints; i++)
        {
            float a = i * Mathf.PI * 2f / RingPoints;
            _ring.SetPosition(i, centre + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * radius);
        }
        _ring.startColor = _ring.endColor = color;
        _ring.enabled = true;
    }

    private static void Hide()
    {
        if (_line != null)
            _line.enabled = false;
        if (_ring != null)
            _ring.enabled = false;
    }

    private static bool Ensure()
    {
        if (_line != null && _ring != null)
            return true;
        if (_failed)
            return false;
        Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
        if (shader == null)
        {
            _failed = true;
            Plugin.Log.LogWarning("No line shader found; the trajectory is off.");
            return false;
        }
        var mat = new Material(shader);
        _root = new GameObject("BallisticLock_Trajectory");
        Object.DontDestroyOnLoad(_root);
        _line = NewLine("Path", mat, false, 0.04f);
        _ring = NewLine("Blast", mat, true, 0.06f);
        return true;
    }

    private static LineRenderer NewLine(string name, Material mat, bool loop, float width)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_root.transform, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = mat;
        line.useWorldSpace = true;
        line.loop = loop;
        line.startWidth = width;
        line.endWidth = loop ? width : width * 0.6f;
        line.numCapVertices = 2;
        line.numCornerVertices = 2;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return line;
    }
}
