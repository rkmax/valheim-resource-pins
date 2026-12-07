using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using BepInEx;
using HarmonyLib;

namespace ResourcePins;

/// <summary>
/// On a dedicated server, keeps the union of every player's walked and seen map (<see cref="MapSync"/>) and answers players
/// who join with it, so what one group explored reaches the next. Saved with the world to <c>&lt;world&gt;_map.bin</c>:
/// gzip( "RPMP", int32 version 1, int32 size, walked bits, seen bits ), bits as BitArray bytes, size * size / 8 each.
/// Separate from <see cref="ServerExplored"/>, which exports only the cartography tables.
/// </summary>
internal static class ServerMap
{
    private const int FileVersion = 1;
    private static BitArray _walked, _seen;
    private static string _path;
    private static bool _dirty, _sizeWarned;

    internal static bool Active => ServerStore.Active;

    internal static int Size { get; private set; }

    internal static void Merge(MapMessage m)
    {
        if (!Get(m.Size))
            return;
        Set(_walked, m.Walked);
        Set(_seen, m.Seen);
    }

    internal static bool Snapshot(out int size, out List<MapRun> walked, out List<MapRun> seen)
    {
        size = 0;
        walked = seen = null;
        if (!Get(0))
            return false;
        size = Size;
        walked = MapRuns.FromBits(_walked);
        seen = MapRuns.FromBits(_seen, _walked);
        return true;
    }

    private static void Set(BitArray bits, List<MapRun> runs)
    {
        foreach (MapRun run in runs)
            for (int i = Math.Max(0, run.Start), end = Math.Min(run.Start + run.Length, bits.Length); i < end; i++)
                if (!bits[i])
                {
                    bits[i] = true;
                    _dirty = true;
                }
    }

    /// <summary>
    /// The map of the loaded world, read from its file the first time; a new one takes the size of the first message
    /// (<paramref name="size"/>, 0 when there is none). False when there is no map yet or <paramref name="size"/> differs.
    /// </summary>
    private static bool Get(int size)
    {
        string path = Path.Combine(Paths.BepInExRootPath, "ResourcePins", Tracker.FileName(ZNet.World.m_name) + "_map.bin");
        if (_path != path)
        {
            _path = path;
            _walked = _seen = null;
            Size = 0;
            _dirty = _sizeWarned = false;
            Load();
        }
        if (_walked == null && size > 0)
        {
            Size = size;
            _walked = new BitArray(size * size);
            _seen = new BitArray(size * size);
        }
        if (_walked == null)
            return false;
        if (size > 0 && size != Size)
        {
            if (!_sizeWarned)
                Plugin.Log.LogWarning($"Server map: ignored a map {size} pixels wide, the stored one is {Size}.");
            _sizeWarned = true;
            return false;
        }
        return true;
    }

    private static void Load()
    {
        if (!File.Exists(_path))
            return;
        try
        {
            using var r = new BinaryReader(new GZipStream(File.OpenRead(_path), CompressionMode.Decompress));
            if (new string(r.ReadChars(4)) != "RPMP" || r.ReadInt32() != FileVersion)
                throw new InvalidDataException("not a version " + FileVersion + " map file");
            int size = r.ReadInt32();
            int bytes = size * size / 8;
            byte[] walked = r.ReadBytes(bytes), seen = r.ReadBytes(bytes);
            if (walked.Length != bytes || seen.Length != bytes)
                throw new InvalidDataException("file is cut short");
            (_walked, _seen, Size) = (new BitArray(walked), new BitArray(seen), size);
            Plugin.Log.LogInfo($"Server map {Path.GetFileName(_path)}: {size}x{size} pixels.");
        }
        catch (Exception e)
        {
            Plugin.Log.LogWarning($"Could not read {_path}, starting an empty map: {e.Message}");
        }
    }

    /// <summary>The world was written (autosave or shutdown): write the map with it, if it changed.</summary>
    [HarmonyPatch(typeof(ZNet), "SaveWorld")]
    private static class SaveWithWorld
    {
        private static void Postfix()
        {
            if (!_dirty || _walked == null || !Active)
                return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path));
                string tmp = _path + ".tmp";
                var bytes = new byte[Size * Size / 8];
                using (var w = new BinaryWriter(new GZipStream(File.Create(tmp), CompressionMode.Compress)))
                {
                    w.Write(new[] { 'R', 'P', 'M', 'P' });
                    w.Write(FileVersion);
                    w.Write(Size);
                    _walked.CopyTo(bytes, 0);
                    w.Write(bytes);
                    _seen.CopyTo(bytes, 0);
                    w.Write(bytes);
                }
                if (File.Exists(_path))
                    File.Replace(tmp, _path, null);
                else
                    File.Move(tmp, _path);
                _dirty = false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Could not save {_path}: {e.Message}");
            }
        }
    }
}
