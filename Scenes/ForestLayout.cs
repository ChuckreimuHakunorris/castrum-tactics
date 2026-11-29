#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using CastrumTactics.Domain;
using Godot;

internal readonly record struct ForestSettings(bool Enabled, bool Connections, float PrimarySize, float ConnectingSize,
    float Offset, float Variation, bool Mirror, bool Markers, bool Boundaries)
{
    internal static readonly ForestSettings Defaults = new(true, true, 0.95f, 0.95f, 0.5f, 0f, false, false, false);
}

internal readonly record struct ForestPlacement(int X, int Y, bool Connecting)
{
    internal Vector2 Center => new(X / (float)ForestLayout.Units, Y / (float)ForestLayout.Units);
}

internal readonly record struct ForestTree(ForestPlacement Placement, Rect2 Footprint, float GroundY, bool Mirror);

internal sealed class ForestLayout
{
    internal const int Units = 1000;
    private const int Half = Units / 2;
    private static readonly uint PrimaryHash = TerrainVisualRandom.HashText("forest-primary");
    private static readonly uint ConnectingHash = TerrainVisualRandom.HashText("forest-connecting");
    private readonly (int X, int Y, bool Horizontal)[] _pairs;
    private readonly uint _seed;
    internal Vector2 Extent { get; }
    internal IReadOnlyList<BoardPosition> Tiles { get; }

    private ForestLayout(int width, int height, List<BoardPosition> tiles, List<(int, int, bool)> pairs, uint seed)
    {
        Extent = new Vector2(width, height);
        Tiles = tiles.ToArray();
        _pairs = pairs.ToArray();
        _seed = seed;
    }

    internal static ForestLayout? Resolve(int width, int height, uint seed, Func<BoardPosition, bool> forest)
    {
        var tiles = new List<BoardPosition>();
        var pairs = new List<(int, int, bool)>();
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var tile = new BoardPosition(x, y);
                if (!forest(tile)) continue;
                tiles.Add(tile);
                // Examine only the east and south neighbor so each shared edge contributes once.
                if (x + 1 < width && forest(new(x + 1, y))) pairs.Add(((x + 1) * Units, y * Units + Half, true));
                if (y + 1 < height && forest(new(x, y + 1))) pairs.Add((x * Units + Half, (y + 1) * Units, false));
            }
        return tiles.Count > 0 ? new ForestLayout(width, height, tiles, pairs, seed) : null;
    }

    internal ForestTree[] Place(ForestSettings settings, Vector2 textureSize, Vector2 ground)
    {
        if (!settings.Enabled) return [];
        var placements = new List<ForestPlacement>(Tiles.Count + _pairs.Length * 2);
        foreach (var tile in Tiles) placements.Add(new(tile.X * Units + Half, tile.Y * Units + Half, false));
        if (settings.Connections)
        {
            int offset = (int)MathF.Round(Math.Clamp(settings.Offset, 0f, 0.5f) * Units);
            var connections = new HashSet<ForestPlacement>();
            foreach (var (x, y, horizontal) in _pairs)
            {
                int dx = horizontal ? 0 : offset, dy = horizontal ? offset : 0;
                connections.Add(new(x - dx, y - dy, true));
                connections.Add(new(x + dx, y + dy, true));
            }
            placements.AddRange(connections);
        }

        return placements.Select(PlaceTree).OrderBy(tree => tree.GroundY).ThenBy(tree => tree.Placement.X)
            .ThenBy(tree => tree.Placement.Y).ThenBy(tree => tree.Placement.Connecting).ToArray();

        ForestTree PlaceTree(ForestPlacement placement)
        {
            float nominal = placement.Connecting ? settings.ConnectingSize : settings.PrimarySize;
            Vector2 normalSize = textureSize * (nominal / Math.Max(textureSize.X, textureSize.Y));
            uint identity = TerrainVisualRandom.Tile(_seed, new(placement.X, placement.Y),
                placement.Connecting ? ConnectingHash : PrimaryHash);
            float variation = settings.Variation * (2 * TerrainVisualRandom.Unit(identity, TerrainRandomChannel.Scale) - 1);
            bool mirror = settings.Mirror && TerrainVisualRandom.Unit(identity, TerrainRandomChannel.Mirror) < 0.5f;
            Vector2 size = normalSize * (1 + variation);
            // Keep the bottom of the trunk anchored while optional variations change the silhouette.
            Vector2 contact = placement.Center + (ground - Vector2.One / 2) * normalSize;
            Vector2 pivot = mirror ? new Vector2(1 - ground.X, ground.Y) : ground;
            return new(placement, new Rect2(contact - pivot * size, size), contact.Y, mirror);
        }
    }
}
