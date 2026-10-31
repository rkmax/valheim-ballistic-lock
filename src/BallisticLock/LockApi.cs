using System.Globalization;
using System.Text;

namespace BallisticLock;

/// <summary>
///     Public API for other mods. Uses only BCL types so a caller can bind it by reflection
///     without referencing this assembly. Call it on the Unity main thread. An API lock stays until
///     <see cref="Release" />, until the target dies or unloads, or until the player presses the lock key.
/// </summary>
public static class LockApi
{
    /// <summary>
    ///     Locks the creature whose ZDOID is (<paramref name="userId" />, <paramref name="id" />), as if the
    ///     player held the lock key. Returns null on success, else the reason it was refused.
    /// </summary>
    public static string Lock(long userId, uint id)
    {
        Player p = Player.m_localPlayer;
        if (p == null || ZDOMan.instance == null || ZNetScene.instance == null) return "not_in_game";
        if (p.IsDead()) return "player is dead";
        ZDO zdo = ZDOMan.instance.GetZDO(new ZDOID(userId, id));
        Character c = zdo != null ? ZNetScene.instance.FindInstance(zdo)?.GetComponent<Character>() : null;
        if (c == null) return "no creature with that id loaded";
        return TargetLock.SetByApi(p, c);
    }

    /// <summary>Drops the current lock, whoever set it.</summary>
    public static void Release() => TargetLock.ReleaseAll();

    /// <summary>
    ///     JSON: {"locked","byApi","target":{"id","prefab","name","x","y","z","distance"}|null,
    ///     "inRange","blocked","weakSpot"}. inRange and blocked refer to the shot in hand and are null
    ///     without a lock or without a usable weapon and ammo.
    /// </summary>
    public static string State()
    {
        Player p = Player.m_localPlayer;
        Character c = TargetLock.Target;
        var sb = new StringBuilder("{\"locked\":");
        sb.Append(TargetLock.Locked ? "true" : "false").Append(",\"byApi\":").Append(TargetLock.ByApi ? "true" : "false");
        if (p == null || c == null)
            return sb.Append(",\"target\":null,\"inRange\":null,\"blocked\":null,\"weakSpot\":null}").ToString();

        ZDOID zid = c.GetZDOID();
        var pos = c.transform.position;
        sb.Append(",\"target\":{\"id\":\"").Append(zid.UserID.ToString(CultureInfo.InvariantCulture)).Append(':')
            .Append(zid.ID.ToString(CultureInfo.InvariantCulture)).Append("\",\"prefab\":")
            .Append(Quote(Utils.GetPrefabName(c.gameObject))).Append(",\"name\":")
            .Append(Quote(Localization.instance.Localize(c.m_name)))
            .Append(",\"x\":").Append(Num(pos.x)).Append(",\"y\":").Append(Num(pos.y)).Append(",\"z\":").Append(Num(pos.z))
            .Append(",\"distance\":").Append(Num(UnityEngine.Vector3.Distance(p.transform.position, pos))).Append('}');

        ShotInfo.Update(p, c);
        ShotInfo.State s = ShotInfo.Status;
        bool known = s != ShotInfo.State.None && s != ShotInfo.State.NoAmmo;
        sb.Append(",\"inRange\":").Append(!known ? "null" : s == ShotInfo.State.OutOfRange ? "false" : "true")
            .Append(",\"blocked\":").Append(!known ? "null" : s == ShotInfo.State.Blocked ? "true" : "false")
            .Append(",\"weakSpot\":").Append(known && ShotInfo.Spot != null ? Quote(ShotInfo.Spot) : "null").Append('}');
        return sb.ToString();
    }

    private static string Num(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Quote(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
}
