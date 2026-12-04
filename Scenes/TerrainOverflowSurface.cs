#nullable enable

using System;
using System.Runtime.CompilerServices;
using CastrumTactics.Domain;
using Godot;

internal sealed class TerrainOverflowSurface
{
    private static readonly ConditionalWeakTable<TerrainOverflowLayout, ArrayMesh> Meshes = new();
    private static readonly Vector2[] Corners = [Vector2.Zero, Vector2.Right, Vector2.One, Vector2.Down];
    private static readonly int[] Triangles = [0, 1, 2, 0, 2, 3];
    private static Texture2D? _art;
    private static Texture2D? _paint;
    private static Shader? _shader;
    private readonly ConditionalWeakTable<TerrainOverflowLayout, TerrainOverflowState> _states = new();
    private readonly ShaderMaterial _material;
    private ImageTexture? _lookup;
    private ArrayMesh? _mesh;
    private Rect2 _bounds;
    private BoardState? _lastBoard;
    private TerrainOverflowSettings _settings;

    internal Node2D Canvas { get; }
    internal Node2D Foreground { get; }
    internal TerrainOverflowState? State { get; private set; }
    internal bool Active => Canvas.Visible;

    internal TerrainOverflowSurface(Node parent, Action<CanvasItem> drawForeground)
    {
        _art ??= BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + "terrain-overflow-surfaces.png");
        _paint ??= BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + "terrain-overflow-paint.png");
        _shader ??= GD.Load<Shader>("res://Shaders/terrain_overflow.gdshader");
        _material = new ShaderMaterial { Shader = _shader };
        _material.SetShaderParameter("paint_atlas", _paint);
        _material.SetShaderParameter("surface_atlas", _art);
        Canvas = new Node2D { Name = "TerrainOverflow", Material = _material };
        Canvas.Draw += Draw;
        Foreground = new Node2D { Name = "TerrainOverflowObjects" };
        Foreground.Draw += () => drawForeground(Foreground);
        parent.AddChild(Canvas);
        parent.AddChild(Foreground);
        // The parent draws the base and low accents. Both overflow canvases precede forests and the grid.
        parent.MoveChild(Canvas, 0);
        parent.MoveChild(Foreground, 1);
        Hide();
    }

    internal void Hide()
    {
        Canvas.Hide();
        Foreground.Hide();
    }

    internal bool Sync(TerrainOverflowLayout layout, TerrainOverflowSettings settings, BoardState board,
        Func<BoardPosition, TileVisual> at, bool floorChanged)
    {
        if (!settings.Shows(OverflowFamily.Snow) && !settings.Shows(OverflowFamily.Grass))
        {
            bool wasActive = Active;
            Hide();
            return wasActive;
        }

        bool newLayout = !ReferenceEquals(State?.Layout, layout);
        if (newLayout)
        {
            State = _states.GetValue(layout, static current => new TerrainOverflowState(current));
            _mesh = Meshes.GetValue(layout, BuildMesh);
            _material.SetShaderParameter("seed_phase", layout.Seed * (1f / uint.MaxValue));
        }
        bool reprovision = newLayout || floorChanged || !ReferenceEquals(board, _lastBoard);
        bool changed = reprovision && State!.Update(board, at);
        _lastBoard = board;
        if (changed || newLayout)
        {
            using var image = Image.CreateFromData(layout.Width * 2, layout.Height, false, Image.Format.Rgba8, State!.Sources);
            if (_lookup is null || _lookup.GetSize() != image.GetSize()) _lookup = ImageTexture.CreateFromImage(image);
            else _lookup.Update(image);
            _material.SetShaderParameter("source_tiles", _lookup);
        }

        bool tuningChanged = _settings != settings;
        bool shoreTuningChanged = _settings.Diagonals != settings.Diagonals ||
            _settings.Shows(OverflowFamily.Snow) != settings.Shows(OverflowFamily.Snow) ||
            _settings.Shows(OverflowFamily.Grass) != settings.Shows(OverflowFamily.Grass);
        if (tuningChanged)
        {
            _settings = settings;
            _material.SetShaderParameter("grass_depth", settings.Grass ? settings.GrassDepth : 0f);
            _material.SetShaderParameter("snow_depth", settings.Snow ? settings.SnowDepth : 0f);
            _material.SetShaderParameter("diagonal_edges", settings.Diagonals);
            _material.SetShaderParameter("coverage_view", settings.Coverage);
        }
        bool visible = State!.ActiveReceivers > 0;
        bool visibilityChanged = Canvas.Visible != visible;
        Canvas.Visible = visible;
        Foreground.Visible = visible;
        if (newLayout || visibilityChanged) Canvas.QueueRedraw();
        Foreground.QueueRedraw();
        return changed || newLayout || shoreTuningChanged || visibilityChanged;
    }

    internal void Fit(Rect2 bounds, bool cameraClipping)
    {
        if (_bounds == bounds) return;
        _bounds = bounds;
        if (cameraClipping) RenderingServer.CanvasItemSetCustomRect(Canvas.GetCanvasItem(), true, bounds);
        Canvas.QueueRedraw();
        Foreground.QueueRedraw();
    }

    private void Draw()
    {
        if (_mesh is null || State is not { Layout: var layout } || !_bounds.HasArea()) return;
        Vector2 pitch = _bounds.Size / new Vector2(layout.Width, layout.Height);
        var transform = new Transform2D(new Vector2(pitch.X, 0), new Vector2(0, pitch.Y), _bounds.Position);
        Canvas.DrawMesh(_mesh, null, transform);
    }

    private static ArrayMesh BuildMesh(TerrainOverflowLayout layout)
    {
        using var builder = new SurfaceTool();
        builder.Begin(Mesh.PrimitiveType.Triangles);
        foreach (int i in layout.Receivers)
        {
            var position = layout.Position(i);
            foreach (int vertex in Triangles)
            {
                var uv = Corners[vertex];
                builder.SetUV(uv);
                builder.AddVertex(new Vector3(position.X + uv.X, position.Y + uv.Y, 0));
            }
        }
        return builder.Commit();
    }
}
