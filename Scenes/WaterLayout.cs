#nullable enable

using System;
using System.Collections.Generic;
using CastrumTactics.Domain;

internal readonly record struct WaterShape(int Shore, int Inner)
{
    // Atlas order is identical to scripts/art/build-water.py.
    internal static IReadOnlyList<WaterShape> Atlas { get; } = BuildAtlas();
    internal int AtlasIndex => Indices[(Shore << 4) | Inner];
    private static readonly int[] Indices = BuildIndices();

    private static List<WaterShape> BuildAtlas()
    {
        var shapes = new List<WaterShape>(47);
        for (int shore = 0; shore < 16; shore++)
        {
            int allowed = 0;
            for (int i = 0; i < 4; i++)
                if ((shore & ((1 << i) | (1 << ((i + 1) % 4)))) == 0) allowed |= 1 << i;
            for (int inner = 0; inner < 16; inner++)
                if ((inner & ~allowed) == 0) shapes.Add(new(shore, inner));
        }
        return shapes;
    }

    private static int[] BuildIndices()
    {
        var lookup = new int[256];
        for (int i = 0; i < Atlas.Count; i++) lookup[(Atlas[i].Shore << 4) | Atlas[i].Inner] = i;
        return lookup;
    }
}

internal readonly record struct WaterTile(BoardPosition Position, WaterShape Shape, bool Bridge);

internal sealed class WaterLayout
{
    private enum WaterKind { Dry, Water, Bridge }
    private static readonly BoardPosition[] Sides = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0)];
    private readonly WaterTile?[,] _tiles;

    private WaterLayout(int width, int height, WaterKind[,] kinds, Func<BoardPosition, TileVisual> visualAt,
        ShorelineFamily? defaultFamily)
    {
        Width = width;
        Height = height;
        _tiles = new WaterTile?[height, width];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var center = new BoardPosition(x, y);
                WaterKind kind = kinds[y, x];
                if (kind == WaterKind.Dry) continue;
                int shore = 0, inner = 0;
                for (int i = 0; i < Sides.Length; i++)
                {
                    var side = Add(center, Sides[i]);
                    if (!IsWet(side))
                    {
                        shore |= 1 << i;
                        continue;
                    }
                    int next = (i + 1) % Sides.Length;
                    var other = Add(center, Sides[next]);
                    if (!IsWet(other)) continue;
                    var diagonal = Add(side, Sides[next]);
                    if (!IsWet(diagonal)) inner |= 1 << i;
                }
                _tiles[y, x] = new(center, new(shore, inner), kind == WaterKind.Bridge);
            }
        }

        DefaultShorelineFamily = defaultFamily;
        Shoreline = new(this, visualAt, defaultFamily);

        // Water continues off the board and treats the surface beneath a deck as open in every direction.
        bool IsWet(BoardPosition p) => (uint)p.X >= (uint)width || (uint)p.Y >= (uint)height || kinds[p.Y, p.X] != WaterKind.Dry;
    }

    internal int Width { get; }
    internal int Height { get; }
    internal ShorelineLayout Shoreline { get; }
    internal ShorelineFamily? DefaultShorelineFamily { get; }
    internal WaterTile? At(BoardPosition p) => _tiles[p.Y, p.X];

    internal static bool IsRiverOrLake(string? terrain) => terrain is "river" or "lake";

    internal static WaterLayout? Resolve(int width, int height, Func<BoardPosition, TileVisual> at,
        ShorelineFamily? defaultFamily = null)
    {
        WaterKind[,]? kinds = null;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var visual = at(new(x, y));
                WaterKind kind = visual.Terrain switch
                {
                    "river" or "lake" => WaterKind.Water,
                    "bridge" => WaterKind.Bridge,
                    _ => WaterKind.Dry,
                };
                if (kind == WaterKind.Dry) continue;
                kinds ??= new WaterKind[height, width];
                kinds[y, x] = kind;
            }
        }
        return kinds is null ? null : new WaterLayout(width, height, kinds, at, defaultFamily);
    }

    private static BoardPosition Add(BoardPosition a, BoardPosition b) => new(a.X + b.X, a.Y + b.Y);
}
