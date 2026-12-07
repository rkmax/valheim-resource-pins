using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ResourcePins;

/// <summary>
/// Replaces the game's 100 m exploring circle. Ground you walk on is explored (the map's own layer, with biome names);
/// ground the camera sees, up to where the fog hides it, gets the faint "explored by others" layer, behind hills excepted
/// (<see cref="Viewshed"/>). With Vision off, or in a world without a map, the game explores as usual.
/// </summary>
internal static class MapVision
{
    internal static readonly AccessTools.FieldRef<Minimap, BitArray> Explored = AccessTools.FieldRefAccess<Minimap, BitArray>("m_explored");
    internal static readonly AccessTools.FieldRef<Minimap, BitArray> ExploredOthers = AccessTools.FieldRefAccess<Minimap, BitArray>("m_exploredOthers");
    internal static readonly AccessTools.FieldRef<Minimap, Texture2D> FogTexture = AccessTools.FieldRefAccess<Minimap, Texture2D>("m_fogTexture");
    private static readonly AccessTools.FieldRef<Minimap, Texture2D> HeightTexture = AccessTools.FieldRefAccess<Minimap, Texture2D>("m_heightTexture");
    private static readonly AccessTools.FieldRef<GameCamera, bool> FreeFly = AccessTools.FieldRefAccess<GameCamera, bool>("m_freeFly");

    /// <summary>Minimap.Explore(int, int): sets the own layer, false when it already was.</summary>
    internal static readonly Func<Minimap, int, int, bool> Explore = AccessTools.MethodDelegate<Func<Minimap, int, int, bool>>(
        AccessTools.Method(typeof(Minimap), "Explore", new[] { typeof(int), typeof(int) }));

    /// <summary>Minimap.ExploreOthers(int, int): sets the "explored by others" layer, false when it already was.</summary>
    internal static readonly Func<Minimap, int, int, bool> ExploreOthers = AccessTools.MethodDelegate<Func<Minimap, int, int, bool>>(
        AccessTools.Method(typeof(Minimap), "ExploreOthers", new[] { typeof(int), typeof(int) }));

    private static readonly Func<Minimap, Vector3, Vector3> ScreenToWorldPoint = AccessTools.MethodDelegate<Func<Minimap, Vector3, Vector3>>(
        AccessTools.Method(typeof(Minimap), "ScreenToWorldPoint"));

    private static readonly List<int> _seen = new();
    private static Minimap _heightsOf;
    private static float[] _heights;
    private static float _nextLook;
    private static bool _fogLogged;

    /// <summary>Runs every frame, also while dead; with Vision on it takes the place of the game's exploring.</summary>
    [HarmonyPatch(typeof(Minimap), "UpdateExplore")]
    private static class UpdateExplore
    {
        private static bool Prefix(Minimap __instance, Player player)
        {
            if (!Plugin.Vision.Value || Game.m_noMap || player == null)
                return true;
            float[] heights = Heights(__instance);
            if (heights == null)
                return true;
            try
            {
                bool changed = Walk(__instance, player);
                if (Time.time >= _nextLook)
                {
                    _nextLook = Time.time + Plugin.VisionInterval.Value;
                    changed |= Look(__instance, player, heights);
                }
                if (changed)
                    FogTexture(__instance).Apply();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Map vision failed, the game explores as usual for this session: {e}");
                _heights = null;
                return true;
            }
            return false;
        }
    }

    /// <summary>The large map names the biome under the cursor only where it is explored by walking, not where it was only seen.</summary>
    [HarmonyPatch(typeof(Minimap), "UpdateBiome")]
    private static class UpdateBiome
    {
        private static void Postfix(Minimap __instance)
        {
            if (!Plugin.Vision.Value || __instance.m_mode != Minimap.MapMode.Large || string.IsNullOrEmpty(__instance.m_biomeNameLarge.text))
                return;
            Vector3 pointer = ZInput.IsMouseActive() || ZInput.IsTouchPressedDown()
                ? ZInput.pointerPosition
                : new Vector3(Screen.width / 2, Screen.height / 2);
            Vector3 world = ScreenToWorldPoint(__instance, pointer);
            if (!Pixel(__instance, world, out int x, out int y) || !Explored(__instance)[y * __instance.m_textureSize + x])
                __instance.m_biomeNameLarge.text = "";
        }
    }

    /// <summary>On the ground, off ships and out of the water: the pixels under the player get the own layer.</summary>
    private static bool Walk(Minimap minimap, Player player)
    {
        if (player.IsDead() || player.IsTeleporting() || !player.IsOnGround() || player.IsSwimming() ||
            player.GetControlledShip() != null || player.GetStandingOnShip() != null || player.IsAttachedToShip())
            return false;
        if (!Pixel(minimap, player.transform.position, out int px, out int py))
            return false;
        int r = Plugin.WalkedRadius.Value, size = minimap.m_textureSize;
        bool changed = false;
        for (int y = py - r; y <= py + r; y++)
            for (int x = px - r; x <= px + r; x++)
                if (x >= 0 && y >= 0 && x < size && y < size && (x - px) * (x - px) + (y - py) * (y - py) <= r * r + r)
                    changed |= Explore(minimap, x, y);
        return changed;
    }

    /// <summary>What the camera sees gets the "explored by others" layer, unless it is already explored by walking.</summary>
    private static bool Look(Minimap minimap, Player player, float[] heights)
    {
        GameCamera gameCamera = GameCamera.instance;
        Camera camera = Utils.GetMainCamera();
        if (gameCamera == null || camera == null || FreeFly(gameCamera) || player.IsDead() || player.IsTeleporting() ||
            player.InInterior() || Character.InInterior(camera.transform.position))
            return false;
        Vector3 eye = camera.transform.position;
        float fov = 2f * Mathf.Atan(Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2f) * camera.aspect) * Mathf.Rad2Deg;
        float water = ZoneSystem.instance != null ? ZoneSystem.instance.m_waterLevel : 30f;
        int size = minimap.m_textureSize;
        _seen.Clear();
        Viewshed.Compute(heights, size, minimap.m_pixelSize, eye.x, eye.z, eye.y, camera.transform.eulerAngles.y, fov, FogRange(), water, _seen);

        BitArray explored = Explored(minimap);
        bool changed = false;
        foreach (int i in _seen)
        {
            if (explored[i] || !ExploreOthers(minimap, i % size, i / size))
                continue;
            changed = true;
            MapSync.RecordSeen(i);
        }
        return changed;
    }

    /// <summary>Where fog lets through less than 5% of the light, within the configured range.</summary>
    private static float FogRange()
    {
        float min = Plugin.VisionMinRange.Value, max = Math.Max(min, Plugin.VisionMaxRange.Value);
        float density = RenderSettings.fogDensity;
        if (!_fogLogged)
        {
            _fogLogged = true;
            Plugin.Log.LogInfo($"Map vision: fog {(RenderSettings.fog ? RenderSettings.fogMode.ToString() : "off")}, density {density}.");
        }
        float range = !RenderSettings.fog ? max : RenderSettings.fogMode switch
        {
            FogMode.Linear => RenderSettings.fogEndDistance,
            FogMode.Exponential => density > 0f ? Mathf.Log(20f) / density : max,
            FogMode.ExponentialSquared => density > 0f ? Mathf.Sqrt(Mathf.Log(20f)) / density : max,
            _ => max,
        };
        return Mathf.Clamp(range, min, max);
    }

    /// <summary>The generator's height in metres of every map pixel, read once per map.</summary>
    private static float[] Heights(Minimap minimap)
    {
        if (_heightsOf == minimap)
            return _heights;
        _heightsOf = minimap;
        _heights = null;
        Texture2D texture = HeightTexture(minimap);
        int size = minimap.m_textureSize;
        if (texture == null || texture.width != size || texture.height != size)
        {
            Plugin.Log.LogWarning("Map vision is off for this session: the map's height texture is missing.");
            return null;
        }
        var heights = new float[size * size];
        try
        {
            // In blocks of rows, so the copy never holds the whole texture as Colors.
            const int rows = 64;
            for (int y0 = 0; y0 < size; y0 += rows)
            {
                int n = Math.Min(rows, size - y0);
                Color[] block = texture.GetPixels(0, y0, size, n);
                for (int i = 0; i < block.Length; i++)
                    heights[y0 * size + i] = block[i].r;
            }
        }
        catch (Exception e)
        {
            Plugin.Log.LogInfo($"Map vision reads the height texture pixel by pixel ({e.Message}).");
            try
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        heights[y * size + x] = texture.GetPixel(x, y).r;
            }
            catch (Exception e2)
            {
                Plugin.Log.LogWarning($"Map vision is off for this session: the map's height texture cannot be read ({e2.Message}).");
                return null;
            }
        }
        _heights = heights;
        return heights;
    }

    /// <summary>Minimap.WorldToPixel, false outside the map.</summary>
    internal static bool Pixel(Minimap minimap, Vector3 p, out int x, out int y)
    {
        int half = minimap.m_textureSize / 2;
        x = Utils.RoundToInt(p.x / minimap.m_pixelSize + half);
        y = Utils.RoundToInt(p.z / minimap.m_pixelSize + half);
        return x >= 0 && y >= 0 && x < minimap.m_textureSize && y < minimap.m_textureSize;
    }
}
