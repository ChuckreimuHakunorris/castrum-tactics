using System.Security.Cryptography;
using System.Text;
using CastrumTactics.Domain;
using CastrumTactics.Domain.Session;
using CastrumTactics.RenderingBenchmarks;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class WaterLayoutTests
{
    [Fact]
    public void EveryNeighborhoodResolvesToTheExpectedNormalizedAtlasTile()
    {
        BoardPosition[] ring = [new(1, 0), new(2, 1), new(1, 2), new(0, 1), new(2, 0), new(2, 2), new(0, 2), new(0, 0)];
        var seen = new HashSet<WaterShape>();
        for (int mask = 0; mask < 256; mask++)
        {
            var layout = WaterLayout.Resolve(3, 3, At)!;
            var shape = layout.At(new(1, 1))!.Value.Shape;
            int shore = ~mask & 15;
            Assert.Equal(shore, shape.Shore);
            int inner = 0;
            for (int i = 0; i < 4; i++)
            {
                int adjacent = (1 << i) | (1 << ((i + 1) % 4));
                if ((shore & adjacent) == 0 && (mask & (16 << i)) == 0) inner |= 1 << i;
            }
            Assert.Equal(inner, shape.Inner);
            Assert.Equal(shape, WaterShape.Atlas[shape.AtlasIndex]);
            seen.Add(shape);

            TileVisual At(BoardPosition position)
            {
                int bit = Array.IndexOf(ring, position);
                return position == new BoardPosition(1, 1) || (bit >= 0 && (mask & (1 << bit)) != 0)
                    ? new(TileVariant.Original, false, false, "lake") : default;
            }
        }
        Assert.Equal(47, seen.Count);
        Assert.Equal(16, seen.Select(shape => shape.Shore).Distinct().Count());
    }

    [Fact]
    public void BridgeConnectsOnAllFourSidesAndKeepsGenuineDryCorners()
    {
        var layout = Resolve(".l.", "rwR", ".r.");
        Assert.Equal(new WaterShape(0, 15), layout.At(new(1, 1))!.Value.Shape);
        Assert.True(layout.At(new(1, 1))!.Value.Bridge);
        Assert.Equal(10, layout.At(new(1, 0))!.Value.Shape.Shore);
        Assert.Equal(10, layout.At(new(1, 2))!.Value.Shape.Shore);
        Assert.Equal(5, layout.At(new(0, 1))!.Value.Shape.Shore);
        Assert.Equal(5, layout.At(new(2, 1))!.Value.Shape.Shore);
        Assert.Equal(new WaterShape(0, 0), Resolve("rsL").At(new(1, 0))!.Value.Shape);
        Assert.Null(WaterLayout.Resolve(2, 2, _ => default));
    }

    [Theory]
    [InlineData("...", "lwl", "lll")]
    [InlineData("lll", "lsl", "lll")]
    [InlineData("lllll", "lwwwl", "lllll")]
    [InlineData("lllll", "lwwwl", "lwwwl", "lllll")]
    [InlineData("lllll", "lsssl", "lsssl", "lsssl", "lllll")]
    [InlineData("llllll", "lwswll", "lswsll", "lwswll", "lswsll", "llllll")]
    [InlineData(".llll.", "lwllsl", "lwwlll", "lssw.l", "ll....")]
    [InlineData(".........", ".lllllll.", ".lllllll.", ".lllllll.", ".llwssll.", ".lllllll.", ".lllllll.", ".........")]
    [InlineData("wlll", "sl.l", "llwl", "ssss")]
    public void EquivalentWetMasksHaveIdenticalShapesAndDepthBytes(params string[] rows)
    {
        var reference = Resolve(rows.Select(row => row.Replace('w', 'l').Replace('s', 'r')).ToArray());
        CompareWater(reference, Resolve(rows));
        CompareWater(reference, Resolve(rows.Select(row => row.Replace('w', '-').Replace('s', 'w').Replace('-', 's')).ToArray()));
    }

    [Theory]
    [InlineData("ew")]
    [InlineData("ns")]
    public void DestructionAndGraveOccupancyLeaveShapeAndDepthBytesIdentical(string orientation)
    {
        var fixture = BridgeReviewFixture.Create(orientation, 4, 3, "mixed");
        var intact = fixture.State(0).Board;
        var destroyed = fixture.State(1).Board;
        var tiles = new Dictionary<BoardPosition, TileVisual>();
        for (int y = 0; y < intact.Height; y++)
            for (int x = 0; x < intact.Width; x++)
            {
                var position = new BoardPosition(x, y);
                tiles[position] = fixture.Visuals.At(position);
            }
        Assert.Equal(3, intact.GetCell(new(3, 3)).GroundHealth);
        Assert.Equal(0, destroyed.GetCell(new(3, 3)).GroundHealth);
        Assert.Equal(PieceType.Grave, destroyed.GetCell(new(3, 3)).Piece);
        CompareWater(BoardVisuals.Anonymous(intact, tiles).Water!, BoardVisuals.Anonymous(destroyed, tiles).Water!);
    }

    private static void CompareWater(WaterLayout reference, WaterLayout actual)
    {
        for (int y = 0; y < reference.Height; y++)
            for (int x = 0; x < reference.Width; x++)
            {
                var position = new BoardPosition(x, y);
                Assert.Equal(reference.At(position)?.Shape, actual.At(position)?.Shape);
                Assert.Equal(reference.Shoreline.At(x, y), actual.Shoreline.At(x, y));
            }
        Assert.Equal(WaterDepth.Build(reference, SampleBank), WaterDepth.Build(actual, SampleBank));

        static bool SampleBank(WaterShape shape, int x, int y)
        {
            const int size = WaterDepth.Samples;
            int dx = Math.Min(x, size - 1 - x), dy = Math.Min(y, size - 1 - y);
            return (shape.Shore & (x < size / 2 ? 8 : 2)) != 0 && dx < 4 ||
                (shape.Shore & (y < size / 2 ? 1 : 4)) != 0 && dy < 4 ||
                dx + dy < 6 && (shape.Inner & (y < size / 2 ? x < size / 2 ? 8 : 1 : x < size / 2 ? 4 : 2)) != 0;
        }
    }

    [Fact]
    public void OutsideWaterDoesNotCreateBanksInnerCornersOrShallowDepth()
    {
        var pool = Resolve("ll", "ll");
        for (int y = 0; y < pool.Height; y++)
            for (int x = 0; x < pool.Width; x++)
                Assert.Equal(new WaterShape(0, 0), pool.At(new(x, y))!.Value.Shape);
        Assert.All(WaterDepth.Build(pool, (_, _, _) => false), value => Assert.Equal(byte.MaxValue, value));

        var river = Resolve(".r.", ".r.", ".r.");
        Assert.Equal(new WaterShape(10, 0), river.At(new(1, 0))!.Value.Shape);
        Assert.Equal(new WaterShape(10, 0), river.At(new(1, 2))!.Value.Shape);
        Assert.Equal(new WaterShape(0, 2), Resolve("rr", "r.").At(new(0, 0))!.Value.Shape);
    }

    [Fact]
    public void DepthIncreasesAcrossTileBoundariesAndDryLandResetsDisconnectedPools()
    {
        var layout = Resolve("lll.r", "lll..", "lll..");
        const int resolution = WaterDepth.Samples;
        byte[] depth = WaterDepth.Build(layout, (shape, x, y) =>
            (shape.Shore & 1) != 0 && y < 4 || (shape.Shore & 2) != 0 && x >= resolution - 4 ||
            (shape.Shore & 4) != 0 && y >= resolution - 4 || (shape.Shore & 8) != 0 && x < 4);
        byte At(int x, int y) => depth[y * layout.Width * resolution + x];
        Assert.Equal(0, At(3 * resolution + 11, 11));
        Assert.True(At(36, 36) > At(4 * resolution + 11, 11));
        Assert.InRange(Math.Abs(At(23, 36) - At(24, 36)), 0, 5);
    }

    [Theory]
    [InlineData("blockhouse", 12, "22674C13F9C96F89E772874283E7D044BDFAD4534629316620B61B03BF00AAE4")]
    [InlineData("crownfall-basin", 13, "B729F621D0425007F8400A05C68F53F65865204293586A52A764BB4A072BFCCF")]
    [InlineData("island-keep", 14, "8C87E02EB9235B20E5D98DB01D320737AA2637C7E18FB448E7A08161F8519C29")]
    [InlineData("river-bend", 5, "989A283DA1F89F500293E642D8668C826CA67D4977C9065DD809B849720481A8")]
    [InlineData("twin-basins", 20, "DBA7B4E3B643B938B716DFAB16B64A5513C80665EE5973C62F41564143AD55D4")]
    public void WaterSidecarsPreserveCanonicalBoardsAndUnrelatedSeededChoices(string id, int count, string digest)
    {
        var map = PredefinedMapCatalog.BuiltIn.Get(id);
        var definition = map.Definition;
        var initial = new LocalGameSession(definition, RuleSet.Classic).Current;
        var before = BoardVisuals.Resolve(map, null, Assert.Fail);
        var descriptor = BoardVisuals.ReadEmbedded(id);
        var after = BoardVisuals.Resolve(map, descriptor, Assert.Fail);
        var again = BoardVisuals.Resolve(map, descriptor, Assert.Fail);
        var restarted = new LocalGameSession(definition, RuleSet.Classic).Current;
        Assert.Equal(initial.EligiblePositions.ToArray(), restarted.EligiblePositions.ToArray());
        while (initial.Phase == MatchPhase.Opening)
        {
            Assert.Equal(initial.EligiblePositions.ToArray(), restarted.EligiblePositions.ToArray());
            var starts = initial.EligiblePositions;
            initial = initial.PreviewDraft(starts[0], starts[1]);
            restarted = restarted.PreviewDraft(starts[0], starts[1]);
        }
        foreach (var owner in new[] { PlayerId.PlayerOne, PlayerId.PlayerTwo })
            Assert.Equal(initial.GetMainPhaseLegalSelections(owner).ToArray(), restarted.GetMainPhaseLegalSelections(owner).ToArray());

        Assert.NotNull(after.Water);
        int water = 0;
        var grid = new StringBuilder();
        for (int y = 0; y < definition.Height; y++)
        {
            if (y > 0) grid.Append('\n');
            for (int x = 0; x < definition.Width; x++)
            {
                var p = new BoardPosition(x, y);
                bool inaccessible = definition.GetTerrain(p) == TerrainType.Inaccessible;
                grid.Append(inaccessible ? '#' : definition.StartingPositions.Contains(p) ? 'S' : '.');
                var tile = after.Water.At(p);
                Assert.Equal(tile, again.Water!.At(p));
                if (tile is not null)
                {
                    Assert.True(inaccessible);
                    water++;
                }
                else if (id != "twin-basins") Assert.Equal(before.At(p), after.At(p));
                else Assert.Equal(inaccessible ? x == 8 ? "snow-forest" : "snow-mountain" : "snow", after.At(p).Terrain);
            }
        }
        Assert.Equal(digest, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(grid.ToString()))));
        Assert.Equal(count, water);
    }

    private static WaterLayout Resolve(params string[] rows) => WaterLayout.Resolve(rows[0].Length, rows.Length, p => rows[p.Y][p.X] switch
    {
        'r' => new(TileVariant.Original, false, false, "river"),
        'l' or 'L' or 'R' => new(TileVariant.Original, false, false, "lake"),
        'w' => new(TileVariant.Original, false, false, "bridge", "ew"),
        's' => new(TileVariant.Original, false, false, "bridge", "ns"),
        _ => default,
    })!;
}
