#nullable enable

using System.Linq;
using CastrumTactics.Domain;
using Godot;

internal partial class MapPreview : Control
{
    private Viewport? _viewport;
    private Window? _root;
    private MapDefinition? _map;
    private MapPreviewIcon[,]? _icons;
    private BridgeLayout? _bridges;
    private BoardVisuals? _visuals;

    public override void _Ready()
    {
        SetNotifyTransform(true);
        Resized += QueueRedraw;
        _viewport = GetViewport();
        _viewport.SizeChanged += QueueRedraw;
        _root = GetTree().Root;
        if (_root != _viewport) _root.SizeChanged += QueueRedraw;
    }

    public override void _ExitTree()
    {
        Resized -= QueueRedraw;
        if (_viewport is not null) _viewport.SizeChanged -= QueueRedraw;
        if (_root is not null && _root != _viewport) _root.SizeChanged -= QueueRedraw;
    }

    public override void _Notification(int what)
    {
        if (what == NotificationTransformChanged) QueueRedraw();
    }

    internal void ShowMap(MapDefinition? map, BoardVisuals? visuals)
    {
        _map = map;
        _visuals = visuals;
        _bridges = visuals?.Bridges;
        _icons = map is null ? null : new MapPreviewIcon[map.Height, map.Width];
        if (map is not null)
        {
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var position = new BoardPosition(x, y);
                    _icons![y, x] = MapPreviewIcons.Resolve(map.GetTerrain(position), visuals?.At(position) ?? default);
                }
        }
        QueueRedraw();
    }

    private Rect2 GetGridBounds() => _map is { } map ? GetGeometry(map).Bounds : default;

    private string GetTerrainIcon(int x, int y) => _icons?[y, x].ToString() ?? "";

    private bool IsTilePlayable(int x, int y) => _map?.GetTerrain(new(x, y)) == TerrainType.Playable;

    private bool IsStartingPosition(int x, int y) => _map?.StartingPositions.Contains(new(x, y)) == true;

    public override void _Draw()
    {
        if (_map is not { } map || _icons is not { } icons || Size.X <= 0 || Size.Y <= 0) return;
        var grid = new MapPreviewGrid(GetGeometry(map), GetRenderTransform());

        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                DrawRect(grid.Tile(x, y), MapPreviewIcons.Background(icons[y, x]));

        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
                MapPreviewIcons.Draw(this, grid.Tile(x, y), icons[y, x], _visuals?.At(new(x, y)) ?? default);

        if (_bridges is { } bridges)
        {
            DrawSetTransform(Vector2.Zero);
            foreach (var edge in bridges.Railings)
                MapPreviewIcons.DrawRailing(this, grid.Tile(edge.Position.X, edge.Position.Y), edge);
        }

        for (int i = 0; i < map.StartingPositions.Count; i++)
        {
            var start = map.StartingPositions[i];
            MapPreviewIcons.DrawStart(this, grid.Tile(start.X, start.Y));
        }

        DrawSetTransform(Vector2.Zero);
        grid.Draw(this, map.Width, map.Height);
    }

    private Transform2D GetRenderTransform()
    {
        Viewport viewport = GetViewport();
        Transform2D transform = viewport.GetStretchTransform() * GetCanvasTransform() * GetRenderItemTransform(viewport);
        // Embedded windows rasterize at their embedder's oversampling scale. Godot's
        // stretch transform describes their logical placement and omits that scale.
        if (viewport is Window window && window.IsEmbedded() && viewport.OversamplingOverride > 0)
            transform = transform.Scaled(Vector2.One * viewport.OversamplingOverride);
        return transform;
    }

    private Transform2D GetRenderItemTransform(Viewport viewport)
    {
        if (!viewport.GuiSnapControlsToPixels) return GetGlobalTransform();

        // Godot rounds each unrotated Control's local origin before submitting it
        // to the renderer. The public global transform retains the unsnapped origins.
        var transform = Transform2D.Identity;
        for (CanvasItem? item = this; item is not null; item = item.TopLevel ? null : item.GetParent() as CanvasItem)
        {
            Transform2D local = item.GetTransform();
            if (item is Control control && Mathf.Abs(Mathf.Sin(control.Rotation * 4)) < 0.00001f)
                local.Origin = (local.Origin + new Vector2(0.5f, 0.5f)).Floor();
            transform = local * transform;
        }
        return transform;
    }

    private BoardGeometry GetGeometry(MapDefinition map) => new(Size, map.Width, map.Height);
}
