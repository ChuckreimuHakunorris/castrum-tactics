#nullable enable

using CastrumTactics.Domain;
using Godot;

public partial class BoardRenderer
{
    internal const float DefaultLastMoveOpacity = 0.60f;
    internal const float DefaultLastMovePeriod = 1.25f;
    private TurnPresentationContext? _resolvedFeedback;
    private Node2D? _lastMovePulse;
    private ShaderMaterial? _lastMoveMaterial;
    private float _lastMoveOpacity = DefaultLastMoveOpacity;
    private float _lastMovePeriod = DefaultLastMovePeriod;

    internal void SetResolvedFeedback(TurnPresentationContext? feedback)
    {
        _resolvedFeedback = feedback;
        UpdateLastMovePulse();
    }

    internal void SetLastMoveTuning(float opacity, float period)
    {
        _lastMoveOpacity = opacity;
        _lastMovePeriod = period;
        _lastMoveMaterial?.SetShaderParameter("peak_opacity", opacity);
        _lastMoveMaterial?.SetShaderParameter("period", period);
    }

    private void ApplyLastMoveMotion() => _lastMoveMaterial?.SetShaderParameter("animated",
        !_preferences.ReduceMotion && _preferences.PlayTurnResolutionAnimations);

    private void UpdateLastMovePulse()
    {
        if (PresentationBlocked || _resolvedFeedback is not { } feedback ||
            !ReferenceEquals(_board, feedback.Turn.After.Board) || _piecesByCell is not { } pieces)
        {
            _lastMovePulse?.Hide();
            return;
        }

        var viewer = feedback.SharedDevice ? _activePlayer : feedback.Perspective;
        bool playerOne = viewer == PlayerId.PlayerOne;
        var target = playerOne ? feedback.Turn.PlayerTwo : feedback.Turn.PlayerOne;
        var opponent = playerOne ? PlayerId.PlayerTwo : PlayerId.PlayerOne;
        if (pieces[target.Y, target.X] is not { } piece || piece.Appearance.Owner == viewer)
        {
            _lastMovePulse?.Hide();
            return;
        }

        // The tint inherits the exact sprite transform and draws beneath foreground bridge rails and trees.
        if (_lastMovePulse is null)
        {
            _lastMoveMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/last_move_pulse.gdshader") };
            _lastMovePulse = new Node2D { Name = "OpponentLastMovePulse", Material = _lastMoveMaterial };
            _lastMovePulse.Draw += DrawLastMovePulse;
            piece.Sprite.AddChild(_lastMovePulse);
            SetLastMoveTuning(_lastMoveOpacity, _lastMovePeriod);
            ApplyLastMoveMotion();
        }
        else if (_lastMovePulse.GetParent() != piece.Sprite)
        {
            _lastMovePulse.Reparent(piece.Sprite, keepGlobalTransform: false);
            _lastMovePulse.QueueRedraw();
        }

        _lastMoveMaterial!.SetShaderParameter("opponent_color", FactionPalette.GetColor(opponent));
        _lastMovePulse.Show();
    }

    private void DrawLastMovePulse()
    {
        if (_lastMovePulse is { } pulse && pulse.GetParent() is Sprite2D sprite)
            pulse.DrawTextureRect(sprite.Texture, sprite.GetRect(), tile: false);
    }
}
