using Godot;

internal readonly struct MapPreviewGrid(BoardGeometry geometry, Transform2D toRenderTarget)
{
    private static readonly Color Ink = new("#526749");
    private readonly Vector2 _scale = toRenderTarget.Scale.Abs();
    private readonly Vector2 _origin = toRenderTarget * geometry.Bounds.Position;
    private readonly Vector2 _localOrigin = geometry.Bounds.Position;
    private readonly float _pitch = geometry.CellPitch;

    // Canvas-item stretch and the Control's placement both contribute to the pixel phase.
    // Terrain and grid use the same snapped boundaries, including the edges of the board.
    private float X(int column) => _localOrigin.X + (Mathf.Round(_origin.X + column * _pitch * _scale.X) - _origin.X) / _scale.X;
    private float Y(int row) => _localOrigin.Y + (Mathf.Round(_origin.Y + row * _pitch * _scale.Y) - _origin.Y) / _scale.Y;

    internal Rect2 Tile(int column, int row)
    {
        var position = new Vector2(X(column), Y(row));
        return new Rect2(position, new Vector2(X(column + 1), Y(row + 1)) - position);
    }

    internal void Draw(CanvasItem canvas, int columns, int rows)
    {
        float left = X(0), right = X(columns);
        float top = Y(0), bottom = Y(rows);
        float width = right - left, height = bottom - top;
        float pixelX = 1 / _scale.X, pixelY = 1 / _scale.Y;
        if (width < 2 * pixelX || height < 2 * pixelY) return;

        if (_pitch >= 2 * pixelX)
            for (int column = 1; column < columns; column++)
                canvas.DrawRect(new Rect2(X(column), top, pixelX, height), Ink);
        if (_pitch >= 2 * pixelY)
            for (int row = 1; row < rows; row++)
                canvas.DrawRect(new Rect2(left, Y(row), width, pixelY), Ink);

        canvas.DrawRect(new Rect2(left, top, width, pixelY), Ink);
        canvas.DrawRect(new Rect2(left, bottom - pixelY, width, pixelY), Ink);
        canvas.DrawRect(new Rect2(left, top + pixelY, pixelX, height - 2 * pixelY), Ink);
        canvas.DrawRect(new Rect2(right - pixelX, top + pixelY, pixelX, height - 2 * pixelY), Ink);
    }
}
