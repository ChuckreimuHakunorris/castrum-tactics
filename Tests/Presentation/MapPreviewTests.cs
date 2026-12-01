using CastrumTactics.Domain;
using Godot;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class MapPreviewTests
{
    [Theory]
    [InlineData(true, "grass", "flowers", "Grass")]
    [InlineData(true, "sand", "pebbles", "Sand")]
    [InlineData(true, "pyramid", "plain", "Grass")]
    [InlineData(true, "snow", "plain", "Snow")]
    [InlineData(true, "bridge", "ew", "BridgeEastWest")]
    [InlineData(true, "bridge", "ns", "BridgeNorthSouth")]
    [InlineData(true, "bridge", "unknown", "Grass")]
    [InlineData(true, "forest", "single", "Grass")]
    [InlineData(true, "unknown", null, "Grass")]
    [InlineData(false, "grass", "plain", "Rock")]
    [InlineData(false, "bridge", "ew", "Rock")]
    [InlineData(false, "unknown", null, "Rock")]
    [InlineData(false, "river", "ne", "Water")]
    [InlineData(false, "lake", "open", "Water")]
    [InlineData(false, "rock", "cluster", "Rock")]
    [InlineData(false, "forest", "cluster", "Forest")]
    [InlineData(false, "mountain", "ridge", "Mountain")]
    [InlineData(false, "pyramid", "plain", "Pyramid")]
    [InlineData(false, "snow-mountain", "ridge", "SnowMountain")]
    [InlineData(false, "snow-forest", "cluster", "SnowForest")]
    [InlineData(false, "bush", "plain", "Bush")]
    [InlineData(false, "bush", "berries", "BerryBush")]
    [InlineData(false, "ruin", "plain", "Ruin")]
    [InlineData(false, "house", "plain", "House")]
    [InlineData(false, "town", "plain", "Town")]
    public void MapsDescriptorsUsingMechanicalAccessibility(bool playable, string terrain, string? variant, string icon)
    {
        TileVisual visual = new(TileVariant.Weathered, true, true, terrain, variant);
        Assert.Equal(icon, MapPreviewIcons.Resolve(playable ? TerrainType.Playable : TerrainType.Inaccessible, visual).ToString());
    }

    [Fact]
    public void LoadsLegacyMetadataWithoutProductionAppearances()
    {
        var map = PredefinedMapCatalog.BuiltIn.Get("open-meadow");
        const string json = """
            {"version":1,"width":6,"height":5,"tiles":[
              {"x":0,"y":0,"surface":"grass","variant":"weathered","transition":"north-rock-edge","prop":"stone-accent"}
            ]}
            """;
        var visuals = Assert.IsType<BoardVisuals>(BoardVisuals.LoadPreview(map.Definition, map.Id, json, message => Assert.Fail(message)));
        Assert.Equal(MapPreviewIcon.Grass, MapPreviewIcons.Resolve(TerrainType.Playable, visuals.At(new(0, 0))));
        Assert.Equal(MapPreviewIcon.Rock, MapPreviewIcons.Resolve(TerrainType.Inaccessible, visuals.At(new(0, 0))));
        Assert.Null(visuals.At(new(0, 0)).Appearance);
    }

    [Fact]
    public void InvalidSidecarUsesMechanicalFallback()
    {
        var map = PredefinedMapCatalog.BuiltIn.Get("demonstration");
        const string json = """
            {"version":2,"width":7,"height":5,"tiles":[{"x":2,"y":0,"terrain":"unknown"}]}
            """;
        var warnings = new List<string>();
        var visuals = BoardVisuals.LoadPreview(map.Definition, map.Id, json, warnings.Add);
        Assert.Null(visuals);
        Assert.Single(warnings);
        Assert.Equal(MapPreviewIcon.Grass, MapPreviewIcons.Resolve(map.Definition.GetTerrain(new(0, 0)), default));
        Assert.Equal(MapPreviewIcon.Rock, MapPreviewIcons.Resolve(map.Definition.GetTerrain(new(2, 0)), default));
    }

    [Fact]
    public void WetPickerLoadsTerrainIdentitiesWithoutProductionLayouts()
    {
        var map = PredefinedMapCatalog.BuiltIn.Get("great-divide");
        string? source = BoardVisuals.ReadEmbedded(map.Id);
        var preview = Assert.IsType<BoardVisuals>(BoardVisuals.LoadPreview(map.Definition, map.Id, source, message => Assert.Fail(message)));
        var gameplay = BoardVisuals.Resolve(map, source, message => Assert.Fail(message));
        Assert.Null(preview.Water);
        Assert.Null(preview.Forest);
        Assert.NotNull(gameplay.Water);
        Assert.NotNull(gameplay.Forest);
        for (int y = 0; y < map.Definition.Height; y++)
            for (int x = 0; x < map.Definition.Width; x++)
            {
                var position = new BoardPosition(x, y);
                var tile = preview.At(position);
                Assert.Null(tile.Appearance);
                Assert.Equal(gameplay.At(position).Terrain, tile.Terrain);
                Assert.Equal(gameplay.At(position).ArtVariant, tile.ArtVariant);
            }
    }

    [Theory]
    [InlineData(253.3f, 180.9f, 1.25f, 1.25f)]
    [InlineData(148.1f, 273.7f, .85f, .85f)]
    [InlineData(300.7f, 320.1f, 1.5f, 1.2f)]
    public void GridTilesSharePixelAlignedEdgesAcrossFractionalLayouts(float width, float height, float scaleX, float scaleY)
    {
        var geometry = new BoardGeometry(new Vector2(width, height), 7, 5);
        var transform = new Transform2D(0, new Vector2(scaleX, scaleY), 0, new Vector2(13.17f, 8.83f));
        var grid = new MapPreviewGrid(geometry, transform);
        for (int y = 0; y < 5; y++)
            for (int x = 0; x < 7; x++)
            {
                var tile = grid.Tile(x, y);
                var ideal = transform * geometry.GetCellRect(new(x, y)).Position;
                var snapped = transform * tile.Position;
                Assert.InRange(Mathf.Abs(snapped.X - ideal.X), 0, .501f);
                Assert.InRange(Mathf.Abs(snapped.Y - ideal.Y), 0, .501f);
                Assert.Equal(Mathf.Round(snapped.X), snapped.X, 3);
                Assert.Equal(Mathf.Round(snapped.Y), snapped.Y, 3);
                if (x < 6) Assert.Equal(tile.End.X, grid.Tile(x + 1, y).Position.X, 3);
                if (y < 4) Assert.Equal(tile.End.Y, grid.Tile(x, y + 1).Position.Y, 3);
            }

        var size = (transform * grid.Tile(6, 4).End) - (transform * grid.Tile(0, 0).Position);
        Assert.InRange(Mathf.Abs(size.X - 7 * geometry.CellPitch * scaleX), 0, 1.001f);
        Assert.InRange(Mathf.Abs(size.Y - 5 * geometry.CellPitch * scaleY), 0, 1.001f);
    }
}
