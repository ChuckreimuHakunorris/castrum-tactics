#nullable enable

using System;
using System.Collections.Generic;
using CastrumTactics.Domain;

internal enum SettlementObject { None, Bush, Berries, Wall, Arch, Tower, Timber, Stone, Thatched }
internal enum RoofPalette { Automatic, Terracotta, Slate, Green, Ochre, Brown, Purple }

internal readonly record struct SettlementLook(SettlementObject Object, RoofPalette Roof = RoofPalette.Automatic);

internal readonly record struct SettlementSettings(int Bush, int Ruin, int House, RoofPalette Roof, bool Paving)
{
    internal static readonly SettlementSettings Defaults = new(0, 0, 0, RoofPalette.Automatic, true);

    internal SettlementLook Apply(SettlementLook original)
    {
        var type = original.Object switch
        {
            SettlementObject.Bush or SettlementObject.Berries when Bush > 0 => SettlementObject.Bush + (Bush - 1),
            >= SettlementObject.Wall and <= SettlementObject.Tower when Ruin > 0 => SettlementObject.Wall + (Ruin - 1),
            >= SettlementObject.Timber and <= SettlementObject.Thatched when House > 0 => SettlementObject.Timber + (House - 1),
            _ => original.Object,
        };
        return new(type, Roof == RoofPalette.Automatic ? original.Roof : Roof);
    }
}

internal static class SettlementTerrain
{
    internal const string Paving = "cobblestone";
    internal const string PavingTexture = TerrainCatalog.AssetDirectory + "settlement-cobblestone.png";
    private static readonly string[] Names = ["", "bush", "berries", "wall", "arch", "tower", "timber", "stone", "thatched"];
    internal static readonly string[] RoofNames = ["", "terracotta", "slate", "green", "ochre", "brown", "purple"];
    internal static readonly string[] RoofColors = ["#9D483A", "#BB4934", "#496D98", "#527D42", "#B58B36", "#79543C", "#785B89"];
    private static readonly uint StyleHash = TerrainVisualRandom.HashText("settlement");

    internal static bool IsObject(string? type) => type is "bush" or "ruin" or "house" or "town";
    internal static bool IsPaved(TileVisual visual) => visual.Prop == Paving;
    internal static bool ShowsPaving(CellState cell, TileVisual visual, SettlementSettings settings) =>
        settings.Paving && cell.Terrain == TerrainType.Playable && TerrainCatalog.Damage(cell) == 0 && IsPaved(visual);

    internal static RoofPalette ReadRoof(string name)
    {
        int index = Array.IndexOf(RoofNames, name);
        return index > 0 ? (RoofPalette)index : RoofPalette.Automatic;
    }

    internal static SettlementLook Resolve(TileVisual tile, uint seed, BoardPosition position)
    {
        uint roll = TerrainVisualRandom.Tile(seed, position, StyleHash);
        string? variant = tile.AuthoredVariant ? tile.ArtVariant : null;
        var style = tile.Terrain switch
        {
            "bush" => variant switch
            {
                "plain" => SettlementObject.Bush,
                "berries" => SettlementObject.Berries,
                _ => SettlementObject.Bush + TerrainVisualRandom.WeightedIndex(roll, TerrainRandomChannel.Base, 2),
            },
            "ruin" => variant switch
            {
                "wall" => SettlementObject.Wall,
                "arch" => SettlementObject.Arch,
                "tower" => SettlementObject.Tower,
                _ => SettlementObject.Wall + TerrainVisualRandom.WeightedIndex(roll, TerrainRandomChannel.Base, 3),
            },
            "house" or "town" => variant switch
            {
                "timber" => SettlementObject.Timber,
                "stone" => SettlementObject.Stone,
                "thatched" => SettlementObject.Thatched,
                _ => SettlementObject.Timber + TerrainVisualRandom.WeightedIndex(roll, TerrainRandomChannel.Base,
                    tile.AuthoredRoof == RoofPalette.Automatic ? 3 : 2),
            },
            _ => SettlementObject.None,
        };
        var roof = tile.AuthoredRoof == RoofPalette.Automatic
            ? RoofPalette.Terracotta + TerrainVisualRandom.WeightedIndex(roll, TerrainRandomChannel.Accent, 6)
            : tile.AuthoredRoof;
        return new(style, roof);
    }

    internal static string TexturePath(SettlementLook look)
    {
        string name = Names[(int)look.Object];
        if (look.Object is SettlementObject.Timber or SettlementObject.Stone)
        {
            var roof = look.Roof != RoofPalette.Automatic ? look.Roof :
                look.Object == SettlementObject.Timber ? RoofPalette.Terracotta : RoofPalette.Slate;
            name += "-" + RoofNames[(int)roof];
        }
        return TerrainCatalog.AssetDirectory + "settlement-" + name + ".png";
    }

    internal static IEnumerable<string> ArtworkPaths()
    {
        yield return PavingTexture;
        for (var type = SettlementObject.Bush; type <= SettlementObject.Thatched; type++)
        {
            if (type is SettlementObject.Timber or SettlementObject.Stone)
            {
                for (var palette = RoofPalette.Terracotta; palette <= RoofPalette.Purple; palette++)
                    yield return TexturePath(new(type, palette));
            }
            else
            {
                yield return TexturePath(new(type));
            }
        }
    }
}
