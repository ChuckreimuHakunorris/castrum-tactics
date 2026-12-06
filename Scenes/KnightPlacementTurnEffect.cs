#nullable enable

using System;
using CastrumTactics.Domain;
using CastrumTactics.Domain.Session;
using Godot;

internal sealed record KnightPlacementSettings(
    bool Enabled = true, double BaseDuration = 0.4, double FadeDuration = 0.3,
    bool Descend = true, float Elevation = 0.03f, double TouchdownDuration = 0.4, float DescentPower = 2,
    float ShadowOpacity = 0.19f, bool Stars = true, int StarCount = 5, float StarSize = 0.06f,
    float SizeVariation = 0.3f, float StarOpacity = 0.9f, float Drift = 0.12f, float Rise = 0.09f,
    double Lifetime = 0.3, double Spread = 0.1)
{
    internal static readonly Color DefaultStarColor = new("#fff0ad");
    internal static readonly KnightPlacementSettings Defaults = new();
    internal Color StarColor { get; init; } = DefaultStarColor;

    internal bool Moves => Descend && Elevation > 0;
    internal int DrawnStars => Stars ? StarCount : 0;

    internal double Duration
    {
        get
        {
            double components = Math.Max(FadeDuration, Moves ? TouchdownDuration : 0);
            if (DrawnStars > 0) components = Math.Max(components, Lifetime + LastEmission);
            return components * BaseDuration / Defaults.BaseDuration;
        }
    }

    internal double LastEmission => DrawnStars > 1 ? Spread : 0;
    internal double TimelineTime(double seconds) => seconds * Defaults.BaseDuration / BaseDuration;

    internal float OpacityAt(double seconds) => (float)SmoothStep(seconds / FadeDuration);

    internal float ElevationAt(double seconds) =>
        Moves ? Elevation * MathF.Pow(1 - (float)Math.Clamp(seconds / TouchdownDuration, 0, 1), DescentPower) : 0;

    internal static double SmoothStep(double value)
    {
        double p = Math.Clamp(value, 0, 1);
        return p * p * (3 - 2 * p);
    }
}

internal sealed class KnightPlacementTurnEffect(BoardRenderer board) : ITurnEffect
{
    private KnightPlacementSettings? _running;
    private double _elapsed;
    internal KnightPlacementSettings Settings { get; set; } = KnightPlacementSettings.Defaults;

    public TurnEffectGroup Group => TurnEffectGroup.Primary;

    public bool Applies(TurnPresentationContext context) => Settings.Enabled &&
        context.Turn is { Phase: MatchPhase.Main, MainBeforeSupport: not null } turn && turn.PlayerOne != turn.PlayerTwo;

    public bool Start(TurnPresentationContext context, bool animate)
    {
        if (!animate) return true;
        var turn = context.Turn;
        var first = Placement(turn, turn.PlayerOne, PlayerId.PlayerOne);
        var second = Placement(turn, turn.PlayerTwo, PlayerId.PlayerTwo);
        if (first is null && second is null) return true;

        _running = Settings;
        _elapsed = 0;
        board.BeginKnightPlacements(turn.MainBeforeSupport!, first, second, _running);
        return false;
    }

    internal static BoardPosition? Placement(ResolvedTurn turn, BoardPosition choice, PlayerId player)
    {
        if (turn.Phase != MatchPhase.Main || turn.PlayerOne == turn.PlayerTwo ||
            turn.MainBeforeSupport is not { } ordinary) return null;

        // A newly owned knight on a previously occupied cell is a capture, even if it survives support.
        return turn.Before.Board.GetCell(choice).Piece == PieceType.None &&
            ordinary.GetCell(choice) is { Piece: PieceType.Knight, Owner: { } owner } && owner == player
            ? choice : null;
    }

    public bool Advance(double seconds)
    {
        var settings = _running!;
        _elapsed += seconds;
        if (_elapsed < settings.Duration)
        {
            board.ApplyKnightPlacementFrame(settings.TimelineTime(_elapsed), settings);
            return false;
        }

        board.EndKnightPlacements(keepSprites: true);
        _running = null;
        return true;
    }

    public void Cancel()
    {
        if (_running is null) return;
        _running = null;
        board.EndKnightPlacements(keepSprites: false);
    }
}
