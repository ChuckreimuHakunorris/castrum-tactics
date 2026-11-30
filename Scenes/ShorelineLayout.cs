#nullable enable

using System;
using CastrumTactics.Domain;

internal enum ShorelineFamily { Grass, Snow, Sand }
internal enum ShorelineView { Normal, GroundMask, WaterCoverage, GroundFamily }

internal readonly record struct ShorelineSettings(bool Enabled, ShorelineFamily? Family, ShorelineView View, float Transition)
{
    internal static readonly ShorelineSettings Defaults = new(true, null, ShorelineView.Normal, 0.23f);
}

internal readonly record struct ShorelineWeights(byte North, byte East, byte South, byte West,
    byte NorthWest, byte NorthEast, byte SouthEast, byte SouthWest)
{
    internal float SnowAt(float x, float y, float transition)
    {
        // The edge and vertex values are shared. Only the interior interpolant belongs to the tile.
        bool left = x < 0.5f, top = y < 0.5f;
        float dx = left ? x : 1 - x, dy = top ? y : 1 - y;
        float horizontal = 1 - Smooth(0.04f, transition, dx);
        float vertical = 1 - Smooth(0.04f, transition, dy);
        int corner = top ? left ? NorthWest : NorthEast : left ? SouthWest : SouthEast;
        int sideX = left ? West : East, sideY = top ? North : South;
        // Keep opposing banks independent through the mask's entire edge strip.
        float nearest = Lerp(sideY, sideX, Smooth(-0.08f, 0.08f, dy - dx));
        float interior = Smooth(0.23f, 0.40f, dx) * Smooth(0.23f, 0.40f, dy);
        float middle = Lerp(nearest, (North + East + South + West) * 0.25f, interior);
        return (Lerp(Lerp(middle, sideX, horizontal), Lerp(sideY, corner, horizontal), vertical)) / 255;

        static float Smooth(float low, float high, float value)
        {
            float t = Math.Clamp((value - low) / (high - low), 0, 1);
            return t * t * (3 - 2 * t);
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }

    internal void Write(Span<byte> pixels)
    {
        pixels[0] = North;
        pixels[1] = East;
        pixels[2] = South;
        pixels[3] = West;
        pixels[4] = NorthWest;
        pixels[5] = NorthEast;
        pixels[6] = SouthEast;
        pixels[7] = SouthWest;
    }
}

internal sealed class ShorelineLayout
{
    private readonly ShorelineWeights[,] _tiles;

    internal ShorelineLayout(WaterLayout water, Func<BoardPosition, TileVisual> at, ShorelineFamily? defaultFamily)
    {
        int width = water.Width, height = water.Height;
        _tiles = new ShorelineWeights[height, width];
        var vertices = new byte[height + 1, width + 1];
        var horizontal = new byte[height + 1, width];
        var vertical = new byte[height, width + 1];
        var mapLand = new Votes();
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (Land(new(x, y)) is { } land) mapLand.Add(land);
        byte fallback = defaultFamily is { } family ? PaletteWeight(family) : mapLand.AllSnow ? byte.MaxValue : (byte)0;

        for (int y = 0; y <= height; y++)
        {
            for (int x = 0; x <= width; x++)
            {
                var authored = new Votes();
                var adjacent = new Votes();
                for (int dy = -1; dy <= 0; dy++)
                {
                    for (int dx = -1; dx <= 0; dx++)
                    {
                        var position = new BoardPosition(x + dx, y + dy);
                        authored.Add(Override(position));
                        adjacent.Add(Land(position));
                    }
                }
                if (authored.Weight is { } selected)
                {
                    vertices[y, x] = selected;
                    continue;
                }

                // Extend nearby land when every incident cell is wet or outside the board.
                if (adjacent.Weight is null)
                    for (int dy = -2; dy <= 1; dy++)
                        for (int dx = -2; dx <= 1; dx++)
                            adjacent.Add(Land(new(x + dx, y + dy)));
                vertices[y, x] = adjacent.Weight ?? fallback;
            }
        }

        for (int y = 0; y <= height; y++)
            for (int x = 0; x < width; x++)
                horizontal[y, x] = Edge(new(x, y - 1), new(x, y), vertices[y, x], vertices[y, x + 1]);
        for (int y = 0; y < height; y++)
            for (int x = 0; x <= width; x++)
                vertical[y, x] = Edge(new(x - 1, y), new(x, y), vertices[y, x], vertices[y + 1, x]);

        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (water.At(new(x, y)) is not null)
                    _tiles[y, x] = new(horizontal[y, x], vertical[y, x + 1], horizontal[y + 1, x], vertical[y, x],
                        vertices[y, x], vertices[y, x + 1], vertices[y + 1, x + 1], vertices[y + 1, x]);

        byte Edge(BoardPosition a, BoardPosition b, byte start, byte end)
        {
            var overrides = new Votes();
            overrides.Add(Override(a));
            overrides.Add(Override(b));
            return overrides.Weight ?? Land(a) ?? Land(b) ?? (byte)((start + end + 1) / 2);
        }

        byte? Land(BoardPosition position) => InBounds(position) && water.At(position) is null
            ? PaletteWeight(FamilyOf(at(position).Terrain)) : null;
        byte? Override(BoardPosition position) => InBounds(position) && water.At(position) is not null &&
            at(position).ShorelineGround is { } authored ? PaletteWeight(authored) : null;
        bool InBounds(BoardPosition position) => (uint)position.X < (uint)width && (uint)position.Y < (uint)height;
    }

    internal ShorelineWeights At(int x, int y) => _tiles[y, x];

    internal static ShorelineFamily FamilyOf(string? terrain) => terrain switch
    {
        "snow" or "snow-forest" or "snow-mountain" => ShorelineFamily.Snow,
        "sand" => ShorelineFamily.Sand,
        _ => ShorelineFamily.Grass,
    };

    // Sand has no approved palette texture yet. It shares the compatible grass entry.
    internal static byte PaletteWeight(ShorelineFamily family) => family == ShorelineFamily.Snow ? byte.MaxValue : (byte)0;

    private struct Votes
    {
        private int _sum, _count;
        internal readonly bool AllSnow => _count > 0 && _sum == _count * 255;
        internal readonly byte? Weight => _count == 0 ? null : (byte)((_sum + _count / 2) / _count);

        internal void Add(byte? weight)
        {
            if (weight is not { } value) return;
            _sum += value;
            _count++;
        }
    }
}
