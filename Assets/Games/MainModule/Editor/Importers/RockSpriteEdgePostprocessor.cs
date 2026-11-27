using UnityEditor;
using UnityEngine;

public sealed class RockSpriteEdgePostprocessor : AssetPostprocessor
{
    private const string SpriteDirectory = "Assets/Games/MainModule/Art/Sprites/Environment/";
    private const int ColorBleedWidth = 6;
    private const int InteriorInset = 8;
    private const int EdgeRadius = 20;
    private const int SampleRadius = 28;
    private const int TransparentAlpha = 16;
    private const int SolidAlpha = 246;

    public override uint GetVersion() => 4;

    private void OnPostprocessTexture(Texture2D texture)
    {
        if (assetPath != SpriteDirectory + "石头.png" && assetPath != SpriteDirectory + "长石头.png") return;

        var source = texture.GetPixels32();
        var pixels = (Color32[])source.Clone();
        var width = texture.width;
        var height = texture.height;
        var transparency = BuildTransparencyIntegral(source, width, height);
        var isInteriorColor = new bool[source.Length];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var index = y * width + x;
                isInteriorColor[index] = source[index].a >= SolidAlpha && !HasFringeColor(source[index])
                    && !HasTransparencyNearby(transparency, width, height, x, y, InteriorInset);
            }
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var index = y * width + x;
                var pixel = source[index];
                if (pixel.a == 0) continue;
                var matteEdge = HasTransparencyNearby(transparency, width, height, x, y, ColorBleedWidth);
                var discoloredEdge = HasFringeColor(pixel) && HasTransparencyNearby(transparency, width, height, x, y, EdgeRadius);
                if (!matteEdge && !discoloredEdge) continue;

                var replacement = FindNearbyRockColor(source, isInteriorColor, width, height, x, y);
                pixels[index] = new Color32(replacement.r, replacement.g, replacement.b, pixel.a);
            }
        }
        PadTransparentEdges(pixels, width, height);
        texture.SetPixels32(pixels);
    }

    // These two sandstone sprites have black and saturated RGB remnants around their alpha edges.
    private static bool HasFringeColor(Color32 color)
    {
        var redGreen = color.r - color.g;
        var greenBlue = color.g - color.b;
        return color.r < 126 || redGreen < 3 || redGreen > 55 || greenBlue < 17 || greenBlue > 85;
    }

    private static int[] BuildTransparencyIntegral(Color32[] pixels, int width, int height)
    {
        var stride = width + 1;
        var integral = new int[stride * (height + 1)];
        for (int y = 0; y < height; y++)
        {
            var row = 0;
            for (int x = 0; x < width; x++)
            {
                if (pixels[y * width + x].a < TransparentAlpha) row++;
                integral[(y + 1) * stride + x + 1] = integral[y * stride + x + 1] + row;
            }
        }
        return integral;
    }

    private static bool HasTransparencyNearby(int[] integral, int width, int height, int x, int y, int radius)
    {
        var stride = width + 1;
        var left = Mathf.Max(0, x - radius);
        var right = Mathf.Min(width, x + radius + 1);
        var bottom = Mathf.Max(0, y - radius) * stride;
        var top = Mathf.Min(height, y + radius + 1) * stride;
        return integral[top + right] + integral[bottom + left] > integral[top + left] + integral[bottom + right];
    }

    private static Color32 FindNearbyRockColor(Color32[] pixels, bool[] isInteriorColor, int width, int height, int x, int y)
    {
        var minX = Mathf.Max(0, x - SampleRadius);
        var maxX = Mathf.Min(width - 1, x + SampleRadius);
        var minY = Mathf.Max(0, y - SampleRadius);
        var maxY = Mathf.Min(height - 1, y + SampleRadius);
        var closest = pixels[y * width + x];
        var closestDistance = int.MaxValue;

        for (int sampleY = minY; sampleY <= maxY; sampleY++)
        {
            var offsetY = sampleY - y;
            var distanceY = offsetY * offsetY;
            if (distanceY >= closestDistance) continue;
            for (int sampleX = minX; sampleX <= maxX; sampleX++)
            {
                var sampleIndex = sampleY * width + sampleX;
                if (!isInteriorColor[sampleIndex]) continue;

                var offsetX = sampleX - x;
                var distance = offsetX * offsetX + distanceY;
                if (distance >= closestDistance) continue;
                closest = pixels[sampleIndex];
                closestDistance = distance;
            }
        }

        return closest;
    }

    private static void PadTransparentEdges(Color32[] pixels, int width, int height)
    {
        // Bilinear filtering samples neighboring RGB even when that texel has zero alpha.
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var index = y * width + x;
                if (pixels[index].a != 0) continue;

                Color32 neighbor = default;
                for (int sampleY = Mathf.Max(0, y - 1); sampleY <= Mathf.Min(height - 1, y + 1); sampleY++)
                {
                    for (int sampleX = Mathf.Max(0, x - 1); sampleX <= Mathf.Min(width - 1, x + 1); sampleX++)
                    {
                        var sample = pixels[sampleY * width + sampleX];
                        if (sample.a > neighbor.a && !HasFringeColor(sample)) neighbor = sample;
                    }
                }
                if (neighbor.a != 0) pixels[index] = new Color32(neighbor.r, neighbor.g, neighbor.b, 0);
            }
        }
    }
}
