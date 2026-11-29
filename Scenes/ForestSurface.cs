#nullable enable

using System;
using System.Collections.Generic;
using Godot;

internal sealed class ForestSurface
{
    private const string TexturePath = TerrainCatalog.AssetDirectory + "tree_base_01.png";
    // The tree's trunk meets its roots near the bottom center of the trimmed source.
    private static readonly Vector2 GroundContact = new(0.49f, 0.98f);
    private static readonly Vector2[] Corners = [Vector2.Zero, Vector2.Right, Vector2.One, Vector2.Down];
    private static readonly int[] Triangles = [0, 1, 2, 0, 2, 3];
    private static readonly Color ConnectionColor = new("#ffb94e");
    private readonly Texture2D _texture = BoardTerrainArt.GetTexture(TexturePath);
    private ForestLayout? _layout;
    private ForestSettings _settings;
    private ForestTree[] _trees = [];
    private Rect2 _bounds;
    private ArrayMesh? _mesh;

    internal ForestSurface(Node parent, Action<CanvasItem> foreground)
    {
        Canvas = new Node2D { Name = "ForestSurface", TextureFilter = CanvasItem.TextureFilterEnum.Linear };
        Canvas.Draw += () =>
        {
            Draw();
            foreground(Canvas);
        };
        parent.AddChild(Canvas);
    }

    internal Node2D Canvas { get; }
    internal Texture2D Texture => _texture;
    internal IReadOnlyList<ForestTree> Trees => _trees;

    internal void Use(ForestLayout? layout, ForestSettings settings)
    {
        if (ReferenceEquals(layout, _layout) && settings == _settings) return;
        bool geometryChanged = !ReferenceEquals(layout, _layout) ||
            (settings with { Markers = _settings.Markers, Boundaries = _settings.Boundaries }) != _settings;
        _layout = layout;
        _settings = settings;
        if (geometryChanged)
        {
            _trees = layout?.Place(settings, _texture.GetSize(), GroundContact) ?? [];
            _mesh = _trees.Length > 0 && layout is not null ? BuildMesh(layout.Extent, _trees) : null;
        }
        Canvas.Visible = layout is not null && (settings.Enabled || settings.Markers || settings.Boundaries);
        Canvas.QueueRedraw();
    }

    internal void Fit(Rect2 bounds)
    {
        if (bounds == _bounds) return;
        _bounds = bounds;
        Canvas.QueueRedraw();
    }

    private static ArrayMesh BuildMesh(Vector2 extent, ForestTree[] trees)
    {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        var board = new Rect2(Vector2.Zero, extent);
        foreach (var tree in trees)
        {
            Rect2 clipped = tree.Footprint.Intersection(board);
            if (!clipped.HasArea()) continue;
            AddQuad(mesh, tree, clipped);
        }
        return mesh.Commit();
    }

    internal static void AddQuad(SurfaceTool mesh, ForestTree tree, Rect2 clipped)
    {
        foreach (int index in Triangles)
        {
            Vector2 point = clipped.Position + Corners[index] * clipped.Size;
            Vector2 uv = (point - tree.Footprint.Position) / tree.Footprint.Size;
            if (tree.Mirror) uv.X = 1 - uv.X;
            mesh.SetUV(uv);
            mesh.AddVertex(new Vector3(point.X, point.Y, 0));
        }
    }

    private void Draw()
    {
        if (_layout is not { } layout || !_bounds.HasArea()) return;
        Vector2 pitch = _bounds.Size / layout.Extent;
        if (_mesh is { } mesh)
        {
            var transform = new Transform2D(new Vector2(pitch.X, 0), new Vector2(0, pitch.Y), _bounds.Position);
            Canvas.DrawMesh(mesh, _texture, transform);
        }
        if (_settings.Boundaries)
            foreach (var tile in layout.Tiles)
                Canvas.DrawRect(new Rect2(_bounds.Position + new Vector2(tile.X, tile.Y) * pitch, pitch).Grow(-1),
                    new Color("#ecff87"), false, 1.5f);
        if (_settings.Markers)
            foreach (var tree in _trees)
            {
                float radius = Mathf.Clamp(pitch.X * 0.065f, 1.6f, 4f);
                var center = _bounds.Position + tree.Placement.Center * pitch;
                // Intersection markers at the board rim remain inside the frame.
                center = center.Clamp(_bounds.Position + Vector2.One * radius, _bounds.End - Vector2.One * radius);
                Canvas.DrawCircle(center, radius, tree.Placement.Connecting ? ConnectionColor : Colors.White);
            }
    }
}
