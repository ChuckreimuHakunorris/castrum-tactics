#nullable enable

using System;
using System.Collections.Generic;
using Godot;

internal sealed class ShorelineArt(Texture2D color, ImageTexture mask, Texture2D grass, Texture2D snow)
{
    internal Texture2D Color { get; } = color;
    internal ImageTexture Mask { get; } = mask;
    internal Texture2D Grass { get; } = grass;
    internal Texture2D Snow { get; } = snow;
    private StaticPixels? _pixels;

    internal static ShorelineArt? Load()
    {
        var color = WaterSurface.LoadTexture("water-shore-color.png");
        var importedMask = WaterSurface.LoadTexture("water-shore-weight.png");
        var grass = LoadGround(TerrainCatalog.PlainGrass);
        var snow = LoadGround(SnowTerrain.PlainTexture);
        if (color is null || importedMask is null || grass is null || snow is null) return null;
        using var image = importedMask.GetImage();
        if (image is null || image.IsEmpty()) return null;
        image.Convert(Image.Format.R8);
        return new(color, ImageTexture.CreateFromImage(image), grass, snow);

        static Texture2D? LoadGround(string path) => ResourceLoader.Exists(path) &&
            BoardTerrainArt.GetTexture(path) is { } texture && texture.GetSize() == new Vector2(WaterSurface.Size, WaterSurface.Size)
            ? texture : null;
    }

    internal static Texture2D BuildLookup(WaterLayout layout)
    {
        var bytes = new byte[layout.Width * layout.Height * 8];
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
                layout.Shoreline.At(x, y).Write(bytes.AsSpan(8 * (y * layout.Width + x), 8));
        using var image = Image.CreateFromData(2 * layout.Width, layout.Height, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(image);
    }

    internal Texture2D?[,]? ComposeStatic(WaterLayout layout, ShorelineSettings settings, Texture2D? legacy)
    {
        _pixels ??= StaticPixels.Read(this, legacy);
        if (_pixels is not { } pixels) return null;
        var tiles = new Texture2D?[layout.Height, layout.Width];
        var unique = new Dictionary<(WaterShape Shape, ShorelineWeights Weights), Texture2D>();
        for (int y = 0; y < layout.Height; y++)
        {
            for (int x = 0; x < layout.Width; x++)
            {
                if (layout.At(new(x, y)) is not { } tile) continue;
                var weights = layout.Shoreline.At(x, y);
                if (settings.Family is { } family)
                {
                    byte value = ShorelineLayout.PaletteWeight(family);
                    weights = new(value, value, value, value, value, value, value, value);
                }
                var key = (tile.Shape, weights);
                if (!unique.TryGetValue(key, out var texture))
                {
                    texture = pixels.Tile(tile.Shape, weights, settings.Transition);
                    unique.Add(key, texture);
                }
                tiles[y, x] = texture;
            }
        }
        return tiles;
    }

    internal static byte StaticChannel(byte retained, byte coverage, byte mask, float ground, int tint)
    {
        float replacement = mask / 255f;
        float waterTint = 0.49f * (1 - coverage / 255f) * (1 - replacement);
        return (byte)Math.Clamp(MathF.Round((retained + ground * replacement) * (1 - waterTint) + tint * waterTint), 0, 255);
    }

    private sealed record StaticPixels(byte[] Color, byte[] Mask, byte[] Grass, byte[] Snow, byte[] Legacy)
    {
        internal static StaticPixels? Read(ShorelineArt art, Texture2D? legacy)
        {
            using var color = art.Color.GetImage();
            using var mask = art.Mask.GetImage();
            using var grass = art.Grass.GetImage();
            using var snow = art.Snow.GetImage();
            using var fallback = legacy?.GetImage();
            if (color is null || mask is null || grass is null || snow is null || fallback is null ||
                color.IsEmpty() || mask.IsEmpty() || grass.IsEmpty() || snow.IsEmpty() || fallback.IsEmpty()) return null;
            color.Convert(Image.Format.Rgba8);
            grass.Convert(Image.Format.Rgb8);
            snow.Convert(Image.Format.Rgb8);
            fallback.Convert(Image.Format.Rgb8);
            return new(color.GetData(), mask.GetData(), grass.GetData(), snow.GetData(), fallback.GetData());
        }

        internal Texture2D Tile(WaterShape shape, ShorelineWeights weights, float transition)
        {
            const int size = WaterSurface.Size;
            var origin = WaterSurface.SourceOrigin(shape);
            var data = new byte[size * size * 3];
            ReadOnlySpan<int> tint = [42, 178, 197];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int atlas = ((int)origin.Y + y) * (int)WaterSurface.AtlasSize.X + (int)origin.X + x;
                    int local = (y * size + x) * 3;
                    byte weight = Mask[atlas];
                    if (weight == 0)
                    {
                        Legacy.AsSpan(atlas * 3, 3).CopyTo(data.AsSpan(local, 3));
                        continue;
                    }
                    float snow = weights.SnowAt((x + 0.5f) / size, (y + 0.5f) / size, transition);
                    int source = atlas * 4;
                    for (int channel = 0; channel < 3; channel++)
                    {
                        float ground = Grass[local + channel] + (Snow[local + channel] - Grass[local + channel]) * snow;
                        data[local + channel] = StaticChannel(Color[source + channel], Color[source + 3], weight, ground, tint[channel]);
                    }
                }
            }
            using var image = Image.CreateFromData(size, size, false, Image.Format.Rgb8, data);
            return ImageTexture.CreateFromImage(image);
        }
    }
}
