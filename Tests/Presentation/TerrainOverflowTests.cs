using CastrumTactics.Domain;
using CastrumTactics.RenderingBenchmarks;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class TerrainOverflowTests
{
    [Fact]
    public void EveryEightNeighborArrangementKeepsSeparateHigherPriorityMasks()
    {
        int[] around = [1, 5, 7, 3, 2, 8, 6, 0];
        var families = new OverflowFamily[9];
        families[4] = OverflowFamily.Sand;
        for (int arrangement = 0; arrangement < 65536; arrangement++)
        {
            int pattern = arrangement, grass = 0, snow = 0;
            for (int i = 0; i < around.Length; i++)
            {
                var family = families[around[i]] = (OverflowFamily)(pattern & 3);
                pattern >>= 2;
                if (family == OverflowFamily.Grass) grass |= 1 << i;
                if (family == OverflowFamily.Snow) snow |= 1 << i;
            }
            var layout = TerrainOverflowLayout.Resolve(3, 3, 0, p => families[p.Y * 3 + p.X]);
            Assert.Equal(new((byte)grass, (byte)snow), layout?.Potential(4) ?? default);
        }
    }

    [Fact]
    public void PriorityUsesOriginalVisualFamilyAndNeverPropagatesAcrossReceivers()
    {
        var layout = TerrainOverflowLayout.Resolve(4, 1, 1, position => position.X switch
        {
            0 => OverflowFamily.Snow,
            1 => OverflowFamily.Grass,
            _ => OverflowFamily.Sand,
        })!;
        Assert.Equal(default, layout.Potential(0));
        Assert.Equal(8, layout.Potential(1).Snow);
        Assert.Equal(0, layout.Potential(1).Grass);
        Assert.Equal(8, layout.Potential(2).Grass);
        Assert.Equal(0, layout.Potential(2).Snow);
        Assert.Equal(default, layout.Potential(3));
        Assert.Null(TerrainOverflowLayout.Resolve(4, 4, 2, _ => OverflowFamily.Grass));
    }

    [Theory]
    [InlineData("mountain")]
    [InlineData("snow-mountain")]
    [InlineData("pyramid")]
    [InlineData("bridge")]
    [InlineData("river")]
    [InlineData("lake")]
    public void FullSquareStructuresAndWaterAreNeitherSourceNorReceiver(string type) =>
        Assert.Equal(OverflowFamily.None, TerrainOverflowLayout.FamilyOf(type));

    [Fact]
    public void DamageChangesOnlyLocalReceiversAndRestorationRecoversIdenticalBytes()
    {
        var fixture = TerrainOverflowReviewFixture.Create("overflow-damage");
        var layout = fixture.Visuals.Overflow!;
        var state = new TerrainOverflowState(layout);
        var healthy = fixture.State(0).Board;
        Assert.True(state.Update(healthy, fixture.Visuals.At));
        var original = state.Sources.ToArray();
        int originalReceivers = state.ActiveReceivers;
        Assert.False(state.Update(healthy, fixture.Visuals.At));
        Assert.Equal(0, state.LastUpdated);

        var damaged = fixture.State(3).Board;
        Assert.True(state.Update(damaged, fixture.Visuals.At));
        Assert.InRange(state.LastUpdated, 1, 18);
        Assert.Equal(0, state.Sources[(2 * layout.Width + 2) * 8 + 4]);
        Assert.InRange(original[(2 * layout.Width + 2) * 8 + 4], (byte)5, (byte)6);
        Assert.All(state.Sources.Skip((2 * layout.Width + 4) * 8).Take(8), code => Assert.Equal(0, code));
        Assert.Same(layout, fixture.Visuals.Overflow);
        Assert.True(state.Update(healthy, fixture.Visuals.At));
        Assert.Equal(originalReceivers, state.ActiveReceivers);
        Assert.Equal(original, state.Sources);
    }

    [Fact]
    public void MixedShorelineSharesTheOverflowVertexWithoutChangingWetTopologyOrDepth()
    {
        string[] types = ["grass", "snow", "grass", "river", "grass", "river"];
        var terrain = new TerrainType[,] { { TerrainType.Playable, TerrainType.Playable, TerrainType.Playable },
            { TerrainType.Inaccessible, TerrainType.Playable, TerrainType.Inaccessible } };
        var board = RenderBenchmarkFixtures.Evaluate(terrain, []).Board;
        var tiles = new Dictionary<BoardPosition, TileVisual>();
        for (int i = 0; i < types.Length; i++)
            tiles.Add(new(i % 3, i / 3), new(TileVariant.Original, false, false, types[i]));
        var visuals = BoardVisuals.Anonymous(board, tiles);
        var water = visuals.Water!;
        var state = new TerrainOverflowState(visuals.Overflow!);
        Assert.True(state.Update(board, visuals.At));
        var original = water.Shoreline.At(0, 1);
        var adjusted = state.ResolveShoreline(water, visuals.At, TerrainOverflowSettings.Defaults)!;
        Assert.InRange(original.Snow.NorthEast, 1, 254);
        Assert.Equal(255, adjusted.At(0, 1).Snow.NorthEast);
        Assert.Same(adjusted, state.ResolveShoreline(water, visuals.At, TerrainOverflowSettings.Defaults));
        Assert.Equal(original.Snow.North, adjusted.At(0, 1).Snow.North);
        byte[] depth = WaterDepth.Build(water, (_, _, _) => false);
        Assert.Equal(depth, WaterDepth.Build(visuals.Water!, (_, _, _) => false));
        Assert.Null(state.ResolveShoreline(water, visuals.At, TerrainOverflowSettings.Defaults with { Enabled = false }));
    }
}
