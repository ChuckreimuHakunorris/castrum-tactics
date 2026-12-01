using CastrumTactics.Domain;
using CastrumTactics.RenderingBenchmarks;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class ShorelineTests
{
    [Fact]
    public void AllWetGrassSnowSandNeighborhoodsShareTheirEdgeAndCornerValues()
    {
        // Each of the eight neighbors is open water or one of the three ground families.
        var tiles = new TileVisual[9];
        for (int arrangement = 0; arrangement < 65536; arrangement++)
        {
            int remaining = arrangement;
            for (int i = 0; i < tiles.Length; i++)
            {
                if (i == 4)
                {
                    tiles[i] = Visual("lake");
                    continue;
                }
                tiles[i] = Visual((remaining % 4) switch { 0 => "river", 1 => "grass", 2 => "snow", _ => "sand" });
                remaining /= 4;
            }
            var water = WaterLayout.Resolve(3, 3, p => tiles[p.Y * 3 + p.X])!;
            var center = water.Shoreline.At(1, 1);
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                const float width = 0.23f;
                if (water.At(new(2, 1)) is not null)
                {
                    var east = water.Shoreline.At(2, 1);
                    Assert.Equal(center.Snow.Sample(1, t, width), east.Snow.Sample(0, t, width), 6);
                    Assert.Equal(center.Sand.Sample(1, t, width), east.Sand.Sample(0, t, width), 6);
                }
                if (water.At(new(1, 2)) is not null)
                {
                    var south = water.Shoreline.At(1, 2);
                    Assert.Equal(center.Snow.Sample(t, 1, width), south.Snow.Sample(t, 0, width), 6);
                    Assert.Equal(center.Sand.Sample(t, 1, width), south.Sand.Sample(t, 0, width), 6);
                }
            }
            if (water.At(new(2, 2)) is not null)
            {
                var diagonal = water.Shoreline.At(2, 2);
                Assert.Equal(center.Snow.SouthEast, diagonal.Snow.NorthWest);
                Assert.Equal(center.Sand.SouthEast, diagonal.Sand.NorthWest);
            }
            Assert.InRange(center.Snow.Sample(.5f, .5f, .23f) + center.Sand.Sample(.5f, .5f, .23f), 0, 1.000001f);
        }
    }

    [Fact]
    public void SandHasItsOwnChannelAndDoesNotChangeBridgeTopologyOrDepth()
    {
        var grass = Resolve(["gg~gg", "ggbgg", "gg~gg"]);
        var sand = Resolve(["aa~aa", "aabaa", "aa~aa"]);
        Assert.False(grass.Shoreline.HasSand);
        Assert.True(sand.Shoreline.HasSand);
        Assert.Equal(ShorelineBlend.Uniform(ShorelineFamily.Sand), sand.Shoreline.At(2, 1));
        Assert.Equal(grass.At(new(2, 1)), sand.At(new(2, 1)));
        Assert.Equal(WaterDepth.Build(grass, (_, _, _) => false), WaterDepth.Build(sand, (_, _, _) => false));
        Assert.Equal(ShorelineBlend.Uniform(ShorelineFamily.Sand), Resolve(["~"], ShorelineFamily.Sand).Shoreline.At(0, 0));
        var junction = Resolve(["gsa", "a~~", "g~s"]);
        var blend = junction.Shoreline.At(1, 1);
        Assert.Equal(85, blend.Snow.NorthWest);
        Assert.Equal(85, blend.Sand.NorthWest);
        Assert.Equal(ShorelineFamily.Sand, ShorelineLayout.FamilyOf("pyramid"));
        var snowSand = Resolve(["ssa", "s~a", "saa"]).Shoreline.At(1, 1);
        Assert.Equal(255, snowSand.Snow.NorthEast + snowSand.Sand.NorthEast);
    }

    [Fact]
    public void BanksStayIndependentAndCornersOnlyBlendLocalLand()
    {
        var layout = Resolve(["g~s", "g~s", "g~s"]);
        var middle = layout.Shoreline.At(1, 1).Snow;
        Assert.Equal(0f, middle.Sample(0.08f, 0.5f, 0.23f));
        Assert.Equal(1f, middle.Sample(0.92f, 0.5f, 0.23f));
        Assert.Equal(0, middle.NorthWest);
        Assert.Equal(255, middle.NorthEast);

        var outer = Resolve(["ggs", "g~s", "gss"]).Shoreline.At(1, 1).Snow;
        Assert.Equal(170, outer.NorthEast);
        Assert.Equal(255, outer.SouthEast);
        var inner = Resolve(["g~~", "g~s", "ggg"]).Shoreline.At(1, 0).Snow;
        Assert.Equal(255, inner.SouthEast);
    }

    [Fact]
    public void SnowAtTheBoardEdgeUsesNearLandAndAmbiguousEdgesUseTheMapDefault()
    {
        var border = Resolve(["~~s", "~~s", "sss"]);
        Assert.Equal(255, border.Shoreline.At(0, 0).Snow.North);
        Assert.Equal(255, border.Shoreline.At(0, 0).Snow.NorthWest);
        Assert.Equal(0, Resolve(["~"]).Shoreline.At(0, 0).Snow.North);
        Assert.Equal(255, Resolve(["~"], ShorelineFamily.Snow).Shoreline.At(0, 0).Snow.North);
        Assert.Equal(0, Resolve(["~a"], ShorelineFamily.Snow).Shoreline.At(0, 0).Snow.East);
    }

    [Fact]
    public void VersionTwoTileOverridesTakePrecedenceAndInvalidOverridesFallBack()
    {
        var map = PredefinedMapCatalog.BuiltIn.Get("river-bend");
        const string source = """
            {"version":2,"width":5,"height":7,"shorelineGround":"grass","tiles":[
              {"x":2,"y":1,"terrain":"river","shorelineGround":"snow"},
              {"x":2,"y":2,"terrain":"river","shorelineGround":"grass"}
            ]}
            """;
        var layout = BoardVisuals.Load(map, source, Assert.Fail)!.Water!;
        Assert.Equal(255, layout.Shoreline.At(2, 1).Snow.North);
        Assert.Equal(128, layout.Shoreline.At(2, 1).Snow.South);
        Assert.Equal(128, layout.Shoreline.At(2, 2).Snow.North);
        Assert.Equal(0, layout.Shoreline.At(2, 2).Snow.South);
        var desert = BoardVisuals.Load(map, source.Replace("\"snow\"", "\"sand\""), Assert.Fail)!.Water!;
        Assert.Equal(255, desert.Shoreline.At(2, 1).Sand.North);
        Assert.Equal(128, desert.Shoreline.At(2, 1).Sand.South);
        Assert.Equal(0, desert.Shoreline.At(2, 1).Snow.North);

        foreach (string invalid in new[] { source.Replace("\"snow\"", "\"ice\""), source.Replace("\"version\":2", "\"version\":1"),
            source.Replace("\"x\":2,\"y\":1,\"terrain\":\"river\"", "\"x\":0,\"y\":0,\"terrain\":\"grass\"") })
        {
            var errors = new List<string>();
            Assert.Null(BoardVisuals.Load(map, invalid, errors.Add));
            Assert.Single(errors);
        }
    }

    [Fact]
    public void StaticCompositingPreservesFullyReplacedGroundAndHealthyFamilyIgnoresAppearance()
    {
        Assert.Equal(185, ShorelineArt.StaticChannel(0, 249, 255, 185, 42));
        Assert.Equal(72, ShorelineArt.StaticChannel(100, 0, 0, 185, 42));
        Assert.Equal(ShorelineFamily.Snow, ShorelineLayout.FamilyOf("snow-forest"));
        Assert.Equal(ShorelineFamily.Snow, ShorelineLayout.FamilyOf("snow-mountain"));
        Assert.Equal(ShorelineFamily.Grass, ShorelineLayout.FamilyOf("rock"));
        Assert.Equal(ShorelineFamily.Sand, ShorelineLayout.FamilyOf("sand"));
        TerrainType[,] terrain = { { TerrainType.Inaccessible, TerrainType.Playable } };
        var tiles = new Dictionary<BoardPosition, TileVisual> { [new(0, 0)] = Visual("lake"), [new(1, 0)] = Visual("snow") };
        var healthy = RenderBenchmarkFixtures.Evaluate(terrain, []).Board;
        var damaged = RenderBenchmarkFixtures.Evaluate(terrain, [(new(1, 0), new(TerrainType.Playable, PieceType.None, null, 1))]).Board;
        Assert.Equal(BoardVisuals.Anonymous(healthy, tiles).Water!.Shoreline.At(0, 0).Snow,
            BoardVisuals.Anonymous(damaged, tiles).Water!.Shoreline.At(0, 0).Snow);
    }

    private static TileVisual Visual(string terrain) => new(TileVariant.Original, false, false, terrain);

    private static WaterLayout Resolve(string[] rows, ShorelineFamily? defaultFamily = null) =>
        WaterLayout.Resolve(rows[0].Length, rows.Length, p => Visual(rows[p.Y][p.X] switch
        {
            '~' => "river",
            's' => "snow",
            'a' => "sand",
            'b' => "bridge",
            _ => "grass",
        }), defaultFamily)!;
}
