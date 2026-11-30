#nullable enable

using Godot;

internal static class ForestArtwork
{
    private const int Slot = 132;
    private static readonly Vector2 AtlasSize = new(2 * Slot, Slot);
    private static readonly Texture2D Ordinary = BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + "tree_base_01.png");
    private static readonly Texture2D Snow = BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + "tree_snow_01.png");
    private static readonly Rect2 OrdinaryRegion = Region(ForestFamily.Ordinary);
    private static readonly Rect2 SnowRegion = Region(ForestFamily.Snow);
    private static ImageTexture? _atlas;

    internal static readonly ForestArtGeometry OrdinaryGeometry = new(Ordinary.GetSize(), new(0.49f, 0.98f));
    internal static readonly ForestArtGeometry SnowGeometry = new(Snow.GetSize(), new(0.50f, 0.98f));

    internal static Texture2D TextureFor(ForestFamily family) => family == ForestFamily.Snow ? Snow : Ordinary;
    internal static Rect2 UvRegion(ForestFamily family) => family == ForestFamily.Snow ? SnowRegion : OrdinaryRegion;
    internal static Texture2D Atlas => _atlas ??= BuildAtlas();

    private static Vector2I Origin(ForestFamily family) => new(family == ForestFamily.Snow ? Slot + 2 : 2, 2);

    private static Rect2 Region(ForestFamily family) => new((Vector2)Origin(family) / AtlasSize,
        TextureFor(family).GetSize() / AtlasSize);

    private static ImageTexture BuildAtlas()
    {
        using var atlas = Image.CreateEmpty(2 * Slot, Slot, false, Image.Format.Rgba8);
        foreach (ForestFamily family in new[] { ForestFamily.Ordinary, ForestFamily.Snow })
        {
            using var image = TextureFor(family).GetImage();
            image.Convert(Image.Format.Rgba8);
            Vector2I size = image.GetSize();
            Vector2I origin = Origin(family);
            atlas.BlitRect(image, new Rect2I(Vector2I.Zero, size), origin);
            // Extend the edge texels so linear sampling matches the standalone reflection art.
            for (int y = -1; y <= size.Y; y++)
                for (int x = -1; x <= size.X; x++)
                {
                    if (x >= 0 && x < size.X && y >= 0 && y < size.Y) continue;
                    atlas.SetPixel(origin.X + x, origin.Y + y,
                        image.GetPixel(Mathf.Clamp(x, 0, size.X - 1), Mathf.Clamp(y, 0, size.Y - 1)));
                }
        }
        return ImageTexture.CreateFromImage(atlas);
    }
}
