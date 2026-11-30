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

internal enum ForestFamily { None, Ordinary, Snow }

internal readonly record struct ForestPlacement(int X, int Y, bool Connecting, ForestFamily Family = ForestFamily.Ordinary)
{
    internal Vector2 Center => new(X / (float)ForestLayout.Units, Y / (float)ForestLayout.Units);
}

internal readonly record struct ForestTree(ForestPlacement Placement, Rect2 Footprint, float GroundY, bool Mirror);
internal readonly record struct ForestArtGeometry(Vector2 Size, Vector2 Ground);

internal sealed class ForestLayout
{
    internal const int Units = 1000;
    private const int Half = Units / 2;
    private static readonly uint PrimaryHash = TerrainVisualRandom.HashText("forest-primary");
    private static readonly uint ConnectingHash = TerrainVisualRandom.HashText("forest-connecting");
    private readonly (BoardPosition Position, ForestFamily Family)[] _primaries;
    private readonly (int X, int Y, int Dx, int Dy, ForestFamily Family)[] _connectors;
    private readonly uint _seed;
    internal Vector2 Extent { get; }
    internal IReadOnlyList<BoardPosition> Tiles { get; }

    private ForestLayout(int width, int height, List<(BoardPosition, ForestFamily)> tiles,
        List<(int, int, int, int, ForestFamily)> connectors, uint seed)
    {
        Extent = new Vector2(width, height);
        _primaries = tiles.ToArray();
        Tiles = _primaries.Select(tile => tile.Position).ToArray();
        _connectors = connectors.ToArray();
        _seed = seed;
    }

    internal static ForestFamily FamilyOf(string? terrain) => terrain switch
    {
        "forest" => ForestFamily.Ordinary,
        "snow-forest" => ForestFamily.Snow,
        _ => ForestFamily.None,
    };

    internal static ForestLayout? Resolve(int width, int height, uint seed, Func<BoardPosition, ForestFamily> forest,
        Func<BoardPosition, bool> passable)
    {
        var tiles = new List<(BoardPosition, ForestFamily)>();
        var connectors = new List<(int, int, int, int, ForestFamily)>();
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                var tile = new BoardPosition(x, y);
                var family = forest(tile);
                if (family == ForestFamily.None) continue;
                tiles.Add((tile, family));
                // Examine only the east and south neighbor so each shared edge contributes once.
                if (x + 1 < width && forest(new(x + 1, y)) == family)
                {
                    AddConnector((x + 1) * Units, y * Units + Half, 0, -1, new(x, y - 1), new(x + 1, y - 1), family);
                    AddConnector((x + 1) * Units, y * Units + Half, 0, 1, new(x, y + 1), new(x + 1, y + 1), family);
                }
                if (y + 1 < height && forest(new(x, y + 1)) == family)
                {
                    AddConnector(x * Units + Half, (y + 1) * Units, -1, 0, new(x - 1, y), new(x - 1, y + 1), family);
                    AddConnector(x * Units + Half, (y + 1) * Units, 1, 0, new(x + 1, y), new(x + 1, y + 1), family);
                }
            }
        return tiles.Count > 0 ? new ForestLayout(width, height, tiles, connectors, seed) : null;

        void AddConnector(int x, int y, int dx, int dy, BoardPosition first, BoardPosition second, ForestFamily family)
        {
            // Check both other squares at the corner, even when tuning moves the tree inward.
            if (SupportsConnector(first) && SupportsConnector(second))
                connectors.Add((x, y, dx, dy, family));
        }

        bool SupportsConnector(BoardPosition tile) =>
            tile.X >= 0 && tile.X < width && tile.Y >= 0 && tile.Y < height &&
            (passable(tile) || forest(tile) != ForestFamily.None);
    }

    internal ForestTree[] Place(ForestSettings settings, ForestArtGeometry ordinary, ForestArtGeometry snowy)
    {
        if (!settings.Enabled) return [];
        var placements = new List<ForestPlacement>(Tiles.Count + _connectors.Length);
        foreach (var (tile, family) in _primaries)
            placements.Add(new(tile.X * Units + Half, tile.Y * Units + Half, false, family));
        if (settings.Connections)
        {
            int offset = (int)MathF.Round(Math.Clamp(settings.Offset, 0f, 0.5f) * Units);
            var connections = new HashSet<(int X, int Y)>();
            foreach (var (x, y, dx, dy, family) in _connectors)
            {
                var center = (X: x + dx * offset, Y: y + dy * offset);
                // At a shared intersection the first eligible pair in board order owns the tree.
                if (connections.Add(center)) placements.Add(new(center.X, center.Y, true, family));
            }
        }

        return placements.Select(PlaceTree).OrderBy(tree => tree.GroundY).ThenBy(tree => tree.Placement.X)
            .ThenBy(tree => tree.Placement.Y).ThenBy(tree => tree.Placement.Connecting).ToArray();

        ForestTree PlaceTree(ForestPlacement placement)
        {
            var (textureSize, ground) = placement.Family == ForestFamily.Snow ? snowy : ordinary;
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
