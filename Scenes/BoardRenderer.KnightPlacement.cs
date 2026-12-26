#nullable enable

using System;
using CastrumTactics.Domain;
using Godot;

public partial class BoardRenderer
{
    private static readonly Vector4 NoPlacementReflection = new(-1, -1, 1, 0);
    private static Texture2D? _placementStarTexture;
    private static Texture2D? _placementShadowTexture;
    private BoardState? _placementSource;
    private BoardPosition? _placementOne;
    private BoardPosition? _placementTwo;
    private KnightPlacementSettings? _placing;
    private double _placementTime;
    private Node2D? _placementStars;
    private Node2D? _placementShadows;

    internal void BeginKnightPlacements(BoardState ordinary, BoardPosition? first, BoardPosition? second,
        KnightPlacementSettings settings)
    {
        var board = _board ?? throw new InvalidOperationException("Placement requires a displayed board.");
        _placementSource = ordinary;
        _placementOne = first;
        _placementTwo = second;
        _placing = settings;

        // Project just the two primary outcomes onto the displayed board. Final publication keeps
        // surviving sprites by appearance and removes any knights subsequently eliminated by support.
        UpdatePieceSprites(board);
        ApplyKnightPlacementFrame(0, settings);
        UpdateWaterReflections(board);

        if (settings.DrawnStars > 0)
        {
            _placementStarTexture ??= CreatePlacementTexture(star: true);
            _placementStars ??= CreatePlacementCanvas("PlacementStars", PieceLayer, DrawPlacementStars);
            _placementStars.Show();
        }
        if (settings.Moves && settings.ShadowOpacity > 0)
        {
            _placementShadowTexture ??= CreatePlacementTexture(star: false);
            _placementShadows ??= CreatePlacementCanvas("PlacementShadows", GridLayer, DrawPlacementShadows);
            _placementShadows.Show();
        }
    }

    internal void ApplyKnightPlacementFrame(double seconds, KnightPlacementSettings settings)
    {
        _placementTime = seconds;
        float opacity = settings.OpacityAt(seconds);
        float elevation = settings.ElevationAt(seconds);
        var geometry = GetGeometry(_board!);
        ApplyPlacementSprite(_placementOne, geometry, opacity, elevation);
        ApplyPlacementSprite(_placementTwo, geometry, opacity, elevation);
        if (_visuals?.Water is { } water && _reflectionRendering)
        {
            Vector4 first = PlacementReflection(water, _placementOne, opacity, elevation);
            Vector4 second = PlacementReflection(water, _placementTwo, opacity, elevation);
            if (first != NoPlacementReflection || second != NoPlacementReflection)
                _waterSurface?.SetPlacementReflections(first, second);
        }
        _placementStars?.QueueRedraw();
        _placementShadows?.QueueRedraw();
    }

    internal void EndKnightPlacements(bool keepSprites)
    {
        _placing = null;
        _placementSource = null;
        _placementStars?.Hide();
        _placementShadows?.Hide();
        if (_board is { } board && IsInsideTree())
        {
            var geometry = GetGeometry(board);
            ApplyPlacementSprite(_placementOne, geometry, 1, 0);
            ApplyPlacementSprite(_placementTwo, geometry, 1, 0);
            if (_visuals?.Water is not null)
                _waterSurface?.SetPlacementReflections(NoPlacementReflection, NoPlacementReflection);
            if (!keepSprites)
            {
                UpdatePieceSprites(board);
                UpdateWaterReflections(board);
            }
        }
        _placementOne = _placementTwo = null;
    }

    private void RefreshKnightPlacementFrame()
    {
        if (_placing is { } settings) ApplyKnightPlacementFrame(_placementTime, settings);
    }

    private void ApplyPlacementSprite(BoardPosition? choice, BoardGeometry geometry, float opacity, float elevation)
    {
        if (choice is not { } cell || _piecesByCell?[cell.Y, cell.X] is not { } piece) return;
        Rect2 tile = geometry.GetCellRect(cell);
        piece.Sprite.Position = tile.GetCenter() - new Vector2(0, tile.Size.Y * elevation);
        piece.Sprite.Modulate = new Color(1, 1, 1, opacity);
    }

    private static Vector4 PlacementReflection(WaterLayout water, BoardPosition? cell, float opacity, float elevation) =>
        cell is { } source && WaterReflections.Target(water, source) is { } target
            ? new Vector4(target.X, target.Y, opacity, elevation)
            : NoPlacementReflection;

    private Node2D CreatePlacementCanvas(string name, int layer, Action draw)
    {
        var canvas = new Node2D { Name = name, ZIndex = layer, TextureFilter = CanvasItem.TextureFilterEnum.Linear };
        canvas.Draw += draw;
        BattlefieldContent.AddChild(canvas);
        return canvas;
    }

    private void DrawPlacementStars()
    {
        if (_placing is not { } settings) return;
        var geometry = GetGeometry(_board!);
        DrawPlacementStarsAt(_placementOne, geometry, settings);
        DrawPlacementStarsAt(_placementTwo, geometry, settings);
    }

    private void DrawPlacementStarsAt(BoardPosition? choice, BoardGeometry geometry, KnightPlacementSettings settings)
    {
        if (choice is not { } cell) return;
        Rect2 tile = geometry.GetCellRect(cell);
        int count = settings.DrawnStars;
        for (int i = 0; i < count; i++)
        {
            double delay = count > 1 ? settings.LastEmission * i / (count - 1) : 0;
            double age = (_placementTime - delay) / settings.Lifetime;
            if (age <= 0 || age >= 1) continue;

            // Alternating flanks leave the face and shield readable. Variation depends only on the square.
            int variation = (cell.X * 31 + cell.Y * 19 + i * 7) % 17;
            float side = i % 2 == 0 ? -1 : 1;
            float travel = (float)KnightPlacementSettings.SmoothStep(age);
            float envelope = (float)(KnightPlacementSettings.SmoothStep(age / 0.22) *
                KnightPlacementSettings.SmoothStep((1 - age) / 0.48));
            Vector2 location = new(0.5f + side * (0.25f + travel * settings.Drift),
                0.28f + (i / 2f) / count * 0.55f + variation * 0.005f - settings.Rise * travel);
            var color = settings.StarColor;
            color.A *= settings.StarOpacity * envelope;
            float size = settings.StarSize * (1 + settings.SizeVariation * (variation / 8f - 1));
            DrawPlacementTexture(_placementStars!, _placementStarTexture!, tile, location,
                Vector2.One * size * (0.35f + 0.65f * envelope), color);
        }
    }

    private void DrawPlacementShadows()
    {
        if (_placing is not { } settings) return;
        var geometry = GetGeometry(_board!);
        // The approved sprite has no separate standing shadow. Fade this temporary contact cue
        // out as the knight settles so the completed frame matches ordinary artwork exactly.
        float progress = (float)KnightPlacementSettings.SmoothStep(_placementTime / settings.TouchdownDuration);
        float opacity = settings.ShadowOpacity * 4 * progress * (1 - progress);
        DrawPlacementShadowAt(_placementOne, geometry, opacity);
        DrawPlacementShadowAt(_placementTwo, geometry, opacity);
    }

    private void DrawPlacementShadowAt(BoardPosition? choice, BoardGeometry geometry, float opacity)
    {
        if (choice is not { } cell || opacity <= 0) return;
        DrawPlacementTexture(_placementShadows!, _placementShadowTexture!, geometry.GetCellRect(cell),
            new Vector2(0.5f, 0.9f), new Vector2(0.55f, 0.14f), new Color(0.1f, 0.1f, 0.05f, opacity));
    }

    private static void DrawPlacementTexture(Node2D canvas, Texture2D texture, Rect2 tile, Vector2 center,
        Vector2 extent, Color color)
    {
        Vector2 size = tile.Size * extent;
        // Keep even the largest debug sparkles inside the origin tile.
        Vector2 position = (tile.Position + tile.Size * center - size / 2).Clamp(tile.Position, tile.End - size);
        canvas.DrawTextureRect(texture, new Rect2(position, size), false, color);
    }

    private static Texture2D CreatePlacementTexture(bool star)
    {
        const int size = 32;
        using var image = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 point = (new Vector2(x, y) + Vector2.One / 2) / size * 2 - Vector2.One;
                Vector2 absolute = point.Abs();
                float radius = star ? MathF.Max(absolute.X, absolute.Y) + 2.6f * MathF.Min(absolute.X, absolute.Y)
                    : point.Length();
                float alpha = 1 - (float)KnightPlacementSettings.SmoothStep((radius - (star ? 0.65 : 0)) / (star ? 0.35 : 1));
                image.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
        return ImageTexture.CreateFromImage(image);
    }
}
