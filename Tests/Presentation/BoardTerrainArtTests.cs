using CastrumTactics.Domain;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class BoardTerrainArtTests
{
    [Theory]
    [InlineData(0, "grass_damage_3.png")]
    [InlineData(1, "grass_damage_2.png")]
    [InlineData(2, "grass_damage_1.png")]
    [InlineData(3, "grass_base_01.png")]
    [InlineData(4, "grass_base_01.png")]
    public void PlayableTerrainUsesHealthIndependentlyOfItsOccupant(int health, string filename)
    {
        var empty = new CellState(TerrainType.Playable, PieceType.None, null, health);
        var grave = new CellState(TerrainType.Playable, PieceType.Grave, null, health);
        var castle = new CellState(TerrainType.Playable, PieceType.Castle, PlayerId.PlayerTwo, health);
        var knight = new CellState(TerrainType.Playable, PieceType.Knight, PlayerId.PlayerOne, health);
        string expected = $"res://Assets/Sprites/Board/{filename}";

        Assert.Equal(expected, BoardTerrainArt.GetTexturePath(empty));
        Assert.Equal(expected, BoardTerrainArt.GetTexturePath(grave));
        Assert.Equal(expected, BoardTerrainArt.GetTexturePath(castle));
        Assert.Equal(expected, BoardTerrainArt.GetTexturePath(knight));
        Assert.Equal(TerrainCatalog.Damage(empty), TerrainCatalog.DamageMarkerCount(empty));
        Assert.Equal(TerrainCatalog.Damage(knight), TerrainCatalog.DamageMarkerCount(knight));
        Assert.Equal(0, TerrainCatalog.DamageMarkerCount(grave));
        Assert.Equal(0, TerrainCatalog.DamageMarkerCount(castle));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    [InlineData(6, 0)]
    public void TerrainWearAppliesToEveryPlayableFamilyUnderGraves(int health, int damage)
    {
        foreach (var (type, descriptor) in TerrainCatalog.Types.Where(entry => entry.Value.Playable && entry.Key != "grass"))
        {
            var cell = new CellState(TerrainType.Playable, PieceType.Grave, null, health);
            Assert.Equal(damage, TerrainCatalog.Damage(cell));
            string suffix = damage == 0 ? "" : $"-{damage}";
            var visual = new TileVisual(TileVariant.Original, false, false, type, descriptor.Variants[0]);
            string expected = type switch
            {
                "snow" => damage == 0 ? SnowTerrain.PlainTexture : BoardTerrainArt.GrassDamageTextures[damage - 1],
                "sand" => damage == 0 ? SandTerrain.PlainTexture : BoardTerrainArt.GrassDamageTextures[damage - 1],
                "bridge" => TerrainCatalog.AssetDirectory + $"Water/bridge-{descriptor.Variants[0]}{suffix}.png",
                _ => TerrainCatalog.AssetDirectory + $"{type}-{descriptor.Variants[0]}{suffix}.png",
            };
            Assert.Equal(expected, BoardTerrainArt.GetTexturePath(cell, visual));
        }
    }

    [Fact]
    public void InaccessibleTerrainUsesRockAtZeroHealth()
    {
        var cell = new CellState(TerrainType.Inaccessible, PieceType.None, null, 0);

        Assert.Equal(0, TerrainCatalog.Damage(cell));
        Assert.False(cell.IsPlayable);
        Assert.Equal(TerrainCatalog.PlainRock, BoardTerrainArt.GetTexturePath(cell));
        Assert.Equal((TerrainCatalog.PlainRock, false, false), BoardTerrainArt.SurfaceFor("rock", 0, default));
    }

    [Theory]
    [InlineData("grass", "grass-tuft", "accent-grass-tuft.png", true, 1f)]
    [InlineData("grass", "flowers", "grass-accent-flowers.png", true, .48f)]
    [InlineData("grass", "pebbles", "grass-accent-pebbles.png", true, .38f)]
    [InlineData("sand", "pebbles", "accent_sandstone_pebbles.png", true, .38f)]
    public void GrassAndSandRetainAuthoredDecorations(string terrain, string prop, string file, bool resolved, float maximumWidth)
    {
        var map = PredefinedMapCatalog.BuiltIn.Get("open-meadow");
        string source = $$"""
            {"version":2,"width":6,"height":5,"tiles":[
              {"x":0,"y":1,"terrain":"{{terrain}}","variant":"plain","prop":"{{prop}}"}
            ]}
            """;
        var visuals = BoardVisuals.Resolve(map, source, Assert.Fail);
        var visual = visuals.At(new(0, 1));
        var accent = BoardTerrainArt.ResolveAccent(visual);
        Assert.Equal(resolved, visual.Appearance.HasValue);
        Assert.Equal(TerrainCatalog.AssetDirectory + file, accent?.Texture);
        Assert.InRange(accent!.Value.Width, maximumWidth * .65f, maximumWidth);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void DamageReplacesHealthyGrassWithoutTintOrDecorations(int damage)
    {
        var pool = TerrainCatalog.VariationPool("grass", 1)!;
        var seeded = pool.Select(42, new(1, 1), accentId: "flowers");
        var visual = new TileVisual(TileVariant.Weathered, true, true, Prop: "grass-tuft", Appearance: seeded);
        var healthy = BoardTerrainArt.SurfaceFor("grass", 0, visual);

        Assert.Equal((seeded.Base.Texture, true, true), healthy);
        Assert.Equal("flowers", visual.Appearance?.Accent?.Id);
        Assert.Equal((BoardTerrainArt.GrassDamageTextures[damage - 1], false, false), BoardTerrainArt.SurfaceFor("grass", damage, visual));
        Assert.Equal(healthy, BoardTerrainArt.SurfaceFor("grass", 0, visual));
    }
}
