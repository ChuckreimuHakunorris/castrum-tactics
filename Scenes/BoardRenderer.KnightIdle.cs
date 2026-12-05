#nullable enable

using CastrumTactics.Domain;
using Godot;

public partial class BoardRenderer
{
    private KnightIdleSettings _knightIdleSettings = KnightIdleSettings.Defaults;
    private KnightIdleArt? _knightIdleArt;
    private float _knightIdleReviewTime = -1f;

    internal void SetKnightIdleTuning(KnightIdleSettings settings)
    {
        bool wasAnimated = _knightIdleSettings.UsesAnimation(_preferences.ReduceMotion);
        _knightIdleSettings = settings;
        _knightIdleArt?.Update(settings);
        if (wasAnimated != settings.UsesAnimation(_preferences.ReduceMotion)) RefreshKnightIdleMaterials();
    }

    // Test captures can freeze the vertex oscillators without affecting the presentation clock.
    private void SetKnightIdleReviewTime(float seconds)
    {
        if (!OS.IsDebugBuild()) return;
        _knightIdleReviewTime = seconds;
        _knightIdleArt?.SetReviewTime(seconds);
    }

    private void RefreshKnightIdleMaterials()
    {
        if (_piecesByCell is not { } pieces) return;
        foreach (var (position, _, _) in _pieceSprites)
            if (pieces[position.Y, position.X] is { Appearance.Type: PieceType.Knight } knight)
                ApplyKnightIdleMaterial(knight, position);
    }

    private void ApplyKnightIdleMaterial(RenderedPiece knight, BoardPosition position)
    {
        PlayerId owner = knight.Appearance.Owner!.Value;
        var art = GetPieceArt(PieceType.Knight);
        if (!_knightIdleSettings.UsesAnimation(_preferences.ReduceMotion))
        {
            knight.Sprite.Material = art.MaterialFor(owner);
            knight.Sprite.SelfModulate = Colors.White;
            return;
        }

        _knightIdleArt ??= new KnightIdleArt(art.RecolorMask, _knightIdleSettings, _knightIdleReviewTime);
        knight.Sprite.Material = _knightIdleArt.MaterialFor(owner);
        knight.Sprite.SelfModulate = new Color(KnightIdleArt.Phase(position, owner), 1f, 1f);
    }
}
