using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Survival;

/// What a person keeps of a tile's surface within it (Ground.Within), and what the map draws, in sight or remembered.
/// TroddenLevel: the ground packed by time spent on it, so a bedding ground out of sight is still known as one.
/// SnowPackingLevel, SlushLevel and IceM: what footing and the time to cross are read from (Surface's own rules), so remembered ground reads as it did.
public readonly record struct SeenSurface(double SnowDepthM, bool Crusted, double MudLevel, double WaterDepthM, bool Iced, double TroddenLevel = 0,
    double SnowPackingLevel = 0, double SlushLevel = 0, double IceM = 0)
{
    public static SeenSurface Of(Surface s) =>
        new(s.SnowDepthM, s.Crusted, s.MudLevel, s.WaterDepthM, s.Iced, s.TroddenLevel, s.SnowPackingLevel, s.SlushLevel, s.IceM);

    public double TraversalFactor => Surface.GroundTraversalFactor(SnowDepthM, SnowPackingLevel, WaterDepthM - IceM, MudLevel);

    public double HazardDelta => Surface.GroundHazardDelta(SnowDepthM, Crusted, TroddenLevel, IceM, MudLevel);

    /// What lies on top, in a word, or null for none: crust or slush on snow, else ice or mud on the ground.
    public SurfaceKind? Top =>
        Crusted ? SurfaceKind.Crust
        : SnowDepthM > 0 && SlushLevel >= SlushyLevel ? SurfaceKind.Slush
        : Iced && WaterDepthM > 0 ? SurfaceKind.Ice
        : SnowDepthM <= 0 && MudLevel >= MuddyLevel ? SurfaceKind.Mud
        : null;

    /// Below these a person would not call the ground slushy or muddy.
    const double SlushyLevel = 0.2, MuddyLevel = 0.2;
}

/// What lies on top of a tile's ground, as a person names it.
public enum SurfaceKind { Crust, Slush, Ice, Mud }

/// A tile's surface as a person last saw it, to the millimetre and the hundredth, and the minute they saw it.
public readonly record struct RememberedGround(SeenSurface Surface, long SeenMinute);

/// The tiles a person has seen on one map, each with its ground as last seen (Memory.Explored), and
/// the trails worn between seen tiles as last seen (Tracks.TierOf). Held to millimetres and hundredths
/// of mud, which is all a view shows, so the remembered ground and the ground in sight read alike. A
/// trail is kept with the tile at its west or north end, so it costs a saved tile nothing. Saved as
/// "WxH:seen:records", both base64: a bitset of the tiles seen, then fifteen bytes per tile seen, in
/// tile order (minute, snow mm, water mm, mud hundredths, flags: crust, ice, east and south trails,
/// trodden hundredths, snow packing hundredths, slush hundredths, ice mm).
[JsonConverter(typeof(GroundMemoryConverter))]
public sealed class GroundMemory
{
    const int RecordBytes = 15;
    const byte Seen = 1, Crust = 2, Ice = 4;
    const int EastShift = 3, SouthShift = 5, TierMask = 3;
    const byte TrailBits = TierMask << EastShift | TierMask << SouthShift;

    readonly int[] _minute;
    readonly ushort[] _snowMm, _waterMm, _iceMm;
    readonly byte[] _mudPct, _flags, _troddenPct, _packingPct, _slushPct;

    public int Width { get; }
    public int Height { get; }
    public int Count { get; private set; }

    public GroundMemory(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), $"{width}x{height} is no map");
        (Width, Height) = (width, height);
        int n = width * height;
        (_minute, _snowMm, _waterMm, _mudPct, _flags, _troddenPct) = (new int[n], new ushort[n], new ushort[n], new byte[n], new byte[n], new byte[n]);
        (_iceMm, _packingPct, _slushPct) = (new ushort[n], new byte[n], new byte[n]);
    }

    int Index(TileId t) =>
        t.X >= 0 && t.X < Width && t.Y >= 0 && t.Y < Height ? t.Y * Width + t.X : throw new ArgumentOutOfRangeException(nameof(t), t, $"Off a {Width}x{Height} map");

    public bool Contains(TileId t) => (_flags[Index(t)] & Seen) != 0;

    /// The ground as last seen, or null for a tile never seen.
    public RememberedGround? At(TileId t)
    {
        int i = Index(t);
        if ((_flags[i] & Seen) == 0) return null;
        return new RememberedGround(new SeenSurface(_snowMm[i] / 1000.0, (_flags[i] & Crust) != 0, _mudPct[i] / 100.0, _waterMm[i] / 1000.0,
            (_flags[i] & Ice) != 0, _troddenPct[i] / 100.0, _packingPct[i] / 100.0, _slushPct[i] / 100.0, _iceMm[i] / 1000.0), _minute[i]);
    }

    public void Remember(TileId t, SeenSurface s, long minute)
    {
        int i = Index(t);
        if (minute is < int.MinValue or > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(minute), minute, "A minute ground memory cannot hold");
        // Every value is checked before any is written, so a refused one leaves the tile as it was.
        ushort snow = Quantised(s.SnowDepthM * 1000, ushort.MaxValue, nameof(s.SnowDepthM));
        ushort water = Quantised(s.WaterDepthM * 1000, ushort.MaxValue, nameof(s.WaterDepthM));
        byte mud = (byte)Quantised(s.MudLevel * 100, 100, nameof(s.MudLevel));
        byte trodden = (byte)Quantised(s.TroddenLevel * 100, 100, nameof(s.TroddenLevel));
        byte packing = (byte)Quantised(s.SnowPackingLevel * 100, 100, nameof(s.SnowPackingLevel));
        byte slush = (byte)Quantised(s.SlushLevel * 100, 100, nameof(s.SlushLevel));
        ushort ice = Quantised(s.IceM * 1000, water, nameof(s.IceM)); // ice is part of the water's depth
        if ((_flags[i] & Seen) == 0) Count++;
        (_minute[i], _snowMm[i], _waterMm[i], _mudPct[i], _troddenPct[i]) = ((int)minute, snow, water, mud, trodden);
        (_packingPct[i], _slushPct[i], _iceMm[i]) = (packing, slush, ice);
        _flags[i] = (byte)(Seen | (s.Crusted ? Crust : 0) | (s.Iced ? Ice : 0) | _flags[i] & TrailBits);
    }

    /// The trail between two neighbouring tiles as last seen; None where either was never seen.
    public TrailTier TrailTierAt(TileId a, TileId b)
    {
        var (owner, shift) = TrailSlot(a, b);
        int i = Index(owner);
        return (_flags[i] & Seen) == 0 ? TrailTier.None : (TrailTier)(_flags[i] >> shift & TierMask);
    }

    /// Both tiles must already be seen: a trail is remembered only between ground the person knows.
    public void RememberTrailTier(TileId a, TileId b, TrailTier tier)
    {
        if (!Contains(a) || !Contains(b)) throw new ArgumentException($"A trail {a}-{b} with an end never seen", nameof(b));
        var (owner, shift) = TrailSlot(a, b);
        int i = Index(owner);
        _flags[i] = (byte)(_flags[i] & ~(TierMask << shift) | (int)tier << shift);
    }

    /// Every trail remembered, tile order, the east one before the south one.
    public IEnumerable<(TileId A, TileId B, TrailTier Tier)> Trails()
    {
        for (int i = 0; i < _flags.Length; i++)
        {
            if ((_flags[i] & TrailBits) == 0) continue;
            var t = new TileId(i % Width, i / Width);
            if ((_flags[i] >> EastShift & TierMask) is var east and > 0) yield return (t, new TileId(t.X + 1, t.Y), (TrailTier)east);
            if ((_flags[i] >> SouthShift & TierMask) is var south and > 0) yield return (t, new TileId(t.X, t.Y + 1), (TrailTier)south);
        }
    }

    /// The tile a trail is kept with, and where in its flags.
    static (TileId Owner, int Shift) TrailSlot(TileId a, TileId b) => (b.X - a.X, b.Y - a.Y) switch
    {
        (1, 0) => (a, EastShift),
        (-1, 0) => (b, EastShift),
        (0, 1) => (a, SouthShift),
        (0, -1) => (b, SouthShift),
        _ => throw new ArgumentException($"{a} and {b} are not neighbours", nameof(b)),
    };

    static ushort Quantised(double value, int max, string what)
    {
        double rounded = Math.Round(value);
        if (double.IsNaN(value) || rounded < 0 || rounded > max) throw new ArgumentOutOfRangeException(what, value, $"Ground memory holds 0 to {max}");
        return (ushort)rounded;
    }

    internal string Format()
    {
        var seen = new byte[(_flags.Length + 7) / 8];
        var records = new byte[Count * RecordBytes];
        int r = 0;
        for (int i = 0; i < _flags.Length; i++)
        {
            if ((_flags[i] & Seen) == 0) continue;
            seen[i >> 3] |= (byte)(1 << (i & 7));
            var rec = records.AsSpan(r, RecordBytes);
            BinaryPrimitives.WriteInt32LittleEndian(rec, _minute[i]);
            BinaryPrimitives.WriteUInt16LittleEndian(rec[4..], _snowMm[i]);
            BinaryPrimitives.WriteUInt16LittleEndian(rec[6..], _waterMm[i]);
            rec[8] = _mudPct[i];
            rec[9] = _flags[i];
            rec[10] = _troddenPct[i];
            rec[11] = _packingPct[i];
            rec[12] = _slushPct[i];
            BinaryPrimitives.WriteUInt16LittleEndian(rec[13..], _iceMm[i]);
            r += RecordBytes;
        }
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{Width}x{Height}:{Convert.ToBase64String(seen)}:{Convert.ToBase64String(records)}");
    }

    static string? Start(string? s) => s?.Length > 40 ? s[..40] + "..." : s;

    internal static GroundMemory Parse(string? s)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (s?.Split(':') is not [var size, var seenData, var recordData] || size.Split('x') is not [var w, var h]
            || !int.TryParse(w, inv, out int width) || !int.TryParse(h, inv, out int height) || width <= 0 || height <= 0)
            throw new JsonException($"GroundMemory '{Start(s)}' is not WxH:base64:base64");
        var memory = new GroundMemory(width, height);
        byte[] seen, records;
        try { (seen, records) = (Convert.FromBase64String(seenData), Convert.FromBase64String(recordData)); }
        catch (FormatException e) { throw new JsonException($"GroundMemory '{Start(s)}' is not base64", e); }
        if (seen.Length != (memory._flags.Length + 7) / 8) throw new JsonException($"GroundMemory's seen tiles take {seen.Length} bytes, a {memory.Width}x{memory.Height} map needs {(memory._flags.Length + 7) / 8}");
        int r = 0;
        for (int i = 0; i < memory._flags.Length; i++)
        {
            if ((seen[i >> 3] & 1 << (i & 7)) == 0) continue;
            if (r + RecordBytes > records.Length) throw new JsonException("GroundMemory has fewer records than seen tiles");
            var rec = records.AsSpan(r, RecordBytes);
            memory._minute[i] = BinaryPrimitives.ReadInt32LittleEndian(rec);
            memory._snowMm[i] = BinaryPrimitives.ReadUInt16LittleEndian(rec[4..]);
            memory._waterMm[i] = BinaryPrimitives.ReadUInt16LittleEndian(rec[6..]);
            memory._mudPct[i] = rec[8];
            memory._flags[i] = rec[9];
            memory._troddenPct[i] = rec[10];
            memory._packingPct[i] = rec[11];
            memory._slushPct[i] = rec[12];
            memory._iceMm[i] = BinaryPrimitives.ReadUInt16LittleEndian(rec[13..]);
            int x = i % width, y = i / width;
            if ((rec[9] & Seen) == 0 || rec[9] > (Seen | Crust | Ice | TrailBits) || rec[8] > 100 || rec[10] > 100 || rec[11] > 100 || rec[12] > 100
                || memory._iceMm[i] > memory._waterMm[i]
                || x == width - 1 && (rec[9] >> EastShift & TierMask) != 0 || y == height - 1 && (rec[9] >> SouthShift & TierMask) != 0) throw new JsonException($"GroundMemory record {r / RecordBytes} is not a seen tile's ground");
            memory.Count++;
            r += RecordBytes;
        }
        if (r != records.Length) throw new JsonException("GroundMemory has more records than seen tiles");
        return memory;
    }
}

sealed class GroundMemoryConverter : JsonConverter<GroundMemory>
{
    public override GroundMemory Read(ref Utf8JsonReader r, Type t, JsonSerializerOptions o) => GroundMemory.Parse(r.GetString());
    public override void Write(Utf8JsonWriter w, GroundMemory memory, JsonSerializerOptions o) => w.WriteStringValue(memory.Format());
}
