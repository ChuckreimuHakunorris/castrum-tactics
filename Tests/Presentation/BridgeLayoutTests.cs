using CastrumTactics.Domain;
using CastrumTactics.RenderingBenchmarks;
using Godot;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class BridgeLayoutTests
{
    [Theory]
    [InlineData("ew")]
    [InlineData("ns")]
    public void RectanglesUseOnlyExteriorWaterEdgesAtEveryWidthAndLength(string shape)
    {
        bool horizontal = shape == "ew";
        foreach (int width in new[] { 1, 2, 3, 4 })
        {
            foreach (int length in new[] { 1, 2, 3, 5 })
            {
                var fixture = BridgeReviewFixture.Create(shape, width, length, "mixed");
                var bridge = fixture.Visuals.Bridges!;
                Assert.Equal(width * length, bridge.Decks.Count);
                Assert.Equal(2 * length, bridge.Railings.Count);
                Assert.Equal((length - 1) * width + (width - 1) * length, bridge.InternalEdges.Count);
                var expected = new HashSet<BridgeEdge>();
                for (int along = 2; along < 2 + length; along++)
                {
                    expected.Add(horizontal ? new(new(along, 2), BridgeSide.North) : new(new(2, along), BridgeSide.West));
                    expected.Add(horizontal ? new(new(along, 1 + width), BridgeSide.South) : new(new(1 + width, along), BridgeSide.East));
                }
                Assert.True(expected.SetEquals(bridge.Railings));
                Assert.All(bridge.Decks, deck => Assert.True(fixture.Visuals.Water!.At(deck.Position)?.Bridge));
                foreach (var edge in bridge.Railings)
                {
                    var tile = new Rect2(edge.Position.X, edge.Position.Y, 1, 1);
                    var railing = BridgeArt.RailingBounds(tile, edge.Side, edge.Horizontal ? 0.2f : 31f / 256);
                    if (edge.Side == BridgeSide.South)
                    {
                        Assert.True(tile.Encloses(railing));
                        Assert.Equal(tile.End.Y, railing.End.Y);
                        continue;
                    }
                    Assert.False(railing.Intersects(tile));
                    Assert.All(bridge.Decks, deck => Assert.False(railing.Intersects(new Rect2(deck.Position.X, deck.Position.Y, 1, 1))));
                }
            }
        }
    }

    [Theory]
    [InlineData(0, 20, 20, 20, 5)]
    [InlineData(1, 40, 25, 5, 20)]
    [InlineData(2, 20, 40, 20, 5)]
    [InlineData(3, 15, 25, 5, 20)]
    public void RailBoundsHoldTheirSpecifiedTileEdge(int side, int x, int y, int width, int height)
    {
        var tile = new Rect2(20, 25, 20, 20);
        Assert.Equal(new Rect2(x, y, width, height), BridgeArt.RailingBounds(tile, (BridgeSide)side, 0.25f));
    }

    [Fact]
    public void MixedStepsAllowPerpendicularAndOppositeRailsOnWaterOnly()
    {
        string[] rows = ["~ee~", "n~~~", "~ee~", "mfng"];
        var layout = BridgeLayout.Resolve(rows[0].Length, rows.Length, p => rows[p.Y][p.X] switch
        {
            'e' => new(TileVariant.Original, false, false, "bridge", "ew"),
            'n' => new(TileVariant.Original, false, false, "bridge", "ns"),
            '~' => new(TileVariant.Original, false, false, p.X == 1 ? "lake" : "river"),
            'f' => new(TileVariant.Original, false, false, "forest"),
            'm' => new(TileVariant.Original, false, false, "mountain"),
            _ => default,
        })!;
        BridgeEdge[] expected = [new(new(1, 0), BridgeSide.South), new(new(2, 0), BridgeSide.South),
            new(new(0, 1), BridgeSide.East), new(new(1, 2), BridgeSide.North), new(new(2, 2), BridgeSide.North)];
        Assert.Equal(expected, layout.Railings);
        Assert.Contains(new BridgeEdge(new(2, 2), BridgeSide.South), layout.InternalEdges);
    }

    [Fact]
    public void DamageReusesTheBridgeAndWaterLayoutAndOnlyHidesTheDestroyedBridgeGrave()
    {
        var fixture = BridgeReviewFixture.Create("damage", 0, 0, "grass");
        var initial = fixture.State(0);
        var railings = fixture.Visuals.Bridges!.Railings;
        var water = fixture.Visuals.Water;
        var damaged = fixture.State(1);
        var position = new BoardPosition(7, 1);
        var bridge = fixture.Visuals.At(position);
        var gone = damaged.Board.GetCell(position);
        Assert.Equal(PieceType.Grave, gone.Piece);
        Assert.Equal(0, gone.GroundHealth);
        Assert.Null(gone.Owner);
        Assert.Equal(TerrainType.Playable, gone.Terrain);
        Assert.False(gone.IsPlayable);
        Assert.DoesNotContain(position, damaged.GetLegalSelections(PlayerId.PlayerOne));
        Assert.DoesNotContain(position, damaged.GetLegalSelections(PlayerId.PlayerTwo));
        Assert.True(BridgeArt.HideGrave(gone, bridge));
        Assert.False(BridgeArt.HideGrave(gone, default));
        Assert.False(BridgeArt.HideGrave(new(gone.Terrain, gone.Piece, gone.Owner, 1), bridge));
        Assert.False(BridgeArt.HideGrave(initial.Board.GetCell(position), bridge));
        Assert.Same(water, fixture.Visuals.Water);
        Assert.Same(railings, fixture.Visuals.Bridges.Railings);
        foreach (var deck in fixture.Visuals.Bridges.Decks)
            for (int stage = 0; stage <= 3; stage++)
            {
                var cell = new CellState(gone.Terrain, gone.Piece, gone.Owner, 3 - stage);
                string path = BoardTerrainArt.GetTexturePath(cell, fixture.Visuals.At(deck.Position));
                Assert.EndsWith($"Water/bridge-{(deck.Orientation == BridgeOrientation.EastWest ? "ew" : "ns")}{(stage > 0 ? $"-{stage}" : "")}.png", path);
            }
    }
}
