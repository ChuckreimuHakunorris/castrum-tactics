using CastrumTactics.Domain;
using CastrumTactics.Domain.Session;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class KnightPlacementTests
{
    [Fact]
    public void UsesBothAuthoritativeMainPlacementsAndExcludesDraftAndConversions()
    {
        var session = new LocalGameSession(PredefinedMapCatalog.BuiltIn.Get("demonstration").Definition, RuleSet.Classic);
        Submit(1, 1, 3, 2, opening: true);
        Assert.Null(Placement(session.LatestResolution!, PlayerId.PlayerOne));
        Submit(4, 0, 5, 3, opening: true);
        Submit(2, 2, 4, 1);
        Assert.Equal(new BoardPosition(2, 2), Placement(session.LatestResolution!, PlayerId.PlayerOne));
        Assert.Equal(new BoardPosition(4, 1), Placement(session.LatestResolution!, PlayerId.PlayerTwo));
        Submit(2, 2, 4, 1);
        Assert.Null(Placement(session.LatestResolution!, PlayerId.PlayerOne));
        Assert.Null(Placement(session.LatestResolution!, PlayerId.PlayerTwo));

        void Submit(int x1, int y1, int x2, int y2, bool opening = false)
        {
            long round = session.Current.RoundId;
            Assert.Equal(SessionCommandResult.Accepted, opening
                ? session.SubmitOpeningSelection(new(PlayerId.PlayerOne, new(x1, y1), round))
                : session.SubmitMainPhaseSelection(new(PlayerId.PlayerOne, new(x1, y1), round)));
            Assert.Equal(SessionCommandResult.Accepted, opening
                ? session.SubmitOpeningSelection(new(PlayerId.PlayerTwo, new(x2, y2), round))
                : session.SubmitMainPhaseSelection(new(PlayerId.PlayerTwo, new(x2, y2), round)));
        }
    }

    [Fact]
    public void OriginMustBeEmptyAndDistinctEvenWhenAnOrdinaryOutcomeContainsAKnight()
    {
        var session = new LocalGameSession(PredefinedMapCatalog.BuiltIn.Get("open-meadow").Definition, RuleSet.Classic);
        var draft = session.Current;
        var before = draft.PreviewDraft(draft.EligiblePositions[0], draft.EligiblePositions[1]);
        var occupied = draft.EligiblePositions[1];
        var empty = before.GetMainPhaseLegalSelections(PlayerId.PlayerOne)
            .First(cell => before.Board.GetCell(cell).Piece == PieceType.None);
        var knight = new CellState(TerrainType.Playable, PieceType.Knight, PlayerId.PlayerOne, 3);
        var ordinary = before.Board.WithResolvedCells([(occupied, knight), (empty, knight)]);
        // Model a subsequent support removal by leaving the placed knight absent from the final board.
        Assert.Equal(empty, Placement(new ResolvedTurn(before, before, empty, occupied, ordinary, null), PlayerId.PlayerOne));
        Assert.Null(Placement(new ResolvedTurn(before, before, occupied, empty, ordinary, null), PlayerId.PlayerOne));
        Assert.Null(Placement(new ResolvedTurn(before, before, empty, empty, ordinary, null), PlayerId.PlayerOne));
    }

    [Fact]
    public void FadeAndEasedDescentResolveExactlyAndParticleTailControlsCompletion()
    {
        var settings = KnightPlacementSettings.Defaults;
        Assert.Equal(0.4, settings.Duration, precision: 8);
        Assert.Equal(0, settings.OpacityAt(0));
        Assert.Equal(0.03f, settings.ElevationAt(0));
        Assert.InRange(settings.OpacityAt(0.15), 0.49f, 0.51f);
        Assert.InRange(settings.ElevationAt(0.2), 0.0074f, 0.0076f);
        Assert.Equal(1, settings.OpacityAt(0.3));
        Assert.Equal(0, settings.ElevationAt(0.4));
        Assert.Equal(0, settings.ElevationAt(2));
        Assert.Equal(0, (settings with { Elevation = 0 }).ElevationAt(0));
        Assert.Equal(0.55, (settings with { Lifetime = 0.45 }).Duration, precision: 8);
        Assert.Equal(0.8, (settings with { BaseDuration = 0.8 }).Duration, precision: 8);
        Assert.Equal(0.3, (settings with { Stars = false, Descend = false }).Duration, precision: 8);
    }

    private static BoardPosition? Placement(ResolvedTurn turn, PlayerId player) =>
        KnightPlacementTurnEffect.Placement(turn, player == PlayerId.PlayerOne ? turn.PlayerOne : turn.PlayerTwo, player);
}
