using CastrumTactics.Domain;
using CastrumTactics.RenderingBenchmarks;
using Godot;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class SettlementTerrainTests
{
    [Theory]
    [InlineData(128, 112, false)]
    [InlineData(121, 128, true)]
    public void LargeSettlementSpritesFillTheAvailableGridInterior(int width, int height, bool cottage)
    {
        var tile = new Rect2(11, 15, 60, 60);
        var interior = new Rect2(13, 16, 56, 57);
        var extent = new Vector2(width, height);
        var style = cottage ? SettlementObject.Stone : SettlementObject.Arch;
        var area = BoardTerrainArt.SettlementBounds(extent, tile, interior, style);

        Assert.Equal(interior.GetCenter().X, area.GetCenter().X, 4);
        Assert.Equal(interior.End.Y, area.End.Y, 4);
        Assert.Equal((float)width / height, area.Size.X / area.Size.Y, 4);
        Assert.InRange(area.Position.X, interior.Position.X - .0001f, interior.End.X);
        Assert.InRange(area.Position.Y, interior.Position.Y - .0001f, interior.End.Y);
        Assert.InRange(area.End.X, interior.Position.X, interior.End.X + .0001f);
        Assert.Equal(1, Math.Max(area.Size.X / interior.Size.X, area.Size.Y / interior.Size.Y), 4);
    }

    [Fact]
    public void SeededStyleAndRoofAreStableAndIndependent()
    {
        var house = new TileVisual(Terrain: "house", Variant: default, NorthRockEdge: false, StoneAccent: false);
        var ruin = house with { Terrain = "ruin", ArtVariant = "plain", AuthoredVariant = true };
        var houses = new HashSet<SettlementObject>();
        var ruins = new HashSet<SettlementObject>();
        var roofs = new HashSet<RoofPalette>();
        for (int i = 0; i < 160; i++)
        {
            var position = new BoardPosition(i % 12, i / 12);
            var look = SettlementTerrain.Resolve(house, 6789, position);
            Assert.Equal(look, SettlementTerrain.Resolve(house, 6789, position));
            houses.Add(look.Object);
            ruins.Add(SettlementTerrain.Resolve(ruin, 6789, position).Object);
            roofs.Add(look.Roof);
            var stone = SettlementTerrain.Resolve(house with { ArtVariant = "stone", AuthoredVariant = true }, 6789, position);
            Assert.Equal(new(SettlementObject.Stone, look.Roof), stone);
        }
        Assert.Equal(3, houses.Count);
        Assert.Equal(3, ruins.Count);
        Assert.Equal(6, roofs.Count);
    }

    [Theory]
    [InlineData("house", "thatched", "green", null, false)]
    [InlineData("house", "stone", "unknown", null, false)]
    [InlineData("town", "plain", "slate", null, false)]
    [InlineData("grass", "plain", "terracotta", null, true)]
    [InlineData("ruin", "arch", null, "cobblestone", false)]
    [InlineData("bridge", "ew", null, "cobblestone", true)]
    [InlineData("house", "timber", null, null, true)]
    public void IncompatibleSidecarMetadataIsRejected(string type, string variant, string? roof, string? prop, bool playable)
    {
        string fields = (roof is null ? "" : $",\"roof\":\"{roof}\"") +
            (prop is null ? "" : $",\"prop\":\"{prop}\"");
        var map = new MapDefinition(1, 1, new[,] { { playable ? TerrainType.Playable : TerrainType.Inaccessible } }, []);
        var diagnostics = new List<string>();
        var loaded = BoardVisuals.LoadPreview(map, "test", $$"""
            {"version":2,"width":1,"height":1,"tiles":[{"x":0,"y":0,"terrain":"{{type}}","variant":"{{variant}}"{{fields}}}]}
            """, diagnostics.Add);
        Assert.Null(loaded);
        Assert.Single(diagnostics);
    }

    [Theory]
    [InlineData("plain", "Bush")]
    [InlineData("berries", "Berries")]
    public void AuthoredBushAppearanceWins(string variant, string expected)
    {
        var tile = new TileVisual(default, false, false, "bush", variant, AuthoredVariant: true);
        Assert.Equal(expected, SettlementTerrain.Resolve(tile, 12, new(0, 0)).Object.ToString());
    }

    [Fact]
    public void AuthoredRoofKeepsGenericHouseEligibleAndThatchedArtIgnoresPalette()
    {
        var map = new MapDefinition(1, 1, new[,] { { TerrainType.Inaccessible } }, []);
        var loaded = BoardVisuals.LoadPreview(map, "houses", """
            {"version":2,"width":1,"height":1,"tiles":[{"x":0,"y":0,"terrain":"house","variant":"plain","roof":"purple"}]}
            """, message => Assert.Fail(message));
        var look = loaded!.At(new(0, 0)).Settlement;
        Assert.Contains(look.Object, new[] { SettlementObject.Timber, SettlementObject.Stone });
        Assert.Equal(RoofPalette.Purple, look.Roof);
        var settings = SettlementSettings.Defaults with { Roof = RoofPalette.Green };
        Assert.Equal(SettlementTerrain.TexturePath(new(SettlementObject.Thatched)),
            SettlementTerrain.TexturePath(settings.Apply(new(SettlementObject.Thatched))));
    }

    [Fact]
    public void PavingIsAuthoredAndDamageHidesItWithoutChangingTheGroundFamily()
    {
        var fixture = SettlementReviewFixture.Create("settlement-mixed");
        var position = fixture.DamagePosition!.Value;
        var visual = fixture.Visuals.At(position);
        Assert.Equal("snow", visual.Terrain);
        Assert.Equal(OverflowFamily.Snow, TerrainOverflowLayout.FamilyOf(visual.Terrain!));
        Assert.Equal(TerrainType.Playable, fixture.Map.GetTerrain(position));
        Assert.Null(BoardTerrainArt.ResolveAccent(visual));
        Assert.True(SettlementTerrain.ShowsPaving(fixture.State(0).Board.GetCell(position), visual, SettlementSettings.Defaults));
        for (int stage = 1; stage <= 3; stage++)
            Assert.False(SettlementTerrain.ShowsPaving(fixture.State(stage).Board.GetCell(position), visual, SettlementSettings.Defaults));
        var grass = SettlementReviewFixture.Create("settlement-grass");
        Assert.All(Enumerable.Range(0, 120), index =>
            Assert.False(SettlementTerrain.IsPaved(grass.Visuals.At(new(index % 12, index / 12)))));
    }
}
