using CastrumTactics.Domain;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class SnowTerrainTests
{
    [Fact]
    public void DefaultPoolPicksTwoBalancedBasesAndFourWeightedAccents()
    {
        var observed = Sample(SnowSettings.Defaults).ToArray();
        Assert.Equal(observed, Sample(SnowSettings.Defaults).ToArray());
        AssertCount(null, 6800, 7200);
        AssertCount("snow-pebbles", 850, 1150);
        AssertCount("dry-grass", 850, 1150);
        AssertCount("ice", 400, 600);
        AssertCount("snow-branch", 400, 600);
        Assert.InRange(observed.Count(tile => tile.Base.Id == SnowTerrain.Mounds), 3300, 3700);
        Assert.All(observed.Where(tile => tile.Accent.HasValue), tile => Assert.Equal(SnowTerrain.Plain, tile.Base.Id));

        void AssertCount(string? accent, int min, int max) =>
            Assert.InRange(observed.Count(tile => tile.Accent?.Id == accent), min, max);
    }

    [Fact]
    public void TuningNormalizesWeightsAndUsesIndependentStablePlacementChannels()
    {
        var settings = SnowSettings.Defaults with { AccentChance = 100, Pebbles = 0, Grass = 0, Ice = 100, Branch = 0 };
        var before = Sample(settings).ToArray();
        var after = Sample(settings with { Size = 1.5f, Position = .5f, Mirror = false }).ToArray();
        Assert.All(before, tile => Assert.Equal("ice", tile.Accent?.Id));
        var normal = Sample(SnowSettings.Defaults).ToArray();
        var changedWeights = Sample(SnowSettings.Defaults with { Pebbles = 88, Branch = 1 }).ToArray();
        Assert.Equal(normal.Select(tile => tile.Accent.HasValue), changedWeights.Select(tile => tile.Accent.HasValue));
        Assert.Equal(normal.Select(tile => tile.Base.Id), changedWeights.Select(tile => tile.Base.Id));
        for (int i = 0; i < before.Length; i++)
        {
            var original = before[i].Accent!.Value;
            var enlarged = after[i].Accent!.Value;
            Assert.Equal(original.Scale, enlarged.Scale);
            Assert.InRange(enlarged.Width, .48f * 1.5f * .65f, .48f * 1.5f);
            Assert.InRange(enlarged.CenterX, enlarged.Width / 2, 1 - enlarged.Width / 2);
            Assert.InRange(enlarged.CenterY, enlarged.Height / 2, 1 - enlarged.Height / 2);
            Assert.False(enlarged.Mirror);
        }
        Assert.All(Sample(settings with { Accents = false, MoundWeight = 100 }), tile =>
        {
            Assert.Null(tile.Accent);
            Assert.Equal(SnowTerrain.Mounds, tile.Base.Id);
        });
        Assert.All(Sample(settings with { Ice = 0, Mounds = false }), tile =>
        {
            Assert.Null(tile.Accent);
            Assert.Equal(SnowTerrain.Plain, tile.Base.Id);
        });
    }

    [Theory]
    [InlineData("crag-cross", "Crag Cross", "Frostcrag Cross", 5, 7, 3, 8)]
    [InlineData("pale-flintmoor", "Pale Flintmoor", "Winter Flintmoor", 12, 12, 12, 16)]
    public void ConvertedMapsKeepCanonicalGeometryAndCompleteDryWinterDescriptors(string id, string original, string winter,
        int width, int height, int starts, int blocked)
    {
        var map = PredefinedMapCatalog.BuiltIn.Get(id);
        Assert.Equal(original, map.Name);
        var definition = map.Definition;
        Assert.Equal((width, height, starts), (definition.Width, definition.Height, definition.StartingPositions.Count));
        string? source = BoardVisuals.ReadEmbedded(id);
        var preview = Assert.IsType<BoardVisuals>(BoardVisuals.LoadPreview(definition, id, source, Assert.Fail));
        var visuals = BoardVisuals.Resolve(map, source, Assert.Fail);
        Assert.Equal(winter, visuals.DisplayName);
        Assert.Equal(winter, preview.DisplayName);
        Assert.Null(visuals.Water);
        Assert.Null(preview.Forest);
        Assert.NotNull(visuals.Forest);
        int count = 0;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                BoardPosition tile = new(x, y);
                var visual = visuals.At(tile);
                if (definition.GetTerrain(tile) == TerrainType.Playable)
                    Assert.Equal("snow", visual.Terrain);
                else
                {
                    count++;
                    Assert.Contains(visual.Terrain, new[] { "snow-forest", "snow-mountain" });
                }
                Assert.Null(preview.At(tile).Appearance);
            }
        Assert.Equal(blocked, count);
    }

    [Fact]
    public void AuthoredSnowPropsResolveToProductionTexturesAndStayHiddenWhenDisabled()
    {
        var map = PredefinedMapCatalog.BuiltIn.Get("open-meadow");
        var props = new[]
        {
            (Prop: "pebbles", Artwork: "accent_snow_pebbles.png"),
            (Prop: "snow-pebbles", Artwork: "accent_snow_pebbles.png"),
            (Prop: "dry-grass", Artwork: "accent_dry_grass.png"),
            (Prop: "ice", Artwork: "accent_ice.png"),
            (Prop: "snow-branch", Artwork: "accent_snow_branch.png"),
        };
        var tiles = props.Select((item, x) => new { x, y = 1, terrain = "snow", variant = "plain", prop = item.Prop });
        string source = System.Text.Json.JsonSerializer.Serialize(new { version = 2, width = 6, height = 5, tiles });
        var visuals = BoardVisuals.Resolve(map, source, Assert.Fail);
        var positions = Enumerable.Range(0, props.Length).Select(x => new BoardPosition(x, 1)).ToArray();
        var before = positions.Select(position => BoardTerrainArt.ResolveAccent(visuals.At(position))).ToArray();
        for (int x = 0; x < props.Length; x++)
            Assert.Equal(TerrainCatalog.AssetDirectory + props[x].Artwork, before[x]?.Texture);

        visuals.SetSnowTuning(SnowSettings.Defaults with { Accents = false });
        foreach (var position in positions)
        {
            var visual = visuals.At(position);
            Assert.NotNull(visual.Appearance);
            Assert.NotNull(visual.Prop);
            Assert.Null(BoardTerrainArt.ResolveAccent(visual));
        }

        visuals.SetSnowTuning(SnowSettings.Defaults);
        Assert.Equal(before, positions.Select(position => BoardTerrainArt.ResolveAccent(visuals.At(position))).ToArray());
    }

    [Fact]
    public void LegacySnowDescriptorsAndSharedDamageUseApprovedTextures()
    {
        var map = PredefinedMapCatalog.BuiltIn.Get("great-divide");
        const string source = """
            {"version":2,"width":12,"height":12,"tiles":[
              {"x":3,"y":9,"terrain":"snow","variant":"plain","prop":"pebbles"},
              {"x":6,"y":7,"terrain":"snow-mountain","variant":"ridge"},
              {"x":6,"y":8,"terrain":"snow-forest","variant":"cluster"}
            ]}
            """;
        var visuals = BoardVisuals.Resolve(map, source, Assert.Fail);
        var snow = visuals.At(new(3, 9));
        Assert.Equal("snow-pebbles", snow.Appearance?.Accent?.Id);
        Assert.Equal(SnowTerrain.PlainTexture, BoardTerrainArt.SurfaceFor("snow", 0, snow).Texture);
        for (int damage = 1; damage <= 3; damage++)
        {
            Assert.Equal((BoardTerrainArt.GrassDamageTextures[damage - 1], false, false),
                BoardTerrainArt.SurfaceFor("snow", damage, snow));
            Assert.Null(BoardTerrainArt.SurfaceFor("bridge", damage, default).Texture);
        }
        Assert.EndsWith("mountain_snow_01.png", BoardTerrainArt.SurfaceFor("snow-mountain", 0, visuals.At(new(6, 7))).Texture);
        Assert.Equal(SnowTerrain.PlainTexture, BoardTerrainArt.SurfaceFor("snow-forest", 0, visuals.At(new(6, 8))).Texture);
        visuals.SetSnowTuning(SnowSettings.Defaults with { Accents = false });
        Assert.Null(visuals.At(new(3, 9)).Appearance?.Accent);
        visuals.SetSnowTuning(SnowSettings.Defaults);
        Assert.Equal(snow, visuals.At(new(3, 9)));
    }

    private static IEnumerable<TerrainAppearance> Sample(SnowSettings settings)
    {
        var pool = SnowTerrain.CreatePool(settings);
        uint seed = TerrainVisualRandom.MapSeed("snow-distribution", 27);
        for (int y = 0; y < 100; y++)
            for (int x = 0; x < 100; x++)
                yield return SnowTerrain.Resolve(pool, seed, new(x, y), default, settings);
    }
}
