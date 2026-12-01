#nullable enable

using System;
using System.Collections.Generic;
using Godot;

internal sealed class ShorelineArt(Texture2D color, ImageTexture mask, Texture2D grass, Texture2D snow, Texture2D sand)
{
    internal Texture2D Color { get; } = color;
    internal ImageTexture Mask { get; } = mask;
    internal Texture2D Grass { get; } = grass;
    internal Texture2D Snow { get; } = snow;
    internal Texture2D Sand { get; } = sand;
    private StaticPixels? _pixels;

    internal static ShorelineArt? Load()
    {
        var color = WaterSurface.LoadTexture("water-shore-color.png");
        var importedMask = WaterSurface.LoadTexture("water-shore-weight.png");
        var grass = LoadGround(TerrainCatalog.PlainGrass);
        var snow = LoadGround(SnowTerrain.PlainTexture);
        var sand = LoadGround(SandTerrain.PlainTexture);
        if (color is null || importedMask is null || grass is null || snow is null || sand is null) return null;
        using var image = importedMask.GetImage();
        if (image is null || image.IsEmpty()) return null;
        image.Convert(Image.Format.R8);
        return new(color, ImageTexture.CreateFromImage(image), grass, snow, sand);

        static Texture2D? LoadGround(string path) => ResourceLoader.Exists(path) &&
            BoardTerrainArt.GetTexture(path) is { } texture && texture.GetSize() == new Vector2(WaterSurface.Size, WaterSurface.Size)
            ? texture : null;
    }

    internal static Texture2D BuildLookup(WaterLayout layout, ShorelineLayout? overflow = null)
    {
        var shoreline = overflow ?? layout.Shoreline;
        int planeSize = layout.Width * layout.Height * 8;
        bool hasSand = shoreline.HasSand;
        var bytes = new byte[hasSand ? planeSize * 2 : planeSize];
        for (int y = 0; y < layout.Height; y++)
            for (int x = 0; x < layout.Width; x++)
            {
                int offset = 8 * (y * layout.Width + x);
                var weights = shoreline.At(x, y);
                weights.Snow.Write(bytes.AsSpan(offset, 8));
                if (hasSand) weights.Sand.Write(bytes.AsSpan(planeSize + offset, 8));
            }
        using var image = Image.CreateFromData(2 * layout.Width, hasSand ? 2 * layout.Height : layout.Height, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(image);
    }

    internal Texture2D?[,]? ComposeStatic(WaterLayout layout, ShorelineSettings settings, Texture2D? legacy,
        ShorelineLayout? overflow = null)
    {
        _pixels ??= StaticPixels.Read(this, legacy);
        if (_pixels is not { } pixels) return null;
        var tiles = new Texture2D?[layout.Height, layout.Width];
        var unique = new Dictionary<(WaterShape Shape, ShorelineBlend Weights), Texture2D>();
        for (int y = 0; y < layout.Height; y++)
        {
            for (int x = 0; x < layout.Width; x++)
            {
                if (layout.At(new(x, y)) is not { } tile) continue;
                var weights = (overflow ?? layout.Shoreline).At(x, y);
                if (settings.Family is { } family) weights = ShorelineBlend.Uniform(family);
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

    private sealed record StaticPixels(byte[] Color, byte[] Mask, byte[] Grass, byte[] Snow, byte[] Sand, byte[] Legacy)
    {
        internal static StaticPixels? Read(ShorelineArt art, Texture2D? legacy)
        {
            using var color = art.Color.GetImage();
            using var mask = art.Mask.GetImage();
            using var grass = art.Grass.GetImage();
            using var snow = art.Snow.GetImage();
            using var sand = art.Sand.GetImage();
            using var fallback = legacy?.GetImage();
            if (color is null || mask is null || grass is null || snow is null || sand is null || fallback is null ||
                color.IsEmpty() || mask.IsEmpty() || grass.IsEmpty() || snow.IsEmpty() || sand.IsEmpty() || fallback.IsEmpty()) return null;
            color.Convert(Image.Format.Rgba8);
            grass.Convert(Image.Format.Rgb8);
            snow.Convert(Image.Format.Rgb8);
            sand.Convert(Image.Format.Rgb8);
            fallback.Convert(Image.Format.Rgb8);
            return new(color.GetData(), mask.GetData(), grass.GetData(), snow.GetData(), sand.GetData(), fallback.GetData());
        }

        internal Texture2D Tile(WaterShape shape, ShorelineBlend weights, float transition)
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
                    float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                    float snow = weights.Snow.Sample(u, v, transition);
                    float sand = weights.Sand == default ? 0 : weights.Sand.Sample(u, v, transition);
                    int source = atlas * 4;
                    for (int channel = 0; channel < 3; channel++)
                    {
                        int grass = Grass[local + channel];
                        float ground = grass + (Snow[local + channel] - grass) * snow + (Sand[local + channel] - grass) * sand;
                        data[local + channel] = StaticChannel(Color[source + channel], Color[source + 3], weight, ground, tint[channel]);
                    }
                }
            }
            using var image = Image.CreateFromData(size, size, false, Image.Format.Rgb8, data);
            return ImageTexture.CreateFromImage(image);
        }
    }
}
