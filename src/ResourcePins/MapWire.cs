using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace ResourcePins;

/// <summary>Consecutive map pixels Start .. Start + Length - 1 (index = y * size + x).</summary>
public readonly struct MapRun
{
    public readonly int Start;
    public readonly int Length;

    public MapRun(int start, int length)
    {
        Start = start;
        Length = length;
    }
}

public static class MapRuns
{
    /// <summary>The runs of ascending, distinct pixel indices.</summary>
    public static List<MapRun> FromSorted(IList<int> sorted)
    {
        var runs = new List<MapRun>();
        int i = 0;
        while (i < sorted.Count)
        {
            int start = sorted[i], end = start + 1;
            for (i++; i < sorted.Count && sorted[i] == end; i++)
                end++;
            runs.Add(new MapRun(start, end - start));
        }
        return runs;
    }

    /// <summary>The runs of the pixels set in <paramref name="bits"/> and not in <paramref name="exclude"/> (optional, same length).</summary>
    public static List<MapRun> FromBits(BitArray bits, BitArray exclude = null)
    {
        var words = new int[(bits.Length + 31) / 32];
        bits.CopyTo(words, 0);
        if (exclude != null)
        {
            var other = new int[words.Length];
            exclude.CopyTo(other, 0);
            for (int w = 0; w < words.Length; w++)
                words[w] &= ~other[w];
        }
        var runs = new List<MapRun>();
        int runStart = -1;
        for (int w = 0; w < words.Length; w++)
        {
            int word = words[w];
            if (word == 0 && runStart < 0)
                continue;
            if (word == -1 && runStart >= 0)
                continue;
            for (int b = 0; b < 32; b++)
            {
                int i = w * 32 + b;
                bool set = i < bits.Length && (word & (1 << b)) != 0;
                if (set && runStart < 0)
                    runStart = i;
                else if (!set && runStart >= 0)
                {
                    runs.Add(new MapRun(runStart, i - runStart));
                    runStart = -1;
                }
            }
        }
        if (runStart >= 0)
            runs.Add(new MapRun(runStart, bits.Length - runStart));
        return runs;
    }

    public static IEnumerable<int> Pixels(IEnumerable<MapRun> runs)
    {
        foreach (MapRun r in runs)
            for (int i = 0; i < r.Length; i++)
                yield return r.Start + i;
    }
}

public enum MapKind : byte
{
    /// <summary>Every pixel the sender has, sent on joining (with ask-back) and as the answer to a Request.</summary>
    Full = 0,

    /// <summary>Pixels new to the sender's own map since its last message.</summary>
    Delta = 1,

    /// <summary>Reply to a joiner's ask-back: "I have the mod and can answer", with FromServer set by a dedicated server.</summary>
    Here = 2,

    /// <summary>The joiner asks the one peer it picked for its Full.</summary>
    Request = 3,
}

public sealed class MapMessage
{
    public MapKind Kind;
    public bool AskBack;
    public bool FromServer;

    /// <summary>The sender's minimap texture side in pixels.</summary>
    public int Size;

    /// <summary>Pixels the sender walked (its own explored layer).</summary>
    public List<MapRun> Walked = new();

    /// <summary>Pixels the sender only saw (explored by others, not walked).</summary>
    public List<MapRun> Seen = new();
}

/// <summary>
/// The bytes of one MapSync message, versioned on their own so the pin messages (<see cref="SyncWire"/>) are unaffected:
///   protocol int32, world uid int64, kind byte, askBack bool, fromServer bool, size int32,
///   then deflate( walked runs, seen runs ), each as varint count followed by (varint gap from the previous run's end, varint length - 1).
/// Every part is complete on its own, so a full map is sent as several parts that are applied one by one.
/// </summary>
public static class MapWire
{
    public const int Protocol = 1;

    /// <summary>Raw run bytes per part. Deflate adds a few bytes at worst, so a part stays under 10 KB.</summary>
    public const int PartBytes = 9000;

    /// <summary>The message in parts of at most <paramref name="partBytes"/> run bytes; only the first part asks back.</summary>
    public static List<byte[]> WriteParts(long world, MapKind kind, bool askBack, bool fromServer, int size,
        IList<MapRun> walked, IList<MapRun> seen, int partBytes = PartBytes)
    {
        var parts = new List<byte[]>();
        int wi = 0, si = 0;
        do
        {
            int budget = partBytes;
            List<MapRun> pw = Take(walked, ref wi, ref budget);
            List<MapRun> ps = Take(seen, ref si, ref budget);
            parts.Add(Write(world, kind, askBack && parts.Count == 0, fromServer, size, pw, ps));
        } while (wi < walked.Count || si < seen.Count);
        return parts;
    }

    /// <summary>The message, or false when it is of another protocol (<paramref name="protocol"/>) or another world.</summary>
    public static bool TryRead(byte[] data, long world, out int protocol, out MapMessage message)
    {
        message = null;
        using var r = new BinaryReader(new MemoryStream(data));
        protocol = r.ReadInt32();
        if (protocol != Protocol || r.ReadInt64() != world)
            return false;
        var m = new MapMessage
        {
            Kind = (MapKind)r.ReadByte(), AskBack = r.ReadBoolean(), FromServer = r.ReadBoolean(), Size = r.ReadInt32(),
        };
        using (var z = new BinaryReader(new DeflateStream(r.BaseStream, CompressionMode.Decompress, leaveOpen: true)))
        {
            ReadRuns(z, m.Walked);
            ReadRuns(z, m.Seen);
        }
        message = m;
        return true;
    }

    private static List<MapRun> Take(IList<MapRun> runs, ref int index, ref int budget)
    {
        var part = new List<MapRun>();
        int end = 0;
        while (index < runs.Count)
        {
            MapRun run = runs[index];
            int bytes = VarLength(run.Start - end) + VarLength(run.Length - 1);
            if (bytes > budget)
                break;
            budget -= bytes;
            part.Add(run);
            end = run.Start + run.Length;
            index++;
        }
        return part;
    }

    private static byte[] Write(long world, MapKind kind, bool askBack, bool fromServer, int size, List<MapRun> walked, List<MapRun> seen)
    {
        var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream))
        {
            w.Write(Protocol);
            w.Write(world);
            w.Write((byte)kind);
            w.Write(askBack);
            w.Write(fromServer);
            w.Write(size);
            using var z = new BinaryWriter(new DeflateStream(stream, CompressionLevel.Optimal, leaveOpen: true));
            WriteRuns(z, walked);
            WriteRuns(z, seen);
        }
        return stream.ToArray();
    }

    private static void WriteRuns(BinaryWriter w, List<MapRun> runs)
    {
        WriteVar(w, runs.Count);
        int end = 0;
        foreach (MapRun run in runs)
        {
            WriteVar(w, run.Start - end);
            WriteVar(w, run.Length - 1);
            end = run.Start + run.Length;
        }
    }

    private static void ReadRuns(BinaryReader r, List<MapRun> runs)
    {
        int end = 0;
        for (int n = ReadVar(r); n > 0; n--)
        {
            int start = end + ReadVar(r);
            int length = ReadVar(r) + 1;
            runs.Add(new MapRun(start, length));
            end = start + length;
        }
    }

    private static void WriteVar(BinaryWriter w, int value)
    {
        uint v = (uint)value;
        while (v >= 0x80)
        {
            w.Write((byte)(v | 0x80));
            v >>= 7;
        }
        w.Write((byte)v);
    }

    private static int ReadVar(BinaryReader r)
    {
        int value = 0;
        for (int shift = 0; shift < 35; shift += 7)
        {
            byte b = r.ReadByte();
            value |= (b & 0x7F) << shift;
            if (b < 0x80)
                return value;
        }
        throw new InvalidDataException("Bad varint in a map message.");
    }

    private static int VarLength(int value)
    {
        int n = 1;
        for (uint v = (uint)value; v >= 0x80; v >>= 7)
            n++;
        return n;
    }
}
