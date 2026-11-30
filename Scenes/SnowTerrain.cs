#nullable enable

using CastrumTactics.Domain;

internal readonly record struct SnowSettings(bool Accents, bool Mounds, int MoundWeight, int AccentChance,
    int Pebbles, int Grass, int Ice, int Branch, float Size, float Position, bool Mirror)
{
    internal static readonly SnowSettings Defaults = new(true, true, 50, 30, 10, 10, 5, 5, 1, .2f, true);
}

internal static class SnowTerrain
{
    internal const string Plain = "snow_base_01";
    internal const string Mounds = "snow_base_02";
    internal const string PlainTexture = TerrainCatalog.AssetDirectory + Plain + ".png";
    internal static readonly TerrainVisualPool DefaultPool = CreatePool(SnowSettings.Defaults);

    internal static TerrainVisualPool CreatePool(SnowSettings settings)
    {
        int chance = settings.Accents ? settings.AccentChance : 0;
        int total = settings.Pebbles + settings.Grass + settings.Ice + settings.Branch;
        int moundWeight = settings.Mounds ? settings.MoundWeight : 0;
        return new TerrainVisualPool("snow", total == 0 ? 1 : (100 - chance) * total,
            [new(Plain, PlainTexture, 100 - moundWeight, AllowsAccent: true),
             new(Mounds, TerrainCatalog.AssetDirectory + Mounds + ".png", moundWeight)],
            [Accent("snow-pebbles", "accent_snow_pebbles", settings.Pebbles, .38f, 79f / 128),
             Accent("dry-grass", "accent_dry_grass", settings.Grass, .30f, 128f / 126),
             Accent("ice", "accent_ice", settings.Ice, .48f, 85f / 128),
             Accent("snow-branch", "accent_snow_branch", settings.Branch, .45f, 66f / 128)]);

        TerrainAccentOption Accent(string id, string art, int weight, float width, float aspect) =>
            new(id, TerrainCatalog.AssetDirectory + art + ".png", chance * weight, [Plain],
                width * settings.Size, aspect, .65f, 1, settings.Position, settings.Position, settings.Mirror);
    }

    internal static TerrainAppearance Resolve(TerrainVisualPool pool, uint seed, BoardPosition position,
        TileVisual visual, SnowSettings settings)
    {
        string? authored = visual.AuthoredVariant ? visual.ArtVariant : null;
        string? requested = visual.Prop ?? (authored == "pebbles" ? "snow-pebbles" : null);
        if (requested == "pebbles") requested = "snow-pebbles";
        string? ground = authored switch
        {
            "mounds" when settings.Mounds => Mounds,
            "plain" or "pebbles" or "mounds" => Plain,
            _ => null,
        };
        return pool.Select(seed, position, ground, settings.Accents ? requested : null,
            suppressAutomaticAccent: authored is not null || requested is not null);
    }
}
