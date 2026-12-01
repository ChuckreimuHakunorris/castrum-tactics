using CastrumTactics.Domain;
using CastrumTactics.RenderingBenchmarks;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class SandTerrainTests
{
    [Fact]
    public void SeededAppearanceBalancesUnadornedBasesAndKeepsAccentsInsideTheirTile()
    {
        var seed = TerrainVisualRandom.MapSeed("desert-review", 29);
        var pool = SandTerrain.DefaultPool;
        var observations = Enumerable.Range(0, 10000).Select(index => Sample(index)).ToArray();
        Assert.Equal(observations, Enumerable.Range(0, 10000).Select(Sample).ToArray());
        Assert.InRange(observations.Count(tile => tile.Base.Id == SandTerrain.Dunes), 3550, 3950);
        Count(null, 7250, 7750);
        Count("sandstone-pebbles", 850, 1150);
        Count("dry-grass", 560, 840);
        Count("cacti", 470, 730);
        Count("weathered-bones", 140, 260);
        foreach (var tile in observations.Where(tile => tile.Accent.HasValue))
        {
            var accent = tile.Accent!.Value;
            Assert.Equal(SandTerrain.Standard, tile.Base.Id);
            Assert.InRange(accent.CenterX, accent.Width / 2, 1 - accent.Width / 2);
            Assert.InRange(accent.CenterY, accent.Height / 2, 1 - accent.Height / 2);
        }

        TerrainAppearance Sample(int index) => pool.Select(seed, new(index % 100, index / 100));
        void Count(string? accent, int low, int high) =>
            Assert.InRange(observations.Count(tile => tile.Accent?.Id == accent), low, high);
    }

    [Fact]
    public void AuthoredSandDescriptorsAndDamageUseTheExistingPresentationRules()
    {
        var (state, visuals) = ShorelineReviewFixtures.Create("desert-accents");
        Assert.Equal("sandstone-pebbles", visuals.At(new(1, 1)).Appearance?.Accent?.Id);
        Assert.Equal("dry-grass", visuals.At(new(2, 1)).Appearance?.Accent?.Id);
        Assert.EndsWith("accent_dry_grass_desert.png", visuals.At(new(2, 1)).Appearance?.Accent?.Texture);
        Assert.Equal("cacti", visuals.At(new(3, 1)).Appearance?.Accent?.Id);
        Assert.Equal("weathered-bones", visuals.At(new(4, 1)).Appearance?.Accent?.Id);
        Assert.Equal(SandTerrain.Dunes, visuals.At(new(5, 2)).Appearance?.Base.Id);
        for (int i = 0; i < 3; i++)
        {
            var position = new BoardPosition(i + 1, 4);
            var cell = state.Board.GetCell(position);
            var visual = visuals.At(position);
            Assert.Equal(BoardTerrainArt.GrassDamageTextures[i], BoardTerrainArt.GetTexturePath(cell, visual));
            Assert.False(BoardTerrainArt.SurfaceFor("sand", TerrainCatalog.Damage(cell), visual).Decorations);
        }
        visuals.SetSandTuning(SandSettings.Defaults with { Bones = false });
        Assert.Null(visuals.At(new(4, 1)).Appearance?.Accent);
        Assert.NotNull(visuals.At(new(3, 1)).Appearance?.Accent);
        visuals.SetSandTuning(SandSettings.Defaults);
        Assert.Equal("weathered-bones", visuals.At(new(4, 1)).Appearance?.Accent?.Id);
    }

    [Fact]
    public void AuthoredPyramidsRequireInaccessibleCellsAndUseOnlyTheirApprovedOrientation()
    {
        var map = PredefinedMapCatalog.BuiltIn.Get("demonstration");
        const string json = """
            {"version":2,"width":7,"height":5,"tiles":[{"x":2,"y":0,"terrain":"pyramid","variant":"plain"}]}
            """;
        var visuals = BoardVisuals.Resolve(map, json, Assert.Fail);
        var position = new BoardPosition(2, 0);
        var tile = visuals.At(position);
        Assert.Equal(TerrainType.Inaccessible, map.Definition.GetTerrain(position));
        Assert.Equal("plain", tile.ArtVariant);
        Assert.Null(tile.Appearance);
        Assert.EndsWith("pyramid_base_01.png",
            BoardTerrainArt.GetTexturePath(new(TerrainType.Inaccessible, PieceType.None, null, 0), tile));
        Assert.Null(visuals.Water);
        foreach (string invalid in new[] { json.Replace("\"x\":2", "\"x\":0"), json.Replace("\"plain\"", "\"ridge\"") })
        {
            var messages = new List<string>();
            Assert.Null(BoardVisuals.Load(map, invalid, messages.Add));
            Assert.Single(messages);
        }
    }

    [Fact]
    public void DemonstrationAutomaticallyResolvesAllOfItsExistingSandDescriptors()
    {
        var map = PredefinedMapCatalog.BuiltIn.Get("demonstration");
        var visuals = BoardVisuals.Resolve(map, BoardVisuals.ReadEmbedded(map.Id), Assert.Fail);
        var sand = Enumerable.Range(0, map.Definition.Width * map.Definition.Height)
            .Select(i => visuals.At(new(i % map.Definition.Width, i / map.Definition.Width)))
            .Where(tile => tile.Terrain == "sand").ToArray();
        Assert.NotEmpty(sand);
        Assert.All(sand, tile => Assert.NotNull(tile.Appearance));
    }
}
