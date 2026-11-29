#nullable enable

using System.Collections.Generic;
using CastrumTactics.Domain;
using Godot;

internal sealed class ForestPieceOverlay
{
    private readonly Node2D _root;
    private readonly Texture2D _treeTexture;
    private readonly Dictionary<(Texture2D Art, Vector2 Size), Batch> _batches = [];
    private Shader? _shader;

    internal ForestPieceOverlay(Node parent, int layer, Texture2D treeTexture)
    {
        _treeTexture = treeTexture;
        _root = new Node2D { Name = "ForestPieceOverlay", ZIndex = layer, TextureFilter = CanvasItem.TextureFilterEnum.Linear };
        parent.AddChild(_root);
    }

    internal void Update(IReadOnlyList<ForestTree> trees,
        List<(BoardPosition Position, Sprite2D Sprite, float Footprint)> pieces)
    {
        if (trees.Count > 0)
            foreach (var (position, sprite, footprint) in pieces)
            {
                var textureSize = sprite.Texture.GetSize();
                Vector2 size = textureSize * FactionPieceArt.GetScale(textureSize, Vector2.One, footprint);
                var piece = new Rect2(new Vector2(position.X, position.Y) + (Vector2.One - size) / 2, size);
                Batch? batch = null;
                foreach (var tree in trees)
                {
                    // Compare the trunk contact to the bottom of the piece's drawn footprint.
                    if (!tree.Placement.Connecting || tree.GroundY <= piece.End.Y) continue;
                    Rect2 overlap = tree.Footprint.Intersection(piece);
                    if (!overlap.HasArea()) continue;
                    batch ??= GetBatch(sprite.Texture, size);
                    batch.Add(tree, overlap);
                }
            }

        foreach (var batch in _batches.Values) batch.Publish();
    }

    internal void Fit(Rect2 bounds, Vector2 extent)
    {
        _root.Position = bounds.Position;
        _root.Scale = bounds.Size / extent;
    }

    private Batch GetBatch(Texture2D art, Vector2 size)
    {
        if (_batches.TryGetValue((art, size), out var batch)) return batch;
        _shader ??= GD.Load<Shader>("res://Shaders/forest_piece_overlap.gdshader");
        var material = new ShaderMaterial { Shader = _shader };
        material.SetShaderParameter("piece_art", art);
        material.SetShaderParameter("piece_size", size);
        var mesh = new MeshInstance2D { Texture = _treeTexture, Material = material };
        _root.AddChild(mesh);
        batch = new Batch(mesh);
        _batches.Add((art, size), batch);
        return batch;
    }

    private sealed class Batch(MeshInstance2D node)
    {
        private SurfaceTool? _builder;

        internal void Add(ForestTree tree, Rect2 overlap)
        {
            if (_builder is null)
            {
                _builder = new SurfaceTool();
                _builder.Begin(Mesh.PrimitiveType.Triangles);
            }
            ForestSurface.AddQuad(_builder, tree, overlap);
        }

        internal void Publish()
        {
            using var builder = _builder;
            _builder = null;
            node.Mesh = builder?.Commit();
        }
    }
}
