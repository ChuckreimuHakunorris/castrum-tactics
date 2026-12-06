#nullable enable

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

internal enum WaterMode { Default, Static, Ripples, Lapping, Refraction, Caustics, All, Dry, Fallback }

internal sealed class WaterSurface
{
    internal const float DefaultRippleStrength = 0.019f;
    internal const float DefaultHighlightIntensity = 0.032f;
    internal const float DefaultLappingStrength = 0.075f;
    internal const float DefaultRefractionIntensity = 0.014f;
    internal const float DefaultCausticIntensity = 0.2f;
    internal const string ShaderPath = "res://Shaders/connected_water.gdshader";

    private const string Directory = TerrainCatalog.AssetDirectory + "Water/";
    internal const int Size = 128;
    private const int Stride = 132, Columns = 8, Rows = 6, Padding = 2;
    internal static readonly Vector2 AtlasSize = new(Columns * Stride, Rows * Stride);
    private static readonly Vector2[] Corners = [Vector2.Zero, Vector2.Right, Vector2.One, Vector2.Down];
    private static readonly int[] Indices = [0, 1, 2, 0, 2, 3];
    private static readonly ConditionalWeakTable<WaterLayout, Geometry> Cache = new();
    private static readonly ConditionalWeakTable<ShorelineLayout, Texture2D> OverflowLookups = new();
    private static readonly ConditionalWeakTable<WaterLayout, StaticLayout> StaticCache = new();
    private static ShorelineArt? _art;
    private static Texture2D? _legacy;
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
    private BridgeLayout? _reflectedBridges;
    private ImageTexture? _railingReflectionMask;
    private bool _hasRailingTargets;
    private ShorelineSettings _shoreline = ShorelineSettings.Defaults;
    private ShorelineLayout? _overflowShoreline;
    private readonly StaticLayout _overflowStatic = new();
    private bool Modular => _shoreline.Enabled && _art is not null;

    internal int ReflectionCount => _reflections?.Count ?? 0;

    internal WaterSurface(Node owner)
    {
        _canvas.Draw += Draw;
        owner.AddChild(_canvas);
        CheckResources();
    }

    internal void Use(WaterLayout layout)
    {
        _canvas.Show();
        if (ReferenceEquals(layout, _layout)) return;
        _layout = layout;
        _overflowShoreline = null;
        _overflowStatic.Attempted = false;
        _overflowStatic.Tiles = null;
        _geometry = _shader is not null && DepthAtlas() is not null ? Cache.GetValue(layout, BuildGeometry) : null;
        if (_geometry is { } geometry)
        {
            _material.Shader = _shader;
            _material.SetShaderParameter("has_reflection_sources", false);
            _material.SetShaderParameter("shore_distance", geometry.Depth);
            _material.SetShaderParameter("board_size", new Vector2(layout.Width, layout.Height));
            _material.SetShaderParameter("shoreline_tiles", geometry.Shoreline);
            _material.SetShaderParameter("shoreline_has_sand", layout.Shoreline.HasSand);
            if (_art is { } art)
            {
                _material.SetShaderParameter("ground_weight", art.Mask);
                _material.SetShaderParameter("shoreline_grass", art.Grass);
                _material.SetShaderParameter("shoreline_snow", art.Snow);
                _material.SetShaderParameter("shoreline_sand", art.Sand);
            }
        }
        ApplyMode();
        _canvas.QueueRedraw();
    }

    internal void Hide() => _canvas.Hide();

    internal void SetOverflowShoreline(ShorelineLayout? shoreline)
    {
        if (_layout is not { } layout || ReferenceEquals(_overflowShoreline, shoreline)) return;
        _overflowShoreline = shoreline;
        _overflowStatic.Attempted = false;
        _overflowStatic.Tiles = null;
        if (_geometry is { } geometry)
        {
            _material.SetShaderParameter("shoreline_tiles", shoreline is null ? geometry.Shoreline :
                OverflowLookups.GetValue(shoreline, defaults => ShorelineArt.BuildLookup(layout, defaults)));
            _material.SetShaderParameter("shoreline_has_sand", (shoreline ?? layout.Shoreline).HasSand);
        }
        if (_canvas.Material is null) _canvas.QueueRedraw();
    }

    internal void SetReflectionRendering(bool enabled) => _material.SetShaderParameter("object_reflections_enabled", enabled);

    internal void SetPlacementReflections(Vector4 first, Vector4 second)
    {
        _material.SetShaderParameter("placement_reflection_one", first);
        _material.SetShaderParameter("placement_reflection_two", second);
    }

    internal void SetFoamRendering(bool enabled) => _material.SetShaderParameter("shore_foam_enabled", enabled);

    internal void SetReflections(WaterLayout layout, List<WaterReflection> sources)
    {
        if (_geometry is null || (_reflections is null && sources.Count == 0)) return;
        _reflections ??= new();
        _material.SetShaderParameter("has_reflection_sources", _reflections.Update(layout, sources, _material));
    }

    internal void SetBridgeReflections(BridgeLayout? bridges, BridgeSettings settings)
    {
        if (_geometry is null || _layout is not { } water) return;
        if (!ReferenceEquals(_reflectedBridges, bridges))
        {
            _reflectedBridges = bridges;
            _hasRailingTargets = BindRailingReflectionMask(water, bridges);
        }
        _material.SetShaderParameter("has_railing_reflections", settings.Railings && _hasRailingTargets);
        if (_hasRailingTargets) _material.SetShaderParameter("railing_reflection_height", settings.HorizontalHeight);
    }

    private bool BindRailingReflectionMask(WaterLayout water, BridgeLayout? bridges)
    {
        if (bridges is null) return false;
        Image? targets = null;
        foreach (var edge in bridges.Railings)
        {
            if (WaterReflections.RailingTarget(water, edge) is not { } target) continue;
            targets ??= Image.CreateEmpty(water.Width, water.Height, false, Image.Format.R8);
            targets.SetPixel(target.X, target.Y, Colors.White);
        }
        if (targets is null) return false;

        using (targets)
        {
            if (_railingReflectionMask is null || _railingReflectionMask.GetSize() != targets.GetSize())
                _railingReflectionMask = ImageTexture.CreateFromImage(targets);
            else
                _railingReflectionMask.Update(targets);
        }
        _material.SetShaderParameter("railing_reflection_tiles", _railingReflectionMask);
        _material.SetShaderParameter("railing_reflection_art", BridgeArt.RailingTexture(horizontal: true));
        return true;
    }

    internal void Fit(Rect2 bounds, bool cameraClipping)
    {
        if (_bounds == bounds) return;
        _bounds = bounds;
        // The cached mesh uses tile units. Give canvas culling the fitted bounds of the draw command.
        if (cameraClipping) RenderingServer.CanvasItemSetCustomRect(_canvas.GetCanvasItem(), true, bounds);
        _canvas.QueueRedraw();
    }

    internal void SetEffects(WaterMode mode, bool motion = true)
    {
        _mode = mode;
        _motion = motion;
        ApplyMode();
        ApplyShaderParameters();
        _canvas.QueueRedraw();
    }

    internal void SetShoreline(ShorelineSettings settings)
    {
        if (_shoreline == settings) return;
        _shoreline = settings;
        ApplyMode();
        ApplyShaderParameters();
        _canvas.QueueRedraw();
    }

    private void ApplyMode()
    {
        _canvas.Material = _mode != WaterMode.Fallback && _geometry is not null && ActiveAtlas() is not null ? _material : null;
        if (_geometry is null) return;
        _material.SetShaderParameter("modular_shoreline", Modular);
        _material.SetShaderParameter("shoreline_override", _shoreline.Family is { } family ? (int)family : -1);
        _material.SetShaderParameter("shoreline_view", (int)_shoreline.View);
        _material.SetShaderParameter("shoreline_transition", _shoreline.Transition);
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

    private void Draw()
    {
        if (_layout is not { } layout || !_bounds.HasArea()) return;
        Vector2 pitch = _bounds.Size / new Vector2(layout.Width, layout.Height);
        if (_geometry is { } geometry && _canvas.Material is not null && ActiveAtlas() is { } atlas)
        {
            var transform = new Transform2D(new Vector2(pitch.X, 0), new Vector2(0, pitch.Y), _bounds.Position);
            _canvas.DrawMesh(geometry.Mesh, atlas, transform);
            return;
        }
        _fallback ??= LoadTexture("water-static.png");
        Texture2D?[,]? composite = null;
        if (Modular)
        {
            var cached = _overflowShoreline is null ? StaticCache.GetOrCreateValue(layout) : _overflowStatic;
            if (!cached.Attempted || cached.Family != _shoreline.Family || cached.Transition != _shoreline.Transition)
            {
                cached.Tiles = _art!.ComposeStatic(layout, _shoreline, _fallback, _overflowShoreline);
                cached.Attempted = true;
                cached.Family = _shoreline.Family;
                cached.Transition = _shoreline.Transition;
            }
            composite = cached.Tiles;
        }
        for (int y = 0; y < layout.Height; y++)
        {
            for (int x = 0; x < layout.Width; x++)
            {
                if (layout.At(new(x, y)) is not { } tile) continue;
                var rect = new Rect2(_bounds.Position + new Vector2(x, y) * pitch, pitch);
                if (composite?[y, x] is { } texture)
                    _canvas.DrawTextureRect(texture, rect, false);
                else if (_fallback is { } fallback)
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
        _art = ShorelineArt.Load();
        if (ResourceLoader.Exists(ShaderPath) && GD.Load<Shader>(ShaderPath) is { } shader && shader.GetShaderUniformList().Count > 0)
            _shader = shader;
    }

    internal static Texture2D? LoadTexture(string name)
    {
        string path = Directory + name;
        return ResourceLoader.Exists(path) && GD.Load<Texture2D>(path) is { } texture && texture.GetSize() == AtlasSize
            ? texture : null;
    }

    private static Texture2D? DepthAtlas() => _art?.Color ?? (_legacy ??= LoadTexture("water-atlas.png"));

    private Texture2D? ActiveAtlas() => Modular ? _art!.Color : _legacy ??= LoadTexture("water-atlas.png");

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
        return new Geometry(triangles.Commit(), ImageTexture.CreateFromImage(image), ShorelineArt.BuildLookup(layout));
    }

    private static bool[,,] ReadBankSamples()
    {
        using var image = DepthAtlas()!.GetImage();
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

    internal static Vector2 SourceOrigin(WaterShape shape) =>
        new(shape.AtlasIndex % Columns * Stride + Padding, shape.AtlasIndex / Columns * Stride + Padding);

    private sealed record Geometry(ArrayMesh Mesh, Texture2D Depth, Texture2D Shoreline);

    private sealed class StaticLayout
    {
        internal bool Attempted;
        internal ShorelineFamily? Family;
        internal float Transition;
        internal Texture2D?[,]? Tiles;
    }
}
