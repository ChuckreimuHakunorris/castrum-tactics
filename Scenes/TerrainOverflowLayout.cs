#nullable enable

using System;
using System.Collections.Generic;
using CastrumTactics.Domain;

internal enum OverflowFamily : byte { None, Sand, Grass, Snow }

internal readonly record struct TerrainOverflowSettings(bool Enabled, bool Snow, bool Grass, float SnowDepth,
    float GrassDepth, bool Diagonals, bool Coverage, bool Boundaries, bool Grid)
{
    internal static readonly TerrainOverflowSettings Defaults = new(true, true, true, .20f, .20f, true, false, false, true);

    internal bool Shows(OverflowFamily family) => Enabled && family switch
    {
        OverflowFamily.Snow => Snow && SnowDepth > 0,
        OverflowFamily.Grass => Grass && GrassDepth > 0,
        _ => false,
    };
}

internal readonly record struct OverflowNeighborhood(byte Grass, byte Snow)
{
    internal int All => Grass | Snow;
}

internal sealed class TerrainOverflowLayout
{
    // Keep this order in step with the two RGBA texels read by the shader.
    private static readonly BoardPosition[] Directions =
        [new(0, -1), new(1, 0), new(0, 1), new(-1, 0), new(1, -1), new(1, 1), new(-1, 1), new(-1, -1)];
    private readonly OverflowFamily[] _families;
    private readonly OverflowNeighborhood[] _potential;
    private readonly bool[] _participants;

    private TerrainOverflowLayout(int width, int height, uint seed, OverflowFamily[] families,
        OverflowNeighborhood[] potential, bool[] participants, List<int> receivers)
    {
        Width = width;
        Height = height;
        Seed = seed;
        _families = families;
        _potential = potential;
        _participants = participants;
        Receivers = receivers;
    }

    internal int Width { get; }
    internal int Height { get; }
    internal uint Seed { get; }
    internal IReadOnlyList<int> Receivers { get; }
    internal OverflowFamily Family(int index) => _families[index];
    internal OverflowNeighborhood Potential(int index) => _potential[index];
    internal bool Participates(int index) => _participants[index];
    internal BoardPosition Position(int index) => new(index % Width, index / Width);

    internal int Neighbor(int index, int direction)
    {
        var position = Position(index);
        var step = Directions[direction];
        int x = position.X + step.X, y = position.Y + step.Y;
        return (uint)x < (uint)Width && (uint)y < (uint)Height ? y * Width + x : -1;
    }

    internal static TerrainOverflowLayout? Resolve(int width, int height, uint seed, Func<BoardPosition, OverflowFamily> at)
    {
        var families = new OverflowFamily[width * height];
        bool differentEligibleFamilies = false;
        var first = OverflowFamily.None;
        for (int i = 0; i < families.Length; i++)
        {
            var family = families[i] = at(new(i % width, i / width));
            if (family == OverflowFamily.None) continue;
            if (first == OverflowFamily.None) first = family;
            else differentEligibleFamilies |= family != first;
        }
        if (!differentEligibleFamilies) return null;

        var masks = new OverflowNeighborhood[families.Length];
        var participants = new bool[families.Length];
        var receivers = new List<int>();
        var layout = new TerrainOverflowLayout(width, height, seed, families, masks, participants, receivers);
        for (int i = 0; i < families.Length; i++)
        {
            var receiving = families[i];
            if (receiving is OverflowFamily.None or OverflowFamily.Snow) continue;
            int grass = 0, snow = 0;
            for (int direction = 0; direction < Directions.Length; direction++)
            {
                int neighbor = layout.Neighbor(i, direction);
                if (neighbor < 0 || families[neighbor] <= receiving) continue;
                if (families[neighbor] == OverflowFamily.Snow) snow |= 1 << direction;
                if (families[neighbor] == OverflowFamily.Grass) grass |= 1 << direction;
                participants[neighbor] = true;
            }
            if ((grass | snow) == 0) continue;
            masks[i] = new((byte)grass, (byte)snow);
            participants[i] = true;
            receivers.Add(i);
        }
        return receivers.Count == 0 ? null : layout;
    }

    internal static OverflowFamily FamilyOf(string type) => type switch
    {
        "sand" => OverflowFamily.Sand,
        "snow" or "snow-forest" => OverflowFamily.Snow,
        "grass" or "rock" or "forest" or "bush" or "house" or "town" or "ruin" => OverflowFamily.Grass,
        _ => OverflowFamily.None,
    };

    internal static byte SurfaceCode(OverflowFamily family, TileVisual tile) => family switch
    {
        OverflowFamily.None => 0,
        OverflowFamily.Sand => 7,
        OverflowFamily.Snow => tile.Appearance?.Base.Id == SnowTerrain.Mounds ? (byte)6 : (byte)5,
        _ => (byte)((tile.Variant == TileVariant.Weathered ? 8 : 0) + (tile.Appearance?.Base.Id switch
        {
            "grass_base_02" => 2,
            "grass_base_03" => 3,
            "grass_base_04" => 4,
            _ => 1,
        })),
    };
}

internal sealed class TerrainOverflowState(TerrainOverflowLayout layout)
{
    private readonly byte[] _surfaces = new byte[layout.Width * layout.Height];
    private readonly bool[] _dirty = new bool[layout.Width * layout.Height];
    private WaterLayout? _shorelineWater;
    private OverflowFamily[]? _shorelineVertices;
    private ShorelineLayout? _shoreline;
    internal TerrainOverflowLayout Layout { get; } = layout;
    internal byte[] Sources { get; } = new byte[layout.Width * layout.Height * 8];
    internal int ActiveReceivers { get; private set; }
    internal int LastUpdated { get; private set; }
    internal bool IsHealthy(int index) => _surfaces[index] != 0;

    internal bool Update(BoardState board, Func<BoardPosition, TileVisual> at)
    {
        for (int i = 0; i < _surfaces.Length; i++)
        {
            if (!Layout.Participates(i)) continue;
            var position = Layout.Position(i);
            var cell = board.GetCell(position);
            byte code = TerrainCatalog.Damage(cell) == 0 ? TerrainOverflowLayout.SurfaceCode(Layout.Family(i), at(position)) : (byte)0;
            if (_surfaces[i] == code) continue;
            _surfaces[i] = code;
            _dirty[i] = true;
            for (int direction = 0; direction < 8; direction++)
                if (Layout.Neighbor(i, direction) is int neighbor && neighbor >= 0)
                    _dirty[neighbor] = true;
        }

        LastUpdated = 0;
        foreach (int i in Layout.Receivers)
        {
            if (!_dirty[i]) continue;
            LastUpdated++;
            var sources = Sources.AsSpan(i * 8, 8);
            bool hadSources = sources.ContainsAnyExcept((byte)0);
            int mask = Layout.Potential(i).All;
            for (int direction = 0; direction < 8; direction++)
                sources[direction] = IsHealthy(i) && (mask & 1 << direction) != 0 ?
                    _surfaces[Layout.Neighbor(i, direction)] : (byte)0;
            bool hasSources = sources.ContainsAnyExcept((byte)0);
            if (hadSources != hasSources) ActiveReceivers += hasSources ? 1 : -1;
        }
        Array.Clear(_dirty);
        return LastUpdated > 0;
    }

    internal OverflowFamily AtVertex(int index, int corner, TerrainOverflowSettings settings)
    {
        // NW, NE, SE, SW. Only the two meeting sides and the touching diagonal reach this vertex.
        int first = (corner + 3) % 4;
        int diagonal = 4 + (corner + 3) % 4;
        var sources = Sources.AsSpan(index * 8, 8);
        var family = Max(Donor(sources[first]), Donor(sources[corner]));
        if (settings.Diagonals) family = Max(family, Donor(sources[diagonal]));
        return family;

        OverflowFamily Donor(byte code)
        {
            var candidate = (code & 7) switch
            {
                5 or 6 => OverflowFamily.Snow,
                >= 1 and <= 4 => OverflowFamily.Grass,
                _ => OverflowFamily.None,
            };
            return settings.Shows(candidate) ? candidate : OverflowFamily.None;
        }
    }

    internal static OverflowFamily Max(OverflowFamily a, OverflowFamily b) => a > b ? a : b;

    internal ShorelineLayout? ResolveShoreline(WaterLayout water, Func<BoardPosition, TileVisual> at, TerrainOverflowSettings settings)
    {
        int stride = Layout.Width + 1;
        OverflowFamily[]? covered = null;
        foreach (int i in Layout.Receivers)
        {
            if (!IsHealthy(i)) continue;
            var position = Layout.Position(i);
            for (int corner = 0; corner < 4; corner++)
            {
                var family = AtVertex(i, corner, settings);
                if (family == OverflowFamily.None) continue;
                int x = position.X + (corner is 1 or 2 ? 1 : 0);
                int y = position.Y + (corner >= 2 ? 1 : 0);
                if (!(Wet(x - 1, y - 1) || Wet(x, y - 1) || Wet(x - 1, y) || Wet(x, y))) continue;
                covered ??= new OverflowFamily[stride * (Layout.Height + 1)];
                int vertex = y * stride + x;
                covered[vertex] = Max(covered[vertex], family);
            }
        }
        if (covered is null)
        {
            _shorelineVertices = null;
            _shoreline = null;
            return null;
        }
        if (ReferenceEquals(_shorelineWater, water) && _shorelineVertices is { } previous &&
            covered.AsSpan().SequenceEqual(previous)) return _shoreline;
        _shorelineWater = water;
        _shorelineVertices = covered;
        return _shoreline = new ShorelineLayout(water, at, water.DefaultShorelineFamily, (x, y) => covered[y * stride + x] switch
        {
            OverflowFamily.Snow => ShorelineFamily.Snow,
            OverflowFamily.Grass => ShorelineFamily.Grass,
            _ => null,
        });

        bool Wet(int x, int y) => (uint)x < (uint)water.Width && (uint)y < (uint)water.Height &&
            water.At(new(x, y)) is not null;
    }
}
