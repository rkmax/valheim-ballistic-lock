using System;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace BallisticLock;

[BepInPlugin(Guid, Name, Version)]
public class Plugin : BaseUnityPlugin
{
    public const string Guid = "rkmax.ballisticlock";
    public const string Name = "BallisticLock";
    public const string Version = "0.1.0";

    internal static ManualLogSource Log;

    internal static ConfigEntry<KeyCode> ToggleKey;
    internal static ConfigEntry<KeyCode> NextTargetKey;
    internal static ConfigEntry<KeyCode> PrevTargetKey;
    internal static ConfigEntry<string> Targets;
    internal static ConfigEntry<float> MaxRange;
    internal static ConfigEntry<float> LockAngle;
    internal static ConfigEntry<float> SwitchAngle;
    internal static ConfigEntry<float> SwitchRadius;
    internal static ConfigEntry<float> LostSightSeconds;
    internal static ConfigEntry<bool> CameraFollow;
    internal static ConfigEntry<float> CameraSpeed;
    internal static ConfigEntry<float> ResumeDelay;
    internal static ConfigEntry<bool> ShowMarker;
    internal static ConfigEntry<Color> MarkerColor;
    internal static ConfigEntry<float> MarkerSize;
    internal static ConfigEntry<bool> LeadMovingTargets;
    internal static ConfigEntry<bool> DebugLog;

    private void Awake()
    {
        Log = Logger;

        ToggleKey = Config.Bind("Input", "ToggleKey", KeyCode.Z,
            "Locks onto the listed creature closest to the screen centre, or releases the lock.");
        NextTargetKey = Config.Bind("Input", "NextTargetKey", KeyCode.B,
            "While locked, moves the lock to the creature next to the current one on its right (see SwitchRadius).");
        PrevTargetKey = Config.Bind("Input", "PrevTargetKey", KeyCode.None,
            "While locked, moves the lock to the creature next to the current one on its left. None = unbound.");

        Targets = Config.Bind("Lock", "Targets",
            "*",
            "Comma separated prefab names that can be locked, or * for any wild creature. Anything else is ignored. " +
            "Pressing ToggleKey on an unlisted creature shows its prefab name.");
        MaxRange = Config.Bind("Lock", "MaxRange", 60f,
            new ConfigDescription("Farthest lock distance in metres.", new AcceptableValueRange<float>(5f, 150f)));
        LockAngle = Config.Bind("Lock", "LockAngle", 30f,
            new ConfigDescription("How far from the screen centre, in degrees, a creature can be when locking.",
                new AcceptableValueRange<float>(5f, 90f)));
        SwitchAngle = Config.Bind("Lock", "SwitchAngle", 60f,
            new ConfigDescription("How far from the screen centre, in degrees, a creature can be when switching targets.",
                new AcceptableValueRange<float>(10f, 180f)));
        SwitchRadius = Config.Bind("Lock", "SwitchRadius", 15f,
            new ConfigDescription("Switching only moves to creatures within this many metres of the current target, " +
                "picking the closest one on that side.", new AcceptableValueRange<float>(2f, 60f)));
        LostSightSeconds = Config.Bind("Lock", "LostSightSeconds", 3f,
            new ConfigDescription("The lock is released after the target stays behind cover this long.",
                new AcceptableValueRange<float>(0.5f, 30f)));

        CameraFollow = Config.Bind("Camera", "CameraFollow", true,
            "The camera turns toward the target while locked. Moving the mouse takes the camera back.");
        CameraSpeed = Config.Bind("Camera", "CameraSpeed", 10f,
            new ConfigDescription("How fast the camera turns toward the target.", new AcceptableValueRange<float>(1f, 50f)));

        ShowMarker = Config.Bind("Marker", "ShowMarker", true,
            "Shows a marker above the locked creature.");
        MarkerColor = Config.Bind("Marker", "MarkerColor", new Color(1f, 0.45f, 0.1f, 0.95f),
            "Colour of the marker.");
        MarkerSize = Config.Bind("Marker", "MarkerSize", 22f,
            new ConfigDescription("Size of the marker in pixels at 1080p; follows the game's GUI scale.", new AcceptableValueRange<float>(8f, 80f)));

        ResumeDelay = Config.Bind("Camera", "ResumeDelay", 1.5f,
            new ConfigDescription("Seconds without mouse movement before the camera and the ballistic aim " +
                "go back to the target. While you steer by hand, shots go where you aim.",
                new AcceptableValueRange<float>(0.2f, 10f)));

        LeadMovingTargets = Config.Bind("Aim", "LeadMovingTargets", true,
            "Aim where a moving target will be when the shot arrives.");
        DebugLog = Config.Bind("Debug", "DebugLog", false,
            "Logs every aimed shot: speed, gravity, drag, draw, elevation and flight time.");

        _instance = this;
        _configWrite = File.Exists(Config.ConfigFilePath) ? File.GetLastWriteTimeUtc(Config.ConfigFilePath) : default;
        new Harmony(Guid).PatchAll();
    }

    private static Plugin _instance;
    private static DateTime _configWrite;

    /// <summary>Picks up edits made to the .cfg while the game runs.</summary>
    internal static void ReloadIfEdited()
    {
        string path = _instance.Config.ConfigFilePath;
        DateTime write = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;
        if (write == _configWrite)
            return;
        _configWrite = write;
        _instance.Config.Reload();
        Log.LogInfo("Config reloaded");
    }

    private void Update()
    {
        TargetLock.Tick(Player.m_localPlayer);
    }
}
