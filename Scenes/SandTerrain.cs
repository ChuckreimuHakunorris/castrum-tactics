#nullable enable

using CastrumTactics.Domain;

internal enum SandBase { Automatic, Standard, Dunes }

internal readonly record struct SandSettings(SandBase Base, bool Accents, int Density, bool Pebbles, bool Grass, bool Cacti, bool Bones)
{
    internal static readonly SandSettings Defaults = new(SandBase.Automatic, true, 25, true, true, true, true);
}

internal static class SandTerrain
{
    internal const string Standard = "sand_base_01";
    internal const string Dunes = "sand_base_02";
    internal const string PlainTexture = TerrainCatalog.AssetDirectory + Standard + ".png";
    internal const string DuneTexture = TerrainCatalog.AssetDirectory + Dunes + ".png";
    internal static readonly TerrainVisualPool DefaultPool = CreatePool(SandSettings.Defaults);

    internal static TerrainVisualPool CreatePool(SandSettings settings)
    {
        int chance = settings.Accents ? settings.Density : 0;
        int pebbles = settings.Pebbles ? 10 : 0, grass = settings.Grass ? 7 : 0;
        int cacti = settings.Cacti ? 6 : 0, bones = settings.Bones ? 2 : 0;
        int total = pebbles + grass + cacti + bones;
        return new("sand", total == 0 ? 1 : (100 - chance) * total,
            [new(Standard, PlainTexture, AllowsAccent: true), new(Dunes, DuneTexture)],
            [Accent("sandstone-pebbles", "accent_sandstone_pebbles", pebbles, .38f, 86f / 128),
             Accent("dry-grass", "accent_dry_grass_desert", grass, .30f, 96f / 128),
             Accent("cacti", "accent_cacti", cacti, .40f, 121f / 128),
             Accent("weathered-bones", "accent_weathered_bones", bones, .48f, 88f / 128)]);

        TerrainAccentOption Accent(string id, string art, int weight, float width, float aspect) =>
            new(id, TerrainCatalog.AssetDirectory + art + ".png", chance * weight, [Standard],
                width, aspect, .65f, 1, .2f, .2f, true);
    }

    internal static TerrainAppearance Resolve(TerrainVisualPool pool, uint seed, BoardPosition position,
        TileVisual visual, SandSettings settings)
    {
        string? authored = visual.AuthoredVariant ? visual.ArtVariant : null;
        string? requested = visual.Prop ?? (authored == "pebbles" ? "sandstone-pebbles" : null);
        if (requested == "pebbles") requested = "sandstone-pebbles";
        string? ground = settings.Base switch
        {
            SandBase.Standard => Standard,
            SandBase.Dunes => Dunes,
            _ => authored switch { "plain" or "pebbles" => Standard, "dunes" => Dunes, _ => null },
        };
        bool showRequested = ground != Dunes && settings.Accents && (requested switch
        {
            "sandstone-pebbles" => settings.Pebbles,
            "dry-grass" => settings.Grass,
            "cacti" => settings.Cacti,
            "weathered-bones" => settings.Bones,
            _ => false,
        });
        return pool.Select(seed, position, ground, showRequested ? requested : null,
            suppressAutomaticAccent: authored is not null || requested is not null);
    }
}
