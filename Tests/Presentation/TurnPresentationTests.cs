using CastrumTactics.Domain;
using CastrumTactics.Domain.Session;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class TurnPresentationTests
{
    public static IEnumerable<object[]> Speeds => Enumerable.Range(10, 21).Select(tenths => new object[] { tenths / 10.0 });

    [Theory]
    [MemberData(nameof(Speeds))]
    public void ScalesCameraAndPrimaryExactlyOnce(double speed)
    {
        var context = ResolveDraft(new PresentationPreferences(TurnAnimationSpeed: speed));
        List<string> log = [];
        var turns = new TurnPresentation(log.Add,
            new Effect("camera", TurnEffectGroup.Camera, log, duration: CameraTurnEffect.DefaultDurationSeconds),
            new Effect("placement", TurnEffectGroup.Primary, log, duration: 0.4));
        turns.Present(context, _ => log.Add("publish"));
        turns.Advance(0.349 / speed);
        Assert.Equal(["camera"], log);
        turns.Advance(0.002 / speed);
        Assert.Equal(["camera", "placement"], log);
        turns.Advance(0.399 / speed);
        Assert.Equal(["camera", "placement"], log);
        turns.Advance(0.002 / speed);
        Assert.Equal(["camera", "placement", "publish"], log);
    }

    [Fact]
    public void SpeedChangesKeepProgressAndWatchdogUsesUnscaledTime()
    {
        var context = ResolveDraft();
        List<string> log = [];
        var turns = new TurnPresentation(log.Add, new Effect("placement", TurnEffectGroup.Primary, log, duration: 0.4));
        turns.Present(context, _ => log.Add("publish"));
        turns.Advance(0.1);
        turns.UpdateSpeed(2);
        turns.Advance(0.149);
        Assert.True(turns.Active);
        turns.Advance(0.002);
        Assert.Equal(["placement", "publish"], log);

        var stalled = new TurnPresentation(log.Add, new Effect("stalled", TurnEffectGroup.Primary, log, duration: 20));
        stalled.Present(context, _ => log.Add("recovered"));
        stalled.UpdateSpeed(3);
        stalled.Advance(2.99);
        Assert.True(stalled.Active);
        stalled.Advance(0.02);
        Assert.Equal("recovered", log[^1]);
    }

    [Fact]
    public void StartsConcurrentEffectsAndWaitsForBothBeforeNextGroup()
    {
        List<string> log = [];
        var context = ResolveDraft();
        var turns = new TurnPresentation(log.Add,
            new Effect("consequence", TurnEffectGroup.Consequences, log, duration: 1),
            new Effect("one", TurnEffectGroup.Primary, log, duration: 1),
            new Effect("camera", TurnEffectGroup.Camera, log, duration: 1),
            new Effect("two", TurnEffectGroup.Primary, log, duration: 2),
            new Effect("feedback", TurnEffectGroup.Feedback, log, duration: 30, blocking: false),
            new Effect("skip", TurnEffectGroup.Camera, log, applies: false));

        turns.Present(context, completed =>
        {
            Assert.Same(context.Turn.After, completed.Session.Current);
            log.Add("publish");
        });
        Assert.Equal(["camera"], log);
        Assert.True(turns.Active);
        turns.Advance(1);
        Assert.Equal(["camera", "one", "two"], log);
        turns.Advance(1);
        Assert.True(turns.Active);
        Assert.Equal(3, log.Count);
        turns.Advance(1);
        Assert.Equal("consequence", log[^1]);
        turns.Advance(1);
        Assert.Equal(["camera", "one", "two", "consequence", "feedback", "publish"], log);
        Assert.False(turns.Active);
        Assert.True(turns.NeedsProcess);
        turns.Discard();
        Assert.False(turns.NeedsProcess);
        Assert.Equal("cancel feedback", log[^1]);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void PreferencesAndEmptyPlansPublishSynchronously(bool reduced, bool enabled)
    {
        var context = ResolveDraft(new PresentationPreferences(ReduceMotion: reduced, PlayTurnResolutionAnimations: enabled));
        List<string> log = [];
        var turns = new TurnPresentation(log.Add, new Effect("camera", TurnEffectGroup.Camera, log, duration: 2));
        turns.Present(context, _ => log.Add("publish"));
        Assert.Equal(["camera immediate", "publish"], log);
        Assert.False(turns.NeedsProcess);
        new TurnPresentation(log.Add).Present(context, _ => log.Add("empty"));
        Assert.Equal("empty", log[^1]);
    }

    [Fact]
    public void DiscardAndSupersessionCannotPublishAnObsoleteRound()
    {
        var old = ResolveDraft();
        var replacement = ResolveDraft();
        List<string> log = [];
        var turns = new TurnPresentation(log.Add, new Effect("camera", TurnEffectGroup.Camera, log, duration: 2));
        turns.Present(old, _ => log.Add("old"));
        turns.Present(replacement, context =>
        {
            Assert.Same(replacement.Session, context.Session);
            log.Add("new");
        });
        turns.CompleteImmediately();
        turns.CompleteImmediately();
        turns.Advance(1);
        Assert.DoesNotContain("old", log);
        Assert.Single(log, line => line == "new");
        Assert.False(turns.Active);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedOrMissingCompletionReleasesTheAuthoritativeOutcome(bool fail)
    {
        List<string> log = [];
        var context = ResolveDraft();
        var turns = new TurnPresentation(log.Add, new Effect("broken", TurnEffectGroup.Camera, log, duration: 60, fail: fail));
        turns.Present(context, finished =>
        {
            Assert.Same(context.Turn.After.Board, finished.Turn.After.Board);
            log.Add("publish");
        });
        turns.Advance(4);
        Assert.Contains(log, line => line.StartsWith("Turn presentation skipped", StringComparison.Ordinal));
        Assert.Contains("cancel broken", log);
        Assert.Equal("publish", log[^1]);
        Assert.False(turns.Active);
    }

    [Fact]
    public void RecordsResolvedTargetsEvenWhenBothActionsCollide()
    {
        var context = ResolveDraft(collide: true);
        Assert.Equal(context.Turn.PlayerOne, context.Turn.PlayerTwo);
        Assert.Equal(context.Turn.PlayerOne, Assert.Single(context.EventPositions()));
        Assert.Equal(PieceType.Grave, context.Turn.After.Board.GetCell(context.Turn.PlayerOne).Piece);
    }

    private static TurnPresentationContext ResolveDraft(PresentationPreferences? preferences = null, bool collide = false)
    {
        var session = new LocalGameSession(PredefinedMapCatalog.BuiltIn.Get("great-divide").Definition, RuleSet.Classic);
        var before = session.Current;
        Assert.Equal(SessionCommandResult.Accepted, session.SubmitOpeningSelection(new(PlayerId.PlayerOne,
            before.EligiblePositions[0], before.RoundId)));
        Assert.Null(session.LatestResolution);
        Assert.Equal(SessionCommandResult.Accepted, session.SubmitOpeningSelection(new(PlayerId.PlayerTwo,
            before.EligiblePositions[collide ? 0 : 1], before.RoundId)));
        return new(session, session.LatestResolution!, preferences ?? new(), PlayerId.PlayerOne, true);
    }

    private sealed class Effect(string name, TurnEffectGroup group, List<string> log, double duration = 0,
        bool blocking = true, bool applies = true, bool fail = false) : ITurnEffect
    {
        private double _elapsed;
        public TurnEffectGroup Group => group;
        public bool Blocking => blocking;
        public bool Applies(TurnPresentationContext context) => applies;
        public bool Start(TurnPresentationContext context, bool animate)
        {
            log.Add(animate ? name : $"{name} immediate");
            if (fail) throw new InvalidOperationException("failed to start");
            _elapsed = 0;
            return !animate || duration == 0;
        }
        public bool Advance(double seconds) => (_elapsed += seconds) >= duration;
        public void Cancel() => log.Add($"cancel {name}");
    }
}
