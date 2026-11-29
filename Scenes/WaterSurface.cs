#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;
using CastrumTactics.Domain;

internal enum WaterMode { Default, Static, Ripples, Lapping, Refraction, Caustics, All, Dry, Fallback }

internal sealed class WaterSurface
{
    internal const float DefaultRippleStrength = 0.019f;
    internal const float DefaultHighlightIntensity = 0.032f;
    internal const float DefaultLappingStrength = 0.075f;
    internal const float DefaultRefractionIntensity = 0.014f;
    internal const float DefaultCausticIntensity = 0.2f;

    private const string Directory = TerrainCatalog.AssetDirectory + "Water/";
    private const int Size = 128, Stride = 132, Columns = 8, Rows = 6, Padding = 2;
    private static readonly Vector2 AtlasSize = new(Columns * Stride, Rows * Stride);
    private static readonly Vector2[] Corners = [Vector2.Zero, Vector2.Right, Vector2.One, Vector2.Down];
    private static readonly int[] Indices = [0, 1, 2, 0, 2, 3];
    private static readonly ConditionalWeakTable<WaterLayout, Geometry> Cache = new();
    private static Texture2D? _atlas;
    private static Texture2D? _fallback;
    private static Shader? _shader;
    private static bool _resourcesChecked;
    private static bool[,,]? _bankSamples;
    private readonly ShaderMaterial _material = new();
    private readonly Node2D _canvas = new() { Name = "WaterSurface", TextureFilter = CanvasItem.TextureFilterEnum.Linear };
    private WaterLayout? _layout;
    private Geometry? _geometry;
    private Rect2 _bounds;
    private WaterMode _mode;
    private bool _motion = true;
    private IReadOnlyDictionary<string, Variant>? _tuning;
    private WaterReflections? _reflections;

    internal int ReflectionCount => _reflections?.Count ?? 0;

    internal Shader? ActiveShader => _canvas.Material is ShaderMaterial ? _shader : null;

    internal WaterSurface(Node owner)
    {
        _canvas.Draw += Draw;
        owner.AddChild(_canvas);
        CheckResources();
    }

    internal void Use(WaterLayout layout)
    {
        if (ReferenceEquals(layout, _layout)) return;
        _layout = layout;
        _geometry = _shader is not null && _atlas is not null ? Cache.GetValue(layout, BuildGeometry) : null;
        if (_geometry is { } geometry)
        {
            _material.Shader = _shader;
            _material.SetShaderParameter("has_reflection_sources", false);
            _material.SetShaderParameter("shore_distance", geometry.Depth);
            _material.SetShaderParameter("board_size", new Vector2(layout.Width, layout.Height));
        }
        _canvas.Show();
        _canvas.QueueRedraw();
    }

    internal void Hide() => _canvas.Hide();

    internal void SetReflectionRendering(bool enabled) => _material.SetShaderParameter("object_reflections_enabled", enabled);

    internal void SetFoamRendering(bool enabled) => _material.SetShaderParameter("shore_foam_enabled", enabled);

    internal void SetReflections(WaterLayout layout, List<WaterReflection> sources)
    {
        if (_geometry is null || (_reflections is null && sources.Count == 0)) return;
        _reflections ??= new();
        _material.SetShaderParameter("has_reflection_sources", _reflections.Update(layout, sources, _material));
    }

    internal void Fit(Rect2 bounds)
    {
        if (_bounds == bounds) return;
        _bounds = bounds;
        _canvas.QueueRedraw();
    }

    internal void SetEffects(WaterMode mode, bool motion = true)
    {
        _mode = mode;
        _motion = motion;
        _canvas.Material = mode != WaterMode.Fallback && _geometry is not null ? _material : null;
        ApplyShaderParameters();
        _canvas.QueueRedraw();
    }

    internal void SetTuning(IReadOnlyDictionary<string, Variant> values)
    {
        _tuning = values;
        ApplyShaderParameters();
    }

    private void ApplyShaderParameters()
    {
        if (_canvas.Material is null) return;
        if (_tuning is not null)
            foreach (var (name, value) in _tuning)
                _material.SetShaderParameter(name, value);

        // Motion and diagnostic presets still own the enabled effects.
        bool animated = _motion && _mode is not (WaterMode.Static or WaterMode.Dry);
        bool lapping = animated && _mode != WaterMode.Ripples;
        _material.SetShaderParameter("water_enabled", _mode != WaterMode.Dry);
        _material.SetShaderParameter("animation_enabled", animated);
        Strength("ripple_amplitude", animated, DefaultRippleStrength);
        Strength("reflection_intensity", animated, DefaultHighlightIntensity);
        Strength("lapping_amplitude", lapping, DefaultLappingStrength);
        Strength("refraction_intensity", animated && _mode is WaterMode.Default or WaterMode.Refraction or WaterMode.All,
            DefaultRefractionIntensity);
        Strength("caustic_intensity", animated && _mode is WaterMode.Default or WaterMode.Caustics or WaterMode.All,
            DefaultCausticIntensity);

        void Strength(string name, bool enabled, float preset)
        {
            float strength = _mode == WaterMode.Default && _tuning is not null && _tuning.TryGetValue(name, out var tuned)
                ? tuned.AsSingle() : preset;
            _material.SetShaderParameter(name, enabled ? strength : 0f);
        }
    }

    internal static void DrawBridge(CanvasItem canvas, Rect2 tile, CellState cell, TileVisual visual)
    {
        int damage = TerrainCatalog.Damage(cell);
        string suffix = damage == 0 ? "" : $"-{damage}";
        var texture = BoardTerrainArt.GetTexture($"{Directory}bridge-{visual.ArtVariant}{suffix}.png");
        canvas.DrawTextureRect(texture, tile, false);
    }

    private void Draw()
    {
        if (_layout is not { } layout || !_bounds.HasArea()) return;
        Vector2 pitch = _bounds.Size / new Vector2(layout.Width, layout.Height);
        if (_geometry is { } geometry && _mode != WaterMode.Fallback)
        {
            var transform = new Transform2D(new Vector2(pitch.X, 0), new Vector2(0, pitch.Y), _bounds.Position);
            _canvas.DrawMesh(geometry.Mesh, _atlas, transform);
            return;
        }
        _fallback ??= GD.Load<Texture2D>(Directory + "water-static.png");
        for (int y = 0; y < layout.Height; y++)
        {
            for (int x = 0; x < layout.Width; x++)
            {
                if (layout.At(new(x, y)) is not { } tile) continue;
                var rect = new Rect2(_bounds.Position + new Vector2(x, y) * pitch, pitch);
                if (_fallback is { } fallback)
                    _canvas.DrawTextureRectRegion(fallback, rect, new Rect2(SourceOrigin(tile.Shape), new Vector2(Size, Size)));
                else
                    _canvas.DrawRect(rect, new Color("#54b7c4"));
            }
        }
    }

    private static void CheckResources()
    {
        if (_resourcesChecked) return;
        _resourcesChecked = true;
        _atlas = GD.Load<Texture2D>(Directory + "water-atlas.png");
        var shader = GD.Load<Shader>("res://Shaders/connected_water.gdshader");
        if (shader is not null && shader.GetShaderUniformList().Count > 0)
            _shader = shader;
    }

    private static Geometry BuildGeometry(WaterLayout layout)
    {
        _bankSamples ??= ReadBankSamples();
        byte[] values = WaterDepth.Build(layout, (shape, x, y) => _bankSamples[shape.AtlasIndex, y, x]);
        using var image = Image.CreateFromData(layout.Width * WaterDepth.Samples, layout.Height * WaterDepth.Samples,
            false, Image.Format.R8, values);
        Vector2 dimensions = new(layout.Width, layout.Height);
        using var triangles = new SurfaceTool();
        triangles.Begin(Mesh.PrimitiveType.Triangles);
        for (int y = 0; y < layout.Height; y++)
        {
            for (int x = 0; x < layout.Width; x++)
            {
                if (layout.At(new(x, y)) is not { } tile) continue;
                Vector2 atlas = SourceOrigin(tile.Shape);
                foreach (int index in Indices)
                {
                    Vector2 corner = Corners[index];
                    Vector2 point = new Vector2(x, y) + corner;
                    Vector2 field = point / dimensions;
                    triangles.SetColor(new Color(field.X, field.Y, 0));
                    triangles.SetUV((atlas + corner * Size) / AtlasSize);
                    triangles.AddVertex(new Vector3(point.X, point.Y, 0));
                }
            }
        }
        return new Geometry(triangles.Commit(), ImageTexture.CreateFromImage(image));
    }

    private static bool[,,] ReadBankSamples()
    {
        using var image = _atlas!.GetImage();
        var samples = new bool[WaterShape.Atlas.Count, WaterDepth.Samples, WaterDepth.Samples];
        foreach (var shape in WaterShape.Atlas)
        {
            var origin = SourceOrigin(shape);
            for (int y = 0; y < WaterDepth.Samples; y++)
                for (int x = 0; x < WaterDepth.Samples; x++)
                    samples[shape.AtlasIndex, y, x] = image.GetPixel((int)origin.X + Sample(x), (int)origin.Y + Sample(y)).A >= 0.55f;
        }
        return samples;

        static int Sample(int coordinate) => Size * (2 * coordinate + 1) / (2 * WaterDepth.Samples);
    }

    private static Vector2 SourceOrigin(WaterShape shape) =>
        new(shape.AtlasIndex % Columns * Stride + Padding, shape.AtlasIndex / Columns * Stride + Padding);

    private sealed record Geometry(ArrayMesh Mesh, Texture2D Depth);
}
