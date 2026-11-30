#nullable enable

using System;
using System.Collections.Generic;
using Godot;
using CastrumTactics.Domain;

internal readonly record struct ReflectionArt(Texture2D Texture, Texture2D? Mask, Color Faction);
internal readonly record struct WaterReflection(BoardPosition Target, ReflectionArt Art, Rect2 Footprint, bool Mirror = false);

internal sealed class WaterReflections
{
    private const int Columns = 8, Rows = 4, Slot = 132, Padding = 2;
    private const int AtlasWidth = Columns * Slot, SheetHeight = Rows * Slot;
    private static readonly Dictionary<(Texture2D, Texture2D?), Vector2I> Slots = [];
    private static readonly HashSet<Texture2D> ReportedUnsupportedArt = [];
    private static Image? _atlas;
    private static ImageTexture? _atlasTexture;
    private ImageTexture? _lookup;
    private WaterLayout? _layout;
    private readonly List<WaterReflection> _active = [];

    internal static BoardPosition? Target(WaterLayout layout, BoardPosition source)
    {
        var below = new BoardPosition(source.X, source.Y + 1);
        return (uint)source.X < (uint)layout.Width && source.Y >= 0 && (uint)below.Y < (uint)layout.Height &&
            layout.At(below) is not null ? below : null;
    }

    internal static BoardPosition? RailingTarget(WaterLayout layout, BridgeEdge edge) =>
        edge.Side == BridgeSide.South && Target(layout, edge.Position) is { } below &&
        layout.At(below) is { Bridge: false } ? below : null;

    internal int Count => _active.Count;

    internal bool Update(WaterLayout layout, List<WaterReflection> sources, ShaderMaterial material)
    {
        if (ReferenceEquals(_layout, layout) && _active.Count == sources.Count && Matches(sources)) return _active.Count > 0;
        _layout = layout;
        _active.Clear();
        if (sources.Count == 0) return false;

        using var image = Image.CreateEmpty(layout.Width * 3, layout.Height, false, Image.Format.Rgbaf);
        int previousSlots = Slots.Count;
        foreach (var source in sources)
        {
            if (AddToAtlas(source.Art) is not { } origin) continue;
            int x = source.Target.X * 3, y = source.Target.Y;
            Vector2 extent = source.Art.Texture.GetSize();
            var footprint = source.Footprint;
            var faction = source.Art.Faction;
            image.SetPixel(x, y, new Color(origin.X, origin.Y, extent.X, extent.Y));
            image.SetPixel(x + 1, y, new Color(footprint.Position.X, footprint.Position.Y, footprint.Size.X, footprint.Size.Y));
            int flags = (source.Art.Mask is null ? 0 : 1) + (source.Mirror ? 2 : 0);
            image.SetPixel(x + 2, y, new Color(faction.R, faction.G, faction.B, flags));
            _active.Add(source);
        }
        if (_active.Count == 0) return false;

        if (_atlasTexture is null) _atlasTexture = ImageTexture.CreateFromImage(_atlas!);
        else if (previousSlots != Slots.Count) _atlasTexture.Update(_atlas!);
        if (_lookup is null || _lookup.GetSize() != image.GetSize()) _lookup = ImageTexture.CreateFromImage(image);
        else _lookup.Update(image);
        material.SetShaderParameter("reflected_art", _atlasTexture);
        material.SetShaderParameter("reflected_tiles", _lookup);
        return true;
    }

    private bool Matches(List<WaterReflection> sources)
    {
        for (int i = 0; i < sources.Count; i++)
            if (sources[i] != _active[i]) return false;
        return true;
    }

    private static Vector2I? AddToAtlas(ReflectionArt art)
    {
        var key = (art.Texture, art.Mask);
        if (Slots.TryGetValue(key, out var origin)) return origin;
        if (Slots.Count == Columns * Rows || art.Texture.GetWidth() > Slot - 2 * Padding ||
            art.Texture.GetHeight() > Slot - 2 * Padding)
        {
            if (ReportedUnsupportedArt.Add(art.Texture))
                GD.PushWarning($"Reflection artwork {art.Texture.ResourcePath} exceeds the atlas capacity (32 slots of 128 × 128).");
            return null;
        }

        _atlas ??= Image.CreateEmpty(AtlasWidth, SheetHeight * 2, false, Image.Format.Rgba8);
        int index = Slots.Count;
        origin = new Vector2I(index % Columns * Slot + Padding, index / Columns * Slot + Padding);
        Copy(art.Texture, origin);
        if (art.Mask is { } mask) Copy(mask, origin + new Vector2I(0, SheetHeight));
        Slots.Add(key, origin);
        return origin;
    }

    // Copy the production texels once. The lower half stores masks independently of faction color.
    private static void Copy(Texture2D texture, Vector2I origin)
    {
        using var pixels = texture.GetImage();
        pixels.Convert(Image.Format.Rgba8);
        _atlas!.BlitRect(pixels, new Rect2I(Vector2I.Zero, pixels.GetSize()), origin);
    }
}
