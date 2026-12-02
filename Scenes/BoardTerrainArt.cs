#nullable enable

using System.Collections.Generic;
using CastrumTactics.Domain;
using Godot;

internal static class BoardTerrainArt
{
    private static readonly Dictionary<string, Texture2D> Textures = [];
    private static readonly Dictionary<(string Type, string Variant, int Damage), Texture2D> Tiles = [];
    private static readonly Color Weathered = new(0.91f, 0.94f, 0.90f);
    internal static readonly IReadOnlyList<string> GrassDamageTextures =
        [TerrainCatalog.AssetDirectory + "grass_damage_1.png", TerrainCatalog.AssetDirectory + "grass_damage_2.png",
         TerrainCatalog.AssetDirectory + "grass_damage_3.png"];

    internal static string GetTexturePath(CellState cell, TileVisual visual = default)
    {
        if (visual.Settlement.Object != SettlementObject.None) return SettlementTerrain.TexturePath(visual.Settlement);
        var (type, variant, damage) = Key(cell, visual);
        return SurfaceFor(type, damage, visual).Texture ?? PathFor(type, variant, damage);
    }

    internal static (string? Texture, bool Tint, bool Decorations) SurfaceFor(string type, int damage, TileVisual visual)
    {
        // Replacement artwork owns the entire surface. Only the healthy pass may draw its props.
        string? replacement = (type is "grass" or "snow" or "sand") && damage > 0 ? GrassDamageTextures[damage - 1] : null;
        if (replacement is not null) return (replacement, false, false);
        if (type == "snow-mountain") return (TerrainCatalog.AssetDirectory + "mountain_snow_01.png", false, false);
        if (type == "pyramid") return (TerrainCatalog.Pyramid, false, false);
        if (type == "snow-forest") return (SnowTerrain.PlainTexture, false, false);
        if (type == "rock") return (visual.Appearance?.Base.Texture ?? TerrainCatalog.PlainRock, false, false);
        string? texture = type == "forest" ? null : visual.Appearance?.Base.Texture ?? type switch
        {
            "grass" => TerrainCatalog.PlainGrass,
            "snow" => SnowTerrain.PlainTexture,
            "sand" => PathFor(type, visual.ArtVariant ?? "plain", damage),
            _ => null,
        };
        return (texture, visual.Variant == TileVariant.Weathered, true);
    }

    private static (string Type, string Variant, int Damage) Key(CellState cell, TileVisual visual) =>
        (visual.Terrain ?? TerrainCatalog.DefaultType(cell.Terrain), visual.ArtVariant ?? "plain", TerrainCatalog.Damage(cell));

    internal static string PathFor(string type, string variant, int damage)
    {
        if (type == "bridge") return BridgeArt.DeckPath(variant, damage);
        if (type == "pyramid") return TerrainCatalog.Pyramid;
        if (type == "sand") return damage > 0 ? GrassDamageTextures[damage - 1] :
            variant == "dunes" ? SandTerrain.DuneTexture : SandTerrain.PlainTexture;
        string suffix = damage == 0 ? "" : $"-{damage}";
        return $"{TerrainCatalog.AssetDirectory}{type}-{variant}{suffix}.png";
    }

    internal static Texture2D GetTexture(string path)
    {
        if (!Textures.TryGetValue(path, out var texture))
        {
            texture = GD.Load<Texture2D>(path);
            Textures.Add(path, texture);
        }
        return texture;
    }

    internal static void Draw(CanvasItem canvas, Rect2 tile, CellState cell, TileVisual visual, Rect2? interior = null,
        SettlementSettings? settlements = null)
    {
        if (visual.Settlement.Object != SettlementObject.None)
        {
            DrawForestFloor(canvas, tile, visual);
            DrawSettlement(canvas, tile, interior ?? tile, (settlements ?? SettlementSettings.Defaults).Apply(visual.Settlement));
            return;
        }
        var key = Key(cell, visual);
        var surface = SurfaceFor(key.Type, key.Damage, visual);
        if (key.Type == "rock" && surface.Texture is { } rockPath)
        {
            canvas.DrawTextureRect(GetTexture(TerrainCatalog.PlainGrass), tile, false);
            Rect2 available = interior ?? tile;
            if (!available.HasArea()) return;
            var texture = GetTexture(rockPath);
            canvas.DrawTextureRect(texture, FitRock(texture, available), false);
            return;
        }
        Color tint = surface.Tint ? Weathered : Colors.White;
        if (surface.Texture is { } path)
        {
            canvas.DrawTextureRect(GetTexture(path), tile, false, tint);
        }
        else
        {
            if (!Tiles.TryGetValue(key, out var texture))
            {
                texture = GetTexture(PathFor(key.Type, key.Variant, key.Damage));
                Tiles.Add(key, texture);
            }
            canvas.DrawTextureRect(texture, tile, false, tint);
        }

        if (!surface.Decorations) return;
        if (ResolveAccent(visual) is { } accent) DrawAccent(canvas, tile, accent);

        // Retain the two authored v1 marks on the new default art.
        if (visual.NorthRockEdge || visual.StoneAccent)
        {
            var rock = GetTexture(TerrainCatalog.AssetDirectory + "rock-plain.png");
            if (visual.NorthRockEdge)
                canvas.DrawTextureRect(rock, new Rect2(tile.Position, new Vector2(tile.Size.X, tile.Size.Y * 0.10f)), false);
            if (visual.StoneAccent)
                canvas.DrawTextureRect(rock, new Rect2(tile.Position + tile.Size * 0.76f, tile.Size * 0.15f), false);
        }
    }

    internal static TerrainAccentPlacement? ResolveAccent(TileVisual visual)
    {
        if (SettlementTerrain.IsPaved(visual)) return null;
        if (visual.Appearance is { } appearance) return appearance.Accent;
        return visual.Prop is { } prop ? TerrainAccentPlacement.Legacy(prop) : null;
    }

    internal static Texture2D? RockForeground(CellState cell, TileVisual visual) =>
        cell.Terrain == TerrainType.Inaccessible && visual.Terrain is null or "rock"
            ? GetTexture(GetTexturePath(cell, visual)) : null;

    internal static int OverflowObjectSlot(TileVisual visual) => (visual.Terrain, visual.ArtVariant) switch
    {
        ("forest", "cluster") => 1,
        ("forest", _) => 0,
        _ => -1,
    };

    internal static void DrawSettlement(CanvasItem canvas, Rect2 tile, Rect2 interior, SettlementLook look)
    {
        var texture = GetTexture(SettlementTerrain.TexturePath(look));
        var area = SettlementBounds(texture.GetSize(), tile, interior, look.Object);
        if (area.HasArea()) canvas.DrawTextureRect(texture, area, false);
    }

    internal static Rect2 SettlementBounds(Vector2 extent, Rect2 tile, Rect2 interior, SettlementObject type)
    {
        bool bush = type is SettlementObject.Bush or SettlementObject.Berries;
        var room = bush ? new Rect2(tile.Position, tile.Size * .84f) : interior;
        if (!room.HasArea()) return default;
        var area = FitSprite(extent, room);
        float center = bush ? tile.GetCenter().X : room.GetCenter().X;
        float bottom = bush ? tile.Position.Y + tile.Size.Y * .94f : room.End.Y;
        return new Rect2(new Vector2(center - area.Size.X * .5f, bottom - area.Size.Y), area.Size);
    }

    internal static void DrawPaving(CanvasItem canvas, Rect2 tile) =>
        canvas.DrawTextureRect(GetTexture(SettlementTerrain.PavingTexture), tile, false);

    internal static void DrawOverflowObject(CanvasItem canvas, Rect2 tile, int slot) =>
        canvas.DrawTextureRectRegion(GetTexture(TerrainCatalog.AssetDirectory + "terrain-overflow-objects.png"),
            tile, new Rect2(slot * 128, 0, 128, 128));

    internal static void DrawForestFloor(CanvasItem canvas, Rect2 tile, TileVisual visual) =>
        canvas.DrawTextureRect(GetTexture(visual.Terrain == "snow-forest" ? SnowTerrain.PlainTexture :
            visual.Appearance?.Base.Texture ?? TerrainCatalog.PlainGrass), tile, false);

    internal static Rect2 FitRock(Texture2D texture, Rect2 available) => FitSprite(texture.GetSize(), available);

    private static Rect2 FitSprite(Vector2 extent, Rect2 available)
    {
        Vector2 size = extent * Mathf.Min(available.Size.X / extent.X, available.Size.Y / extent.Y);
        return new Rect2(available.GetCenter() - size / 2, size);
    }

    private static void DrawAccent(CanvasItem canvas, Rect2 tile, TerrainAccentPlacement accent)
    {
        Vector2 center = tile.Position + tile.Size * new Vector2(accent.CenterX, accent.CenterY);
        Vector2 size = tile.Size * new Vector2(accent.Width, accent.Height);
        var texture = GetTexture(accent.Texture);
        if (accent.Mirror)
        {
            canvas.DrawSetTransform(center, 0, new Vector2(-1, 1));
            canvas.DrawTextureRect(texture, new Rect2(-size / 2, size), false);
            canvas.DrawSetTransform(Vector2.Zero);
        }
        else
        {
            canvas.DrawTextureRect(texture, new Rect2(center - size / 2, size), false);
        }
    }
}
