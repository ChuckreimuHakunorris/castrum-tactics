#nullable enable

using System.Collections.Generic;
using CastrumTactics.Domain;
using Godot;

internal partial class MapPreview : Control
{
    private static readonly Color Grid = new("#293b2a");
    private readonly HashSet<BoardPosition> _starts = [];
    private MapDefinition? _map;
    private BoardVisuals? _visuals;
    private WaterSurface? _waterSurface;
    private Node2D? _waterForeground;
    private ForestSurface? _forestSurface;

    internal void ShowMap(MapDefinition? map, BoardVisuals? visuals)
    {
        _map = map;
        _visuals = visuals;
        _starts.Clear();
        if (map is not null) _starts.UnionWith(map.StartingPositions);
        if (visuals?.Water is { } water)
        {
            if (_waterSurface is null)
            {
                _waterSurface = new(this);
                _waterForeground = new Node2D { Name = "WaterForeground" };
                _waterForeground.Draw += DrawWaterForeground;
                AddChild(_waterForeground);
            }
            _waterSurface.Use(water);
            _waterSurface.SetEffects(WaterMode.Static);
            _waterForeground!.Show();
        }
        else
        {
            _waterSurface?.Hide();
            _waterForeground?.Hide();
        }
        if (visuals?.Forest is not null)
        {
            _forestSurface ??= new ForestSurface(this, DrawForestStarts);
            if (_waterForeground is not null)
            {
                MoveChild(_forestSurface.Canvas, -1);
                MoveChild(_waterForeground, -1);
            }
        }
        _forestSurface?.Use(visuals?.Forest, ForestSettings.Defaults);
        QueueRedraw();
    }

    private Rect2 GetGridBounds() => _map is { } map ? GetGeometry(map).Bounds : default;

    private string GetTileKind(int x, int y) => TileAt(new BoardPosition(x, y)).ToString();

    private string? GetVisualTerrain(int x, int y) => _visuals?.At(new BoardPosition(x, y)).Terrain;

    private string? GetVisualBase(int x, int y) => _visuals?.At(new BoardPosition(x, y)).Appearance?.Base.Id;

    private int GetWaterAtlasIndex(int x, int y) => _visuals?.Water?.At(new(x, y))?.Shape.AtlasIndex ?? -1;

    public override void _Draw()
    {
        if (_map is not { } map || Size.X <= 0 || Size.Y <= 0) return;
        BoardGeometry geometry = GetGeometry(map);
        DrawRect(geometry.Bounds, Grid);
        _waterSurface?.Fit(geometry.Bounds);
        _forestSurface?.Fit(geometry.Bounds);
        _forestSurface?.Canvas.QueueRedraw();
        _waterForeground?.QueueRedraw();
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < map.Width; x++)
            {
                var position = new BoardPosition(x, y);
                if (_visuals?.Water?.At(position) is not null) continue;
                Rect2 tile = geometry.GetCellRect(position);
                TileKind kind = TileAt(position);
                var terrain = map.GetTerrain(position);
                var cell = new CellState(terrain, PieceType.None, null, terrain == TerrainType.Playable ? TerrainCatalog.FullHealth : 0);
                var visual = _visuals?.At(position) ?? default;
                Rect2 inset = tile.Grow(-geometry.CellPitch * 0.035f);
                if (visual.Terrain == "forest") BoardTerrainArt.DrawForestFloor(this, inset, visual);
                else BoardTerrainArt.Draw(this, inset, cell, visual);
                if (kind == TileKind.Start && _visuals?.Forest is null)
                {
                    DraftShield.Draw(this, tile);
                }
            }
    }

    private void DrawForestStarts(CanvasItem canvas)
    {
        if (_map is not { } map) return;
        var geometry = GetGeometry(map);
        foreach (var start in _starts)
            if (_visuals?.Water?.At(start) is null) DraftShield.Draw(canvas, geometry.GetCellRect(start));
    }

    private void DrawWaterForeground()
    {
        if (_map is not { } map || _visuals is not { Water: { } water } visuals || _waterForeground is not { } foreground) return;
        BoardGeometry geometry = GetGeometry(map);
        var bridge = new CellState(TerrainType.Playable, PieceType.None, null, TerrainCatalog.FullHealth);
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                var position = new BoardPosition(x, y);
                if (water.At(position) is not { Bridge: true }) continue;
                Rect2 rect = geometry.GetCellRect(position);
                WaterSurface.DrawBridge(foreground, rect, bridge, visuals.At(position));
                if (_starts.Contains(position)) DraftShield.Draw(foreground, rect);
            }
        }
    }

    private BoardGeometry GetGeometry(MapDefinition map) => new(Size, map.Width, map.Height);

    private TileKind TileAt(BoardPosition position)
    {
        if (_starts.Contains(position)) return TileKind.Start;
        return _map?.GetTerrain(position) == TerrainType.Inaccessible ? TileKind.Rock : TileKind.Ground;
    }

    private enum TileKind { Ground, Rock, Start }
}
