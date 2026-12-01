#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using CastrumTactics.Domain;

internal enum TileVariant { Original, Weathered }

internal readonly record struct TileVisual(TileVariant Variant, bool NorthRockEdge, bool StoneAccent,
    string? Terrain = null, string? ArtVariant = null, string? Prop = null, bool AuthoredVariant = false,
    TerrainAppearance? Appearance = null, ShorelineFamily? ShorelineGround = null,
    RoofPalette AuthoredRoof = RoofPalette.Automatic, SettlementLook Settlement = default);

internal sealed class BoardVisuals
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private readonly Dictionary<BoardPosition, TileVisual> _tiles;

    private readonly int _seed;
    private readonly int _pool;
    private readonly List<BoardPosition> _snowTiles = [];
    private readonly List<BoardPosition> _sandTiles = [];
    private uint _visualSeed;
    private SnowSettings _snowSettings = SnowSettings.Defaults;
    private SandSettings _sandSettings = SandSettings.Defaults;

    private BoardVisuals(Dictionary<BoardPosition, TileVisual> tiles, int seed = 0, int pool = TerrainCatalog.DefaultPoolVersion)
    {
        _tiles = tiles;
        _seed = seed;
        _pool = pool;
    }

    internal TileVisual At(BoardPosition position) => _tiles.GetValueOrDefault(position);
    internal WaterLayout? Water { get; private set; }
    internal BridgeLayout? Bridges { get; private set; }
    internal ForestLayout? Forest { get; private set; }
    internal TerrainOverflowLayout? Overflow { get; private set; }
    internal string? DisplayName { get; private init; }

    internal static BoardVisuals Resolve(PredefinedMap map, string? source, Action<string> report)
    {
        var visuals = Load(map, source, report) ?? new BoardVisuals([]);
        visuals.ResolveVariation(map.Id, map.Definition.Width, map.Definition.Height, map.Definition.GetTerrain);
        return visuals;
    }

    internal static BoardVisuals Anonymous(BoardState board, Dictionary<BoardPosition, TileVisual>? previewTiles = null)
    {
        var visuals = new BoardVisuals(previewTiles is null ? [] : new(previewTiles));
        if (previewTiles is not null)
        {
            visuals.Water = WaterLayout.Resolve(board.Width, board.Height, visuals.At);
            visuals.Bridges = BridgeLayout.Resolve(board.Width, board.Height, visuals.At);
        }
        visuals.ResolveVariation(FormattableString.Invariant($"board:{board.Width}x{board.Height}"),
            board.Width, board.Height, position => board.GetCell(position).Terrain);
        return visuals;
    }

    private void ResolveVariation(string mapId, int width, int height, Func<BoardPosition, TerrainType> terrainAt)
    {
        uint seed = TerrainVisualRandom.MapSeed(mapId, _seed);
        _visualSeed = seed;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var position = new BoardPosition(x, y);
                TileVisual visual = At(position);
                if (visual.Appearance is not null) continue;
                string type = visual.Terrain ?? TerrainCatalog.DefaultType(terrainAt(position));
                if (SettlementTerrain.IsObject(type))
                {
                    if (visual.Settlement.Object == SettlementObject.None)
                        _tiles[position] = visual with { Settlement = SettlementTerrain.Resolve(visual, seed, position) };
                    continue;
                }
                if (type == "snow")
                {
                    _snowTiles.Add(position);
                    _tiles[position] = visual with
                    {
                        Appearance = SnowTerrain.Resolve(SnowTerrain.DefaultPool, seed, position, visual, SnowSettings.Defaults),
                    };
                    continue;
                }
                if (type == "sand")
                {
                    _sandTiles.Add(position);
                    _tiles[position] = visual with
                    {
                        Appearance = SandTerrain.Resolve(SandTerrain.DefaultPool, seed, position, visual, SandSettings.Defaults),
                    };
                    continue;
                }
                if (TerrainCatalog.VariationPool(type == "forest" ? "grass" : type, _pool) is not { } pool) continue;

                var appearance = type switch
                {
                    "grass" => ResolveGrass(pool, seed, position, visual),
                    "rock" => pool.Select(seed, position, LegacyRockBase(visual)),
                    "forest" => pool.Select(seed, position, suppressAutomaticAccent: true),
                    _ => pool.Select(seed, position),
                };
                _tiles[position] = visual with { Appearance = appearance };
            }
        }
        Forest = ForestLayout.Resolve(width, height, seed, position => ForestLayout.FamilyOf(At(position).Terrain),
            position => terrainAt(position) == TerrainType.Playable);
        Overflow = TerrainOverflowLayout.Resolve(width, height, seed, position =>
            TerrainOverflowLayout.FamilyOf(At(position).Terrain ?? TerrainCatalog.DefaultType(terrainAt(position))));
    }

    internal void SetSnowTuning(SnowSettings settings)
    {
        if (_snowTiles.Count == 0 || _snowSettings == settings) return;
        _snowSettings = settings;
        var pool = settings == SnowSettings.Defaults ? SnowTerrain.DefaultPool : SnowTerrain.CreatePool(settings);
        foreach (var position in _snowTiles)
        {
            var visual = _tiles[position];
            _tiles[position] = visual with { Appearance = SnowTerrain.Resolve(pool, _visualSeed, position, visual, settings) };
        }
    }

    internal void SetSandTuning(SandSettings settings)
    {
        if (_sandTiles.Count == 0 || _sandSettings == settings) return;
        _sandSettings = settings;
        var pool = settings == SandSettings.Defaults ? SandTerrain.DefaultPool : SandTerrain.CreatePool(settings);
        foreach (var position in _sandTiles)
        {
            var visual = _tiles[position];
            _tiles[position] = visual with { Appearance = SandTerrain.Resolve(pool, _visualSeed, position, visual, settings) };
        }
    }

    private static string? LegacyRockBase(TileVisual visual) => (visual.AuthoredVariant ? visual.ArtVariant : null) switch
    {
        "plain" => "rock_01",
        "cluster" => "rock_04",
        _ => null,
    };

    private static TerrainAppearance ResolveGrass(TerrainVisualPool pool, uint seed, BoardPosition position, TileVisual visual)
    {
        // Translate legacy authored names at the presentation boundary.
        string? variant = visual.AuthoredVariant ? visual.ArtVariant : null;
        bool paved = SettlementTerrain.IsPaved(visual);
        string? requested = paved ? null : visual.Prop ?? variant;
        string? accent = requested is "flowers" or "pebbles" ? requested : null;
        bool legacyProp = !paved && visual.Prop is not null && accent is null;
        string? baseId = legacyProp ? "grass_base_01" : variant switch
        {
            "tufts" => "grass_base_02",
            "plain" or "flowers" or "pebbles" => "grass_base_01",
            _ => null,
        };
        var appearance = pool.Select(seed, position, baseId, accent,
            suppressAutomaticAccent: paved || variant is not null || legacyProp || visual.NorthRockEdge || visual.StoneAccent);
        return legacyProp ? appearance with { Accent = TerrainAccentPlacement.Legacy(visual.Prop!) } : appearance;
    }

    internal static BoardVisuals? Load(PredefinedMap map, string? source, Action<string> report)
        => LoadDescriptor(map.Definition, map.Id, source, report, resolveWater: true);

    internal static BoardVisuals? LoadPreview(MapDefinition definition, string mapId, string? source, Action<string> report)
        => LoadDescriptor(definition, mapId, source, report, resolveWater: false);

    private static BoardVisuals? LoadDescriptor(MapDefinition definition, string mapId, string? source, Action<string> report, bool resolveWater)
    {
        if (source is null) return null;

        try
        {
            using var document = JsonDocument.Parse(source);
            RejectDuplicateFields(document.RootElement);
            var descriptor = document.RootElement.Deserialize<Descriptor>(JsonOptions);
            if (descriptor is null || descriptor.Version is not (1 or 2))
                throw new InvalidDataException("Expected visual descriptor version 1 or 2.");
            if (descriptor.Width != definition.Width || descriptor.Height != definition.Height)
                throw new InvalidDataException("Descriptor dimensions differ from the battlefield.");
            int pool = descriptor.VisualPool ?? TerrainCatalog.DefaultPoolVersion;
            if (!TerrainCatalog.HasVisualPoolVersion(pool))
                throw new InvalidDataException($"Unknown terrain visual pool {pool}.");
            if (descriptor.Version == 1 && descriptor.ShorelineGround is not null)
                throw new InvalidDataException("Shoreline ground requires visual descriptor version 2.");
            var shoreline = ReadShoreline(descriptor.ShorelineGround);

            var tiles = new Dictionary<BoardPosition, TileVisual>();
            foreach (Tile? tile in descriptor.Tiles ?? throw new InvalidDataException("Expected a tiles array."))
            {
                if (tile is null) throw new InvalidDataException("A tile entry cannot be null.");
                var position = new BoardPosition(tile.X, tile.Y);
                if (!definition.IsWithinBounds(position))
                    throw new InvalidDataException($"Tile {position} is outside the battlefield.");

                var terrain = definition.GetTerrain(position);
                TileVisual visual = descriptor.Version == 1
                    ? ReadLegacy(tile, terrain, mapId, descriptor.Seed, position)
                    : ReadTerrain(tile, terrain, mapId, descriptor.Seed, position);
                if (!tiles.TryAdd(position, visual))
                    throw new InvalidDataException($"Duplicate tile at {position}.");
            }
            var visuals = new BoardVisuals(tiles, descriptor.Seed, pool)
            {
                DisplayName = string.IsNullOrWhiteSpace(descriptor.DisplayName) ? null : descriptor.DisplayName.Trim(),
            };
            if (resolveWater) visuals.Water = WaterLayout.Resolve(descriptor.Width, descriptor.Height, visuals.At, shoreline);
            visuals.Bridges = BridgeLayout.Resolve(descriptor.Width, descriptor.Height, visuals.At);
            return visuals;
        }
        catch (Exception error) when (error is JsonException or InvalidDataException)
        {
            report($"Visual sidecar for '{mapId}': {error.Message} Using map defaults.");
            return null;
        }
    }

    private static TileVisual ReadLegacy(Tile tile, TerrainType terrain, string mapId, int seed, BoardPosition position)
    {
        string surface = TerrainCatalog.DefaultType(terrain);
        if (tile.Terrain is not null || tile.ShorelineGround is not null || tile.Roof is not null ||
            (tile.Surface is not null && tile.Surface != surface))
            throw new InvalidDataException($"Surface '{tile.Surface}' is unsupported for {position} ({surface} terrain).");

        var variant = tile.Variant switch
        {
            "original" => TileVariant.Original,
            "weathered" => TileVariant.Weathered,
            null => (Hash(mapId, seed, position) >> 31) == 0 ? TileVariant.Original : TileVariant.Weathered,
            _ => throw new InvalidDataException($"Unknown variant '{tile.Variant}' at {position}."),
        };
        bool edge = tile.Transition switch
        {
            null => false,
            "north-rock-edge" => true,
            _ => throw new InvalidDataException($"Unknown transition '{tile.Transition}' at {position}."),
        };
        bool accent = tile.Prop switch
        {
            null => false,
            "stone-accent" => true,
            _ => throw new InvalidDataException($"Unknown prop '{tile.Prop}' at {position}."),
        };
        return new TileVisual(variant, edge, accent);
    }

    private static TileVisual ReadTerrain(Tile tile, TerrainType terrain, string mapId, int seed, BoardPosition position)
    {
        if (tile.Surface is not null || tile.Transition is not null)
            throw new InvalidDataException($"Use terrain and a named orientation variant in version 2 at {position}.");
        string type = tile.Terrain ?? TerrainCatalog.DefaultType(terrain);
        if (!TerrainCatalog.Types.TryGetValue(type, out var entry) || entry.Playable != (terrain == TerrainType.Playable))
            throw new InvalidDataException($"Terrain '{type}' is incompatible with {terrain} at {position}.");
        if (tile.Variant is null && entry.Directional)
            throw new InvalidDataException($"Terrain '{type}' requires an explicit orientation variant at {position}.");
        string? variant = tile.Variant;
        if (variant is null && !WaterLayout.IsRiverOrLake(type) && !SettlementTerrain.IsObject(type))
            variant = entry.Variants[Hash(mapId, seed, position) % entry.Variants.Length];
        if (variant is not null && Array.IndexOf(entry.Variants, variant) < 0)
            throw new InvalidDataException($"Unknown variant '{variant}' for '{type}' at {position}.");
        if (tile.Prop is { } prop && !TerrainCatalog.AllowsProp(type, prop))
            throw new InvalidDataException($"Prop '{prop}' is incompatible with '{type}' at {position}.");
        if (tile.ShorelineGround is not null && !WaterLayout.IsRiverOrLake(type) && type != "bridge")
            throw new InvalidDataException($"Shoreline ground requires water or a bridge at {position}.");
        var roof = tile.Roof is { } name ? SettlementTerrain.ReadRoof(name) : RoofPalette.Automatic;
        if (tile.Roof is not null && (roof == RoofPalette.Automatic || type != "house" || variant == "thatched"))
            throw new InvalidDataException($"Roof '{tile.Roof}' is incompatible with '{type}/{variant}' at {position}.");
        var visual = new TileVisual(TileVariant.Original, false, false, type, variant, tile.Prop, tile.Variant is not null,
            ShorelineGround: ReadShoreline(tile.ShorelineGround), AuthoredRoof: roof);
        return SettlementTerrain.IsObject(type)
            ? visual with { Settlement = SettlementTerrain.Resolve(visual, TerrainVisualRandom.MapSeed(mapId, seed), position) }
            : visual;
    }

    private static ShorelineFamily? ReadShoreline(string? family) => family switch
    {
        null => null,
        "grass" => ShorelineFamily.Grass,
        "snow" => ShorelineFamily.Snow,
        "sand" => ShorelineFamily.Sand,
        _ => throw new InvalidDataException($"Unknown shoreline ground family '{family}'."),
    };

    internal static string? ReadEmbedded(string mapId)
    {
        using var stream = typeof(BoardVisuals).Assembly.GetManifestResourceStream($"CastrumTactics.VisualMaps.{mapId}.json");
        if (stream is null) return null;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static void RejectDuplicateFields(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in element.EnumerateObject())
            {
                if (!names.Add(field.Name)) throw new InvalidDataException($"Duplicate field '{field.Name}'.");
                RejectDuplicateFields(field.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in element.EnumerateArray())
                RejectDuplicateFields(child);
        }
    }

    private static uint Hash(string mapId, int seed, BoardPosition position)
    {
        // FNV-1a over the UTF-8 ID and little-endian 32-bit values. Use the high bit to avoid a parity pattern.
        uint hash = 2166136261;
        foreach (byte value in Encoding.UTF8.GetBytes(mapId))
            hash = unchecked((hash ^ value) * 16777619);
        foreach (int value in new[] { seed, position.X, position.Y })
            for (int shift = 0; shift < 32; shift += 8)
                hash = unchecked((hash ^ (byte)(value >>> shift)) * 16777619);
        return hash;
    }

    private sealed class Descriptor
    {
        public required int Version { get; init; }
        public required int Width { get; init; }
        public required int Height { get; init; }
        public int Seed { get; init; }
        public int? VisualPool { get; init; }
        public string? DisplayName { get; init; }
        public string? ShorelineGround { get; init; }
        public required Tile?[]? Tiles { get; init; }
    }

    private sealed class Tile
    {
        public required int X { get; init; }
        public required int Y { get; init; }
        public string? Surface { get; init; }
        public string? Terrain { get; init; }
        public string? Variant { get; init; }
        public string? Transition { get; init; }
        public string? Prop { get; init; }
        public string? ShorelineGround { get; init; }
        public string? Roof { get; init; }
    }
}
