using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ResourcePins;
using Xunit;

/// <summary>What the camera marks as seen, and the map messages players exchange.</summary>
public class MapTests
{
    private const int Size = 64;
    private const float Pixel = 12f;
    private const float Water = 30f;

    /// <summary>World position of pixel (x, y), as Minimap.WorldToPixel.</summary>
    private static float World(int p) => (p - Size / 2) * Pixel;

    private static int Index(int x, int y) => y * Size + x;

    /// <summary>Flat land at 40 m with a ridge 20 pixels north of the eye, 50 m above it.</summary>
    private static float[] Ridge()
    {
        var h = Enumerable.Repeat(40f, Size * Size).ToArray();
        for (int x = 0; x < Size; x++)
            h[Index(x, 32 + 20)] = 100f;
        return h;
    }

    private static HashSet<int> Look(float[] heights, float yaw, float fov = 90f, float range = 500f)
    {
        var seen = new List<int>();
        Viewshed.Compute(heights, Size, Pixel, World(32), World(32), eyeY: 42f, yaw, fov, range, Water, seen);
        return seen.ToHashSet();
    }

    [Fact]
    public void A_ridge_hides_the_ground_behind_it_but_not_its_near_side()
    {
        HashSet<int> seen = Look(Ridge(), yaw: 0f);

        Assert.Contains(Index(32, 32 + 5), seen);   // flat ground before the ridge
        Assert.Contains(Index(32, 32 + 20), seen);  // the ridge itself
        Assert.DoesNotContain(Index(32, 32 + 25), seen); // lower ground behind it
    }

    [Fact]
    public void Ground_outside_the_field_of_view_is_not_seen()
    {
        HashSet<int> seen = Look(Ridge(), yaw: 0f);

        Assert.DoesNotContain(Index(32, 32 - 10), seen); // behind the camera
        Assert.DoesNotContain(Index(32 + 10, 32), seen); // 90 degrees to the right
        Assert.Contains(Index(32 + 10, 32), Look(Ridge(), yaw: 90f)); // seen when looking that way
    }

    [Fact]
    public void Sea_is_seen_to_the_range_and_no_further()
    {
        var sea = Enumerable.Repeat(-50f, Size * Size).ToArray(); // sea floor below the water level
        HashSet<int> seen = Look(sea, yaw: 0f, range: 120f);

        Assert.Contains(Index(32, 32 + 10), seen);
        Assert.DoesNotContain(Index(32, 32 + 12), seen);
    }

    [Fact]
    public void A_map_message_round_trips_in_parts()
    {
        var walked = new List<MapRun> { new(10, 5), new(100, 1), new(4000, 64) };
        var seen = Enumerable.Range(0, 500).Select(i => new MapRun(i * 7, 3)).ToList();

        List<byte[]> parts = MapWire.WriteParts(world: 42, MapKind.Full, askBack: true, fromServer: false, Size, walked, seen, partBytes: 200);

        Assert.True(parts.Count > 1);
        var got = parts.Select(p => Assert.IsType<MapMessage>(Read(p, 42))).ToList();
        Assert.True(got[0].AskBack);
        Assert.All(got.Skip(1), m => Assert.False(m.AskBack));
        Assert.All(got, m => Assert.Equal(Size, m.Size));
        Assert.Equal(MapRuns.Pixels(walked), got.SelectMany(m => MapRuns.Pixels(m.Walked)));
        Assert.Equal(MapRuns.Pixels(seen), got.SelectMany(m => MapRuns.Pixels(m.Seen)));
    }

    [Fact]
    public void A_map_message_of_another_world_or_protocol_is_ignored()
    {
        byte[] data = MapWire.WriteParts(42, MapKind.Delta, false, false, Size, new List<MapRun> { new(1, 1) }, new List<MapRun>())[0];

        Assert.Null(Read(data, world: 7));

        data[0] = (byte)(MapWire.Protocol + 1);
        Assert.False(MapWire.TryRead(data, 42, out int protocol, out _));
        Assert.Equal(MapWire.Protocol + 1, protocol);
    }

    [Fact]
    public void New_pixels_become_a_delta_with_the_same_pixels()
    {
        var pixels = new List<int> { 3, 4, 5, 9, 200, 201, 4095 };
        List<MapRun> runs = MapRuns.FromSorted(pixels);

        MapMessage m = Read(MapWire.WriteParts(1, MapKind.Delta, false, false, Size, runs, new List<MapRun>())[0], 1);

        Assert.Equal(pixels, MapRuns.Pixels(m.Walked));
        Assert.Empty(m.Seen);
    }

    [Fact]
    public void A_full_map_sends_seen_pixels_only_where_not_walked()
    {
        var walked = new BitArray(Size * Size);
        var others = new BitArray(Size * Size);
        foreach (int i in new[] { 0, 1, 2, 31, 32, 33, 4095 })
            walked[i] = true;
        foreach (int i in new[] { 2, 3, 64, 65, 4095 })
            others[i] = true;

        Assert.Equal(new[] { 0, 1, 2, 31, 32, 33, 4095 }, MapRuns.Pixels(MapRuns.FromBits(walked)));
        Assert.Equal(new[] { 3, 64, 65 }, MapRuns.Pixels(MapRuns.FromBits(others, walked)));
    }

    private static MapMessage Read(byte[] data, long world) =>
        MapWire.TryRead(data, world, out _, out MapMessage m) ? m : null;
}
