using System;
using System.IO;
using System.Linq;
using CastrumTactics.Domain;
using CastrumTactics.RenderingBenchmarks;
using Godot;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class ForestLayoutTests
{
    private static readonly Vector2 TextureSize = new(128, 126);
    private static readonly Vector2 Ground = new(0.49f, 0.98f);
    private static readonly ForestArtGeometry Ordinary = new(TextureSize, Ground);
    private static readonly ForestArtGeometry Snow = new(new(126, 128), new(.5f, .98f));

    [Theory]
    [InlineData("F", 1, 0)]
    [InlineData("FF", 2, 2)]
    [InlineData("F/F", 2, 2)]
    [InlineData("F./.F", 2, 0)]
    [InlineData("FFF", 3, 4)]
    [InlineData("FF/F.", 3, 3)]
    [InlineData("FF/FF", 4, 5)]
    [InlineData("FFF/FFF/FFF", 9, 12)]
    [InlineData("F...F/F..FF/FF..F", 8, 9)]
    public void PlacesOnePrimaryPerTileAndDeduplicatesConnectors(string pattern, int primaries, int connectors)
    {
        var layout = Resolve(pattern);
        var trees = Place(layout);
        Assert.Equal(primaries, trees.Count(tree => !tree.Placement.Connecting));
        Assert.Equal(connectors, trees.Count(tree => tree.Placement.Connecting));
        Assert.Equal(trees.Length, trees.Select(tree => tree.Placement).Distinct().Count());
        foreach (var tree in trees)
        {
            Assert.InRange(tree.Placement.Center.X, 0, layout.Extent.X);
            Assert.InRange(tree.Placement.Center.Y, 0, layout.Extent.Y);
            Assert.Equal(0.95f, tree.Footprint.Size.X, 5);
            Assert.Equal(TextureSize.Aspect(), tree.Footprint.Size.Aspect(), 5);
        }
    }

    [Fact]
    public void BothAxesUseTheSpecifiedMidpointsAndPerpendicularOffsets()
    {
        Assert.Equal(new[] { new ForestPlacement(2000, 1000, true), new ForestPlacement(2000, 2000, true) },
            Place(Resolve("FF")).Where(t => t.Placement.Connecting).Select(t => t.Placement).ToArray());
        Assert.Equal(new[] { new ForestPlacement(1000, 2000, true), new ForestPlacement(2000, 2000, true) },
            Place(Resolve("F/F")).Where(t => t.Placement.Connecting).Select(t => t.Placement).ToArray());
    }

    [Theory]
    [InlineData("...../.FF../.~.../.....", 2000, 1000)]
    [InlineData("...../.FF../..~../.....", 2000, 1000)]
    [InlineData("...../..F../..F#./.....", 2000, 2000)]
    [InlineData("FF/..", 1000, 1000)]
    public void BothOtherSquaresMustSupportTheConnector(string pattern, int x, int y)
    {
        var layout = Resolve(pattern, pad: false);
        Assert.Equal(2, layout.Tiles.Count);
        Assert.Equal(new ForestPlacement(x, y, true),
            Assert.Single(Place(layout), tree => tree.Placement.Connecting).Placement);
        var tuned = layout.Place(ForestSettings.Defaults with { Offset = 0.25f }, Ordinary, Snow);
        Assert.Single(tuned, tree => tree.Placement.Connecting);
    }

    [Fact]
    public void ConnectorsCanTouchTwoForestTilesOrOneForestAndOnePlayableTile()
    {
        Assert.Contains(Place(Resolve("FF/FF")), tree => tree.Placement == new ForestPlacement(2000, 2000, true));
        Assert.Contains(Place(Resolve("FF/F.")), tree => tree.Placement == new ForestPlacement(2000, 2000, true));
    }

    [Fact]
    public void SnowyForestDeduplicatesAndUsesItsOwnFootprint()
    {
        var trees = Place(Resolve("SS/SS"));
        Assert.Equal(9, trees.Length);
        Assert.Equal(5, trees.Count(tree => tree.Placement.Connecting));
        Assert.All(trees, tree =>
        {
            Assert.Equal(ForestFamily.Snow, tree.Placement.Family);
            Assert.Equal(126f / 128, tree.Footprint.Size.Aspect(), 5);
        });
    }

    [Fact]
    public void MixedFamiliesShareDepthOrderingButOnlyLinkSameFamilyPairs()
    {
        Assert.Equal(2, Place(Resolve("FS")).Length);
        var boundary = Place(Resolve("FF/SS"));
        var connectors = boundary.Where(tree => tree.Placement.Connecting).ToArray();
        Assert.Equal(3, connectors.Length);
        Assert.Equal(ForestFamily.Ordinary, Assert.Single(connectors, tree => tree.Placement.Y == 2000).Placement.Family);
        Assert.Contains(connectors, tree => tree.Placement.Family == ForestFamily.Snow);
        var mixed = Place(Resolve("F.S/F.S"));
        Assert.Equal(mixed.OrderBy(tree => tree.GroundY), mixed);
        Assert.Equal(8, mixed.Length);
        Assert.Contains(mixed.Zip(mixed.Skip(1)), pair => pair.First.Placement.Family != pair.Second.Placement.Family);
    }

    [Theory]
    [InlineData(0.0f, 4)]
    [InlineData(0.25f, 8)]
    [InlineData(0.375f, 8)]
    [InlineData(0.50f, 5)]
    public void OffsetReevaluatesTheOriginalPairs(float offset, int expected)
    {
        var layout = Resolve("FF/FF");
        var tuned = layout.Place(ForestSettings.Defaults with { Offset = offset }, Ordinary, Snow);
        Assert.Equal(expected, tuned.Count(t => t.Placement.Connecting));
        Assert.Equal(4, tuned.Count(t => !t.Placement.Connecting));
        Assert.All(tuned.Where(t => t.Placement.Connecting), tree =>
            Assert.True(tree.Placement.X % ForestLayout.Units == 0 || tree.Placement.Y % ForestLayout.Units == 0));
    }

    [Fact]
    public void DepthSortInterleavesPrimaryAndConnectingTrees()
    {
        var trees = Resolve("FFF/FFF").Place(ForestSettings.Defaults with { ConnectingSize = 1.5f }, Ordinary, Snow);
        Assert.Equal(trees.OrderBy(t => t.GroundY).ThenBy(t => t.Placement.X), trees);
        Assert.StartsWith("C", string.Concat(trees.Select(t => t.Placement.Connecting ? "C" : "P")));
        Assert.Contains(trees.SkipWhile(t => t.Placement.Connecting), t => t.Placement.Connecting);
    }

    [Fact]
    public void VariationUsesStablePlacementKeysAndPreservesTheTrunkContact()
    {
        const string pattern = "FFFF/FFFF/FFFF";
        var baseline = Place(Resolve(pattern));
        var settings = ForestSettings.Defaults with { Variation = 0.25f, Mirror = true };
        var tuned = Resolve(pattern).Place(settings, Ordinary, Snow);
        Assert.Equal(tuned, Resolve(pattern).Place(settings, Ordinary, Snow));
        Assert.NotEqual(tuned.Select(t => t.Mirror).ToArray(),
            Resolve(pattern, 99).Place(settings, Ordinary, Snow).Select(t => t.Mirror).ToArray());
        Assert.Contains(tuned, t => t.Mirror);
        Assert.Contains(tuned, t => !t.Mirror);
        for (int i = 0; i < tuned.Length; i++)
        {
            Assert.Equal(baseline[i].Placement, tuned[i].Placement);
            var pivot = tuned[i].Mirror ? new Vector2(1 - Ground.X, Ground.Y) : Ground;
            var expected = baseline[i].Footprint.Position + Ground * baseline[i].Footprint.Size;
            var actual = tuned[i].Footprint.Position + pivot * tuned[i].Footprint.Size;
            Assert.True(actual.IsEqualApprox(expected));
        }
    }

    [Fact]
    public void ForestDescriptorsLeaveTheMechanicalBoardAndRandomStreamIntact()
    {
        var (state, visuals) = ForestReviewFixtures.Create("forest-water");
        var board = state.Board;
        var eligible = state.GetLegalSelections(PlayerId.PlayerOne).ToArray();
        var initial = new Random(51);
        int before = initial.Next();
        Assert.NotNull(visuals.Forest);
        foreach (var position in visuals.Forest.Tiles)
        {
            Assert.Equal(TerrainType.Inaccessible, board.GetCell(position).Terrain);
            Assert.Null(visuals.At(position).Appearance!.Value.Accent);
            Assert.StartsWith("grass_base_", visuals.At(position).Appearance!.Value.Base.Id);
        }
        Assert.Equal(12, Place(visuals.Forest).Length);
        Assert.Equal(eligible, state.GetLegalSelections(PlayerId.PlayerOne).ToArray());
        var control = new Random(51);
        Assert.Equal(before, control.Next());
        Assert.Equal(control.Next(), initial.Next());
    }

    [Theory]
    [InlineData(true, false, false, true)]
    [InlineData(false, false, false, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, false, true, false)]
    public void DebugMenuIsDesktopDebugPlaytestingOnly(bool debug, bool mobile, bool benchmark, bool expected) =>
        Assert.Equal(expected, Main.DebugMenuAvailable(debug, mobile, benchmark));

    [Fact]
    public void ForestBenchmarkPresetsAreOptInAndValidated()
    {
        Assert.Equal("legacy", RenderBenchmarkOptions.Parse("""{"cases":["forest-dense"],"forestRendering":"legacy"}""").ForestRendering);
        Assert.DoesNotContain("forest-dense", RenderBenchmarkOptions.Parse("{}").Cases!);
        Assert.Throws<InvalidDataException>(() => RenderBenchmarkOptions.Parse("""{"forestRendering":"unsupported"}"""));
    }

    private static ForestLayout Resolve(string pattern, uint seed = 42, bool pad = true)
    {
        var rows = pattern.Split('/');
        if (pad)
        {
            string margin = new('.', rows[0].Length + 2);
            rows = [margin, .. rows.Select(row => "." + row + "."), margin];
        }
        return ForestLayout.Resolve(rows[0].Length, rows.Length, seed, p => At(p) switch
        {
            'F' => ForestFamily.Ordinary,
            'S' => ForestFamily.Snow,
            _ => ForestFamily.None,
        }, p => At(p) == '.')!;

        char At(BoardPosition p)
        {
            Assert.InRange(p.X, 0, rows[0].Length - 1);
            Assert.InRange(p.Y, 0, rows.Length - 1);
            return rows[p.Y][p.X];
        }
    }

    private static ForestTree[] Place(ForestLayout layout) => layout.Place(ForestSettings.Defaults, Ordinary, Snow);
}
