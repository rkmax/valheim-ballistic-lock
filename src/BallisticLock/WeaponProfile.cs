using System.Collections.Generic;
using UnityEngine;

namespace BallisticLock;

/// <summary>
/// Launch speed, projectile physics and spread of a projectile attack, built the way
/// Attack.FireProjectileBurst fires it (weapon values plus ammo values, ammo projectile and draw curve).
/// </summary>
internal sealed class WeaponProfile
{
    private const int MaxSteps = 1000;

    private static readonly Dictionary<GameObject, Projectile> _projectiles = new();
    private static WeaponProfile _equipped;
    private static ItemDrop.ItemData _equippedWeapon, _equippedAmmo;

    public Attack Attack { get; private set; }
    public ItemDrop.ItemData Weapon { get; private set; }
    public ItemDrop.ItemData Ammo { get; private set; }
    public float Gravity { get; private set; }
    public float Drag { get; private set; }
    public int Steps { get; private set; }
    /// <summary>Blast radius of the projectile (bombs); 0 for a plain hit.</summary>
    public float ImpactRadius { get; private set; }
    public Projectile Projectile { get; private set; }
    /// <summary>The rope point the projectile spawns where it lands (grappling hook); null for any other weapon.</summary>
    public GrapplingPoint Grapple { get; private set; }
    public bool BowDraw => Attack.m_bowDraw;

    private float _vel, _velMin, _acc, _accMin;
    private AnimationCurve _curve;
    private float _levelRange = -1f;

    public static float Dt => Time.fixedDeltaTime;

    public float SpeedAt(float draw)
    {
        if (Attack.m_bowDraw)
            return Mathf.Lerp(_velMin, _vel, _curve.Evaluate(draw));
        // The game rolls Random.Range(min, max) for random-velocity throws; aim for the middle.
        return Attack.m_randomVelocity ? (_velMin + _vel) * 0.5f : _vel;
    }

    /// <summary>Random ± degrees the game adds to each shot, as in FireProjectileBurst.</summary>
    public float AccuracyAt(float draw, Humanoid shooter)
    {
        if (Attack.m_bowDraw)
            return Mathf.Lerp(_accMin, _acc, Mathf.Pow(draw, 0.5f));
        if (Attack.m_skillAccuracy && shooter != null)
            return Mathf.Lerp(_accMin, _acc, shooter.GetSkillFactor(Weapon.m_shared.m_skillType));
        return _acc;
    }

    /// <summary>Farthest level-ground distance at full draw.</summary>
    public float LevelRange
    {
        get
        {
            if (_levelRange < 0f)
                _levelRange = Reach.MaxLevelRange(SpeedAt(1f), Gravity, Drag, Dt, Steps);
            return _levelRange;
        }
    }

    /// <summary>
    /// Distance up to which a full-draw shot lands and its spread stays within maxSpread metres,
    /// plus the blast radius for area weapons, which still hit when they land a little off.
    /// Weapons that fire a volley or a stream (Dundr, Staff of Frost) cover their spread with many
    /// projectiles, so only where they land limits them.
    /// </summary>
    public float EffectiveRange(Humanoid shooter, float maxSpread) => Attack.m_projectiles > 1 || Attack.m_projectileBursts > 1
        ? LevelRange
        : Mathf.Min(LevelRange, Reach.SpreadLimit(AccuracyAt(1f, shooter), maxSpread + ImpactRadius));

    public static WeaponProfile Build(Attack atk, ItemDrop.ItemData weapon, ItemDrop.ItemData ammo)
    {
        if (atk == null || weapon == null || atk.m_attackType != Attack.AttackType.Projectile)
            return null;

        var p = new WeaponProfile
        {
            Attack = atk,
            Weapon = weapon,
            _vel = atk.m_projectileVel,
            _velMin = atk.m_projectileVelMin,
            _acc = atk.m_projectileAccuracy,
            _accMin = atk.m_projectileAccuracyMin,
            _curve = atk.m_drawVelocityCurve,
        };
        GameObject prefab = atk.m_attackProjectile;
        if (ammo != null && ammo.m_shared.m_attack.m_attackProjectile != null)
        {
            Attack a = ammo.m_shared.m_attack;
            p.Ammo = ammo;
            prefab = a.m_attackProjectile;
            p._vel += a.m_projectileVel;
            p._velMin += a.m_projectileVelMin;
            p._acc += a.m_projectileAccuracy;
            p._accMin += a.m_projectileAccuracyMin;
            p._curve = a.m_drawVelocityCurve;
        }
        if (prefab == null)
            return null;
        if (!_projectiles.TryGetValue(prefab, out Projectile proj))
        {
            proj = prefab.GetComponent<Projectile>();
            _projectiles[prefab] = proj;
        }
        if (proj == null || p.SpeedAt(1f) <= 0.1f)
            return null;

        p.Projectile = proj;
        p.Grapple = proj.m_spawnOnHit != null ? proj.m_spawnOnHit.GetComponent<GrapplingPoint>() : null;
        p.Gravity = proj.m_gravity;
        p.Drag = proj.m_drag;
        p.ImpactRadius = BlastRadius(proj);
        p.Steps = proj.m_ttl > 0f ? Mathf.Min(Mathf.CeilToInt(proj.m_ttl / Dt), MaxSteps) : MaxSteps;
        return p;
    }

    private static float BlastRadius(Projectile proj)
    {
        float r = Mathf.Max(proj.m_aoe, AoeRadius(proj.m_spawnOnHit));
        if (proj.m_randomSpawnOnHit != null)
            foreach (GameObject go in proj.m_randomSpawnOnHit)
                r = Mathf.Max(r, AoeRadius(go));
        return r;
    }

    private static float AoeRadius(GameObject go)
    {
        if (go == null)
            return 0f;
        float r = 0f;
        foreach (Aoe aoe in go.GetComponentsInChildren<Aoe>(true))
        {
            if (aoe.m_useCollider != null)
            {
                Vector3 size = Vector3.Scale(aoe.m_useCollider.size, aoe.m_useCollider.transform.lossyScale);
                r = Mathf.Max(r, Mathf.Max(size.x, size.z) * 0.5f);
            }
            else
                r = Mathf.Max(r, aoe.m_radius);
        }
        return r;
    }

    /// <summary>Profile of the projectile attack of what the player holds, or null for anything else.</summary>
    public static WeaponProfile ForEquipped(Player player)
    {
        ItemDrop.ItemData weapon = player.GetCurrentWeapon();
        ItemDrop.ItemData ammo = weapon != null ? FindAmmo(player, weapon) : null;
        if (weapon != _equippedWeapon || ammo != _equippedAmmo)
        {
            _equippedWeapon = weapon;
            _equippedAmmo = ammo;
            _equipped = weapon != null ? Build(ProjectileAttack(weapon), weapon, ammo) : null;
        }
        return _equipped;
    }

    /// <summary>
    /// Name of the ammo the held weapon needs and the player has none of (bows and crossbows take their
    /// projectile from the ammo), lowercased; null when nothing is missing.
    /// </summary>
    public static string MissingAmmo(Player player)
    {
        ItemDrop.ItemData weapon = player.GetCurrentWeapon();
        if (weapon == null || ProjectileAttack(weapon) == null || string.IsNullOrEmpty(weapon.m_shared.m_ammoType))
            return null;
        if (FindAmmo(player, weapon) != null)
            return null;
        string type = weapon.m_shared.m_ammoType;
        if (type.Contains("arrow"))
            return Lang.T("arrows", "flechas");
        if (type.Contains("bolt"))
            return Lang.T("bolts", "virotes");
        return Localization.instance.Localize(type).ToLowerInvariant();
    }

    /// <summary>The attack that fires a projectile: primary for bows and bombs, secondary for spears.</summary>
    private static Attack ProjectileAttack(ItemDrop.ItemData item)
    {
        ItemDrop.ItemData.SharedData s = item.m_shared;
        if (s.m_skillType == Skills.SkillType.Fishing)
            return null;
        if (s.m_attack != null && s.m_attack.m_attackType == Attack.AttackType.Projectile)
            return s.m_attack;
        if (s.m_secondaryAttack != null && s.m_secondaryAttack.m_attackType == Attack.AttackType.Projectile)
            return s.m_secondaryAttack;
        return null;
    }

    /// <summary>The ammo the next shot will use: the equipped ammo if it fits, else the first that does.</summary>
    private static ItemDrop.ItemData FindAmmo(Humanoid h, ItemDrop.ItemData weapon)
    {
        string type = weapon.m_shared.m_ammoType;
        if (string.IsNullOrEmpty(type))
            return null;
        Inventory inv = h.GetInventory();
        ItemDrop.ItemData ammo = h.GetAmmoItem();
        if (ammo != null && (!inv.ContainsItem(ammo) || ammo.m_shared.m_ammoType != type))
            ammo = null;
        return ammo ?? inv.GetAmmoItem(type);
    }
}
