using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BallisticLock;

/// <summary>
/// A downward chevron above the locked creature. It lives on the enemy HUD canvas and is placed
/// in EnemyHud.LateUpdate, the same pass that places the health bars, so both move together.
/// </summary>
[HarmonyPatch(typeof(EnemyHud), "LateUpdate")]
internal static class TargetMarker
{
    private const int TextureSize = 64;
    private const float LiftPixels = 48f; // Above the top point when the creature has no HUD showing.
    private const float GapPixels = 6f;   // Space between the creature's HUD and the marker.

    private static readonly System.Reflection.FieldInfo HudsField = AccessTools.Field(typeof(EnemyHud), "m_huds");
    private static readonly AccessTools.FieldRef<object, GameObject> HudGui =
        AccessTools.FieldRefAccess<GameObject>(AccessTools.Inner(typeof(EnemyHud), "HudData"), "m_gui");
    private static readonly List<RectTransform> _rects = new();
    private static readonly Vector3[] _corners = new Vector3[4];

    private static RectTransform _rect;
    private static Image _image;

    private static void Postfix(EnemyHud __instance)
    {
        Character target = TargetLock.Target;
        Camera cam = Utils.GetMainCamera();
        if (!Plugin.ShowMarker.Value || target == null || cam == null || Hud.IsUserHidden()
            || !Ensure(__instance))
        {
            Hide();
            return;
        }

        Vector3 screen = cam.WorldToScreenPointScaled(target.GetTopPoint());
        if (screen.z <= 0f)
        {
            Hide();
            return;
        }

        // The HUD canvas is already scaled by the game (GuiScaler); sizes are in canvas units and
        // screen-space offsets are converted with the same factor.
        float scale = _rect.lossyScale.y;
        _rect.sizeDelta = new Vector2(Plugin.MarkerSize.Value, Plugin.MarkerSize.Value);
        float size = Plugin.MarkerSize.Value * scale;
        float bottom = HudTop(__instance, target, out float hudTop) ? hudTop + GapPixels * scale : screen.y + LiftPixels * scale;
        _rect.position = new Vector3(screen.x, bottom + size * 0.5f, 0f);
        _image.color = Plugin.MarkerColor.Value;
        if (!_rect.gameObject.activeSelf)
            _rect.gameObject.SetActive(true);
    }

    /// <summary>
    /// Screen y of the top edge of the creature's own HUD (name, stars, alert icon), when it is showing
    /// above the creature. Boss bars sit at the top of the screen instead, so they do not count.
    /// </summary>
    private static bool HudTop(EnemyHud hud, Character target, out float top)
    {
        top = float.MinValue;
        if (target.IsBoss() || HudsField?.GetValue(hud) is not IDictionary huds)
            return false;
        object data = huds[target];
        GameObject gui = data != null ? HudGui(data) : null;
        if (gui == null || !gui.activeInHierarchy)
            return false;

        gui.GetComponentsInChildren(false, _rects);
        foreach (RectTransform r in _rects)
        {
            if (r.rect.height <= 0f)
                continue;
            r.GetWorldCorners(_corners);
            top = Mathf.Max(top, _corners[1].y);
        }
        _rects.Clear();
        return top > float.MinValue;
    }

    private static void Hide()
    {
        if (_rect != null && _rect.gameObject.activeSelf)
            _rect.gameObject.SetActive(false);
    }

    private static bool Ensure(EnemyHud hud)
    {
        if (_rect != null)
            return true;
        if (hud.m_hudRoot == null)
            return false;

        var go = new GameObject("BallisticLock_Marker", typeof(RectTransform), typeof(Image));
        _rect = (RectTransform)go.transform;
        _rect.SetParent(hud.m_hudRoot.transform, false);
        _rect.SetAsLastSibling();
        _image = go.GetComponent<Image>();
        _image.raycastTarget = false;
        _image.sprite = Chevron();
        go.SetActive(false);
        return true;
    }

    /// <summary>White downward triangle with a dark rim, tinted by Image.color.</summary>
    private static Sprite Chevron()
    {
        var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            name = "BallisticLock_Chevron",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };
        var pixels = new Color32[TextureSize * TextureSize];
        const float rim = 5f;
        float half = TextureSize * 0.5f;
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                // Triangle with its apex at the bottom centre: |x - half| <= y / 2 (y up from the apex).
                float py = y + 0.5f, px = Mathf.Abs(x + 0.5f - half);
                float inside = Mathf.Min(py * 0.5f - px, TextureSize - py) * 0.894f; // distance to the edges
                byte a = (byte)(Mathf.Clamp01(inside + 0.5f) * 255f);
                byte v = inside > rim ? (byte)255 : (byte)40;
                pixels[y * TextureSize + x] = new Color32(v, v, v, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, TextureSize, TextureSize), new Vector2(0.5f, 0.5f));
    }
}
