using System;

namespace BallisticLock;

/// <summary>
/// Rasterises the lock reticle: a ring, four rounded bars laid over it, and a centre dot. Shapes are
/// white so the marker colour tints them; each layer has a dark outline, so the bars stand out over
/// the ring and everything stays readable on any background.
/// Returns RGBA bytes, rows bottom to top as Texture2D.SetPixels32 expects.
/// </summary>
public static class Reticle
{
    // Layout on a 100-unit canvas centred at 0. Strokes are bolder than the reference art so the ring
    // still reads as a ring, with an outline on both edges, at the 20-30 px the marker is drawn at.
    private const float RingRadius = 32f, RingHalfWidth = 6f;
    private const float BarCentre = 32f, BarHalfLength = 12f, BarHalfWidth = 6f;
    private const float DotRadius = 7f;
    private const float Outline = 4f;
    private const float Dark = 0.1f;

    public static byte[] Draw(int size)
    {
        var px = new byte[size * size * 4];
        float s = size / 100f;
        float c = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f - c) / s, v = (y + 0.5f - c) / s;
                float r = (float)Math.Sqrt(u * u + v * v);

                float shade = 0f, alpha = 0f;
                Over(ref shade, ref alpha, Math.Abs(r - RingRadius) - RingHalfWidth, s);
                Over(ref shade, ref alpha, Bars(u, v), s);
                Over(ref shade, ref alpha, r - DotRadius, s);

                int i = (y * size + x) * 4;
                byte g = (byte)(255f * (alpha > 0f ? shade / alpha : 0f));
                px[i] = px[i + 1] = px[i + 2] = g;
                px[i + 3] = (byte)(255f * alpha);
            }
        }
        return px;
    }

    /// <summary>Composites one layer (white fill, dark outline) over the premultiplied shade/alpha.</summary>
    private static void Over(ref float shade, ref float alpha, float dist, float s)
    {
        float aa = 1f / s; // One pixel, in canvas units.
        float fill = Clamp01(0.5f - dist / aa);
        float cover = Clamp01(0.5f - (dist - Outline) / aa);
        float layerShade = fill + Dark * (cover - fill); // Premultiplied by cover.
        shade = layerShade + shade * (1f - cover);
        alpha = cover + alpha * (1f - cover);
    }

    private static float Bars(float u, float v) => Math.Min(
        Math.Min(Box(u, v - BarCentre, BarHalfWidth, BarHalfLength), Box(u, v + BarCentre, BarHalfWidth, BarHalfLength)),
        Math.Min(Box(u - BarCentre, v, BarHalfLength, BarHalfWidth), Box(u + BarCentre, v, BarHalfLength, BarHalfWidth)));

    /// <summary>Signed distance to a rectangle with fully rounded short ends.</summary>
    private static float Box(float u, float v, float halfW, float halfH)
    {
        float round = Math.Min(halfW, halfH);
        float qx = Math.Abs(u) - (halfW - round), qy = Math.Abs(v) - (halfH - round);
        float ox = Math.Max(qx, 0f), oy = Math.Max(qy, 0f);
        return (float)Math.Sqrt(ox * ox + oy * oy) + Math.Min(Math.Max(qx, qy), 0f) - round;
    }

    private static float Clamp01(float f) => f < 0f ? 0f : f > 1f ? 1f : f;
}
