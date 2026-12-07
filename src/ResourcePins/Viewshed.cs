using System;
using System.Collections.Generic;

namespace ResourcePins;

/// <summary>
/// Which map pixels an eye can see over a height map, ignoring trees and buildings. Rays leave the eye's pixel across the
/// horizontal field of view, one pixel per step, and a pixel is seen when the slope from the eye to it is at least the
/// steepest slope met before it on the same ray: a hill hides the lower ground behind it, its near slope stays visible.
///
/// Heights are row-major (index = y * size + x) and pixel (x, y) is centred on world
/// x = (x - size / 2) * pixelSize, z = (y - size / 2) * pixelSize, as Minimap.WorldToPixel.
/// </summary>
public static class Viewshed
{
    /// <summary>
    /// Adds to <paramref name="seen"/> the index of every pixel visible from the eye, some more than once.
    /// <paramref name="yawDegrees"/> is the view direction as Unity's eulerAngles.y: 0 looks to +z, 90 to +x.
    /// Ground below <paramref name="floor"/> (the water level) counts as the floor.
    /// </summary>
    public static void Compute(float[] heights, int size, float pixelSize, float eyeX, float eyeZ, float eyeY,
        float yawDegrees, float fovDegrees, float range, float floor, List<int> seen)
    {
        float cx = eyeX / pixelSize + size / 2;
        float cy = eyeZ / pixelSize + size / 2;
        int ox = Round(cx), oy = Round(cy);
        if (ox < 0 || oy < 0 || ox >= size || oy >= size)
            return;
        seen.Add(oy * size + ox);

        int steps = (int)Math.Ceiling(range / pixelSize);
        double fov = Math.Min(fovDegrees, 360f) * Math.PI / 180;
        // Neighbouring rays end at most one pixel apart at full range.
        int rays = Math.Max(2, (int)Math.Ceiling(fov * steps) + 1);
        double first = yawDegrees * Math.PI / 180 - fov / 2;
        for (int r = 0; r < rays; r++)
        {
            double angle = first + fov * r / (rays - 1);
            float dx = (float)Math.Sin(angle), dy = (float)Math.Cos(angle);
            float steepest = float.NegativeInfinity;
            for (int t = 1; t <= steps; t++)
            {
                int x = Round(cx + dx * t), y = Round(cy + dy * t);
                if (x < 0 || y < 0 || x >= size || y >= size)
                    break;
                int i = y * size + x;
                float slope = (Math.Max(heights[i], floor) - eyeY) / (t * pixelSize);
                if (slope < steepest)
                    continue;
                steepest = slope;
                seen.Add(i);
            }
        }
    }

    private static int Round(float v) => (int)Math.Floor(v + 0.5f);
}
