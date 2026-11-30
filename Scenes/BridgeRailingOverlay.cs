#nullable enable

using System.Collections.Generic;
using CastrumTactics.Domain;
using Godot;

internal sealed class BridgeRailingOverlay
{
    private readonly Node2D _canvas;
    private readonly Texture2D _rail = BridgeArt.RailingTexture(horizontal: true);
    private readonly HashSet<BoardPosition> _lowerEdges = [];
    private readonly HashSet<BoardPosition> _maskedEdges = [];
    private readonly Dictionary<(Texture2D Art, Vector2 Size), Batch> _batches = [];
    private BridgeLayout? _layout;
    private Shader? _shader;
    private float _height;

    internal BridgeRailingOverlay(Node parent, int layer)
    {
        _canvas = new Node2D { Name = "LowerBridgeRailings", ZIndex = layer };
        _canvas.Draw += DrawUnmasked;
        parent.AddChild(_canvas);
    }

    internal void Hide() => _canvas.Hide();

    internal void Fit(Vector2 origin, float pitch)
    {
        _canvas.Position = origin;
        _canvas.Scale = Vector2.One * pitch;
    }

    internal void Update(BridgeLayout? layout, BridgeSettings settings,
        List<(BoardPosition Position, Sprite2D Sprite, float Footprint)> pieces)
    {
        if (!ReferenceEquals(_layout, layout))
        {
            _layout = layout;
            _lowerEdges.Clear();
            if (layout is not null)
                foreach (var edge in layout.Railings)
                    if (edge.Side == BridgeSide.South) _lowerEdges.Add(edge.Position);
        }

        if (!settings.Railings || _lowerEdges.Count == 0)
        {
            Hide();
            return;
        }

        bool heightChanged = _height != settings.HorizontalHeight;
        _height = settings.HorizontalHeight;
        foreach (var batch in _batches.Values) batch.Positions.Clear();
        _maskedEdges.Clear();
        foreach (var (position, sprite, footprint) in pieces)
        {
            if (!_lowerEdges.Contains(position)) continue;
            var textureSize = sprite.Texture.GetSize();
            Vector2 size = textureSize * FactionPieceArt.GetScale(textureSize, Vector2.One, footprint);
            if ((1 + size.Y) / 2 <= 1 - _height) continue;

            GetBatch(sprite.Texture, size).Positions.Add(position);
            _maskedEdges.Add(position);
        }

        foreach (var batch in _batches.Values)
        {
            if (heightChanged) batch.Material.SetShaderParameter("railing_height", _height);
            batch.Canvas.Visible = batch.Positions.Count > 0;
            batch.Canvas.QueueRedraw();
        }
        _canvas.Show();
        _canvas.QueueRedraw();
    }

    private Batch GetBatch(Texture2D art, Vector2 size)
    {
        if (_batches.TryGetValue((art, size), out var batch)) return batch;
        _shader ??= GD.Load<Shader>("res://Shaders/bridge_railing_overlap.gdshader");
        var material = new ShaderMaterial { Shader = _shader };
        material.SetShaderParameter("piece_art", art);
        material.SetShaderParameter("piece_size", size);
        material.SetShaderParameter("railing_height", _height);
        var canvas = new Node2D { Material = material };
        batch = new Batch(canvas, material);
        canvas.Draw += () =>
        {
            foreach (var position in batch.Positions) DrawRail(canvas, position);
        };
        _canvas.AddChild(canvas);
        _batches.Add((art, size), batch);
        return batch;
    }

    private void DrawUnmasked()
    {
        foreach (var position in _lowerEdges)
            if (!_maskedEdges.Contains(position)) DrawRail(_canvas, position);
    }

    private void DrawRail(CanvasItem canvas, BoardPosition position) =>
        canvas.DrawTextureRect(_rail, BridgeArt.RailingBounds(new(position.X, position.Y, 1, 1), BridgeSide.South, _height), false);

    private sealed record Batch(Node2D Canvas, ShaderMaterial Material)
    {
        internal List<BoardPosition> Positions { get; } = [];
    }
}
