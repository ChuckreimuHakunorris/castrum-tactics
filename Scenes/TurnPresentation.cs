#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using CastrumTactics.Domain;
using CastrumTactics.Domain.Session;

internal enum TurnEffectGroup { Camera, Primary, Consequences, Feedback }

internal sealed record TurnPresentationContext(IGameSession Session, ResolvedTurn Turn,
    PresentationPreferences Preferences, PlayerId Perspective, bool SharedDevice)
{
    internal bool Animate => Preferences.PlayTurnResolutionAnimations && !Preferences.ReduceMotion;

    internal IEnumerable<BoardPosition> EventPositions()
    {
        // The record holds the actual choices even if an action leaves no surviving piece.
        yield return Turn.PlayerOne;
        if (Turn.PlayerTwo != Turn.PlayerOne) yield return Turn.PlayerTwo;
        if (Turn.AutomaticDraftCollision is { } collision) yield return collision;
        if (Turn.MainBeforeSupport is not { } ordinary) yield break;
        for (int y = 0; y < ordinary.Height; y++)
            for (int x = 0; x < ordinary.Width; x++)
            {
                var cell = new BoardPosition(x, y);
                if (cell != Turn.PlayerOne && cell != Turn.PlayerTwo &&
                    ordinary.GetCell(cell) != Turn.After.Board.GetCell(cell)) yield return cell;
            }
    }
}

internal interface ITurnEffect
{
    // Effects return true when complete. They can opt out of blocking for persistent visuals.
    TurnEffectGroup Group { get; }
    bool Blocking => true;
    bool UsesScaledTime => true;
    bool Applies(TurnPresentationContext context);
    bool Start(TurnPresentationContext context, bool animate);
    bool Advance(double seconds);
    void Cancel();
}

internal sealed class TurnPresentation(Action<string> warn, params ITurnEffect[] effects)
{
    private const double GroupTimeoutSeconds = 3;
    private readonly ITurnEffect[] _effects = effects.OrderBy(effect => effect.Group).ToArray();
    private readonly List<ITurnEffect> _active = [];
    private readonly List<ITurnEffect> _ambient = [];
    private TurnPresentationContext? _context;
    private Action<TurnPresentationContext>? _publish;
    private int _next;
    private double _realElapsed;
    private double _speed = TurnAnimationTiming.Default;

    internal bool Active => _context is not null;
    internal bool NeedsProcess => Active || _ambient.Count > 0;
    internal TurnPresentationContext? Current => _context;

    internal void Present(TurnPresentationContext context, Action<TurnPresentationContext> publish)
    {
        Discard();
        _context = context;
        UpdateSpeed(context.Preferences.TurnAnimationSpeed);
        _publish = publish;
        try { StartGroups(context); }
        catch (Exception exception) { Recover(exception.Message); }
    }

    internal void Advance(double seconds)
    {
        if (_context is null && _ambient.Count == 0) return;
        try
        {
            AdvanceEffects(_ambient, seconds);
            if (_context is not { } context) return;
            _realElapsed += seconds;
            AdvanceEffects(_active, seconds);
            if (_active.Count == 0) StartGroups(context);
            else if (_realElapsed >= GroupTimeoutSeconds) Recover("Effect group did not complete.");
        }
        catch (Exception exception) { Recover(exception.Message); }
    }

    // Future frames consume the new speed without changing any effect's accumulated progress.
    internal void UpdateSpeed(double speed) => _speed = TurnAnimationTiming.Normalize(speed);

    internal void CompleteImmediately()
    {
        if (_context is not { } context) return;
        Present(context with { Preferences = context.Preferences with { PlayTurnResolutionAnimations = false } }, _publish!);
    }

    internal void Discard()
    {
        _context = null;
        _publish = null;
        _next = 0;
        CancelEffects(_active);
        CancelEffects(_ambient);
    }

    private void StartGroups(TurnPresentationContext context)
    {
        while (_next < _effects.Length)
        {
            _realElapsed = 0;
            var group = _effects[_next].Group;
            do
            {
                ITurnEffect effect = _effects[_next++];
                if (!effect.Applies(context)) continue;
                var pending = effect.Blocking ? _active : _ambient;
                // Register before starting so a partially started effect can be cancelled on failure.
                pending.Add(effect);
                if (effect.Start(context, context.Animate)) pending.RemoveAt(pending.Count - 1);
                else if (!context.Animate) throw new InvalidOperationException("An immediate turn effect did not complete.");
            } while (_next < _effects.Length && _effects[_next].Group == group);
            if (_active.Count > 0) return;
        }
        Publish();
    }

    private void AdvanceEffects(List<ITurnEffect> pending, double seconds)
    {
        for (int i = 0; i < pending.Count;)
            if (pending[i].Advance(pending[i].UsesScaledTime ? seconds * _speed : seconds)) pending.RemoveAt(i);
            else i++;
    }

    private void CancelEffects(List<ITurnEffect> pending)
    {
        foreach (ITurnEffect effect in pending)
        {
            try { effect.Cancel(); }
            catch (Exception exception) { warn($"Turn effect cancellation failed: {exception.Message}"); }
        }
        pending.Clear();
    }

    private void Recover(string reason)
    {
        warn($"Turn presentation skipped: {reason}");
        CancelEffects(_active);
        CancelEffects(_ambient);
        Publish();
    }

    private void Publish()
    {
        var context = _context;
        var publish = _publish;
        _context = null;
        _publish = null;
        _next = 0;
        if (context is not null) publish!(context);
    }
}
