using CastrumTactics.Domain;
using Godot;

internal readonly record struct BridgeSettings(bool Railings, float HorizontalHeight, float VerticalWidth, bool Markers)
{
    internal static readonly BridgeSettings Defaults = new(true, 0.20f, 31f / 256, false);
}

internal static class BridgeArt
{
    private const string Directory = TerrainCatalog.AssetDirectory + "Water/";
    private static readonly Color ExteriorMarker = new("#83fff5");
    private static readonly Color InternalMarker = new("#ffbc62");

    internal static string DeckPath(string variant, int damage) => $"{Directory}bridge-{variant}{(damage == 0 ? "" : $"-{damage}")}.png";

    internal static void DrawDeck(CanvasItem canvas, Rect2 tile, BridgeOrientation orientation, CellState cell) =>
        canvas.DrawTextureRect(BoardTerrainArt.GetTexture(DeckPath(orientation == BridgeOrientation.EastWest ? "ew" : "ns",
            TerrainCatalog.Damage(cell))), tile, false);

    internal static Rect2 RailingBounds(Rect2 tile, BridgeSide side, float thickness) => side switch
    {
        BridgeSide.North => new(tile.Position.X, tile.Position.Y - tile.Size.Y * thickness, tile.Size.X, tile.Size.Y * thickness),
        BridgeSide.South => new(tile.Position.X, tile.End.Y - tile.Size.Y * thickness, tile.Size.X, tile.Size.Y * thickness),
        BridgeSide.West => new(tile.Position.X - tile.Size.X * thickness, tile.Position.Y, tile.Size.X * thickness, tile.Size.Y),
        _ => new(tile.End.X, tile.Position.Y, tile.Size.X * thickness, tile.Size.Y),
    };

    internal static void DrawRailing(CanvasItem canvas, Rect2 tile, BridgeEdge edge, BridgeSettings settings)
    {
        float thickness = edge.Horizontal ? settings.HorizontalHeight : settings.VerticalWidth;
        canvas.DrawTextureRect(RailingTexture(edge.Horizontal),
            RailingBounds(tile, edge.Side, thickness), false);
    }

    internal static Texture2D RailingTexture(bool horizontal) =>
        BoardTerrainArt.GetTexture($"{Directory}bridge-railing-{(horizontal ? "horizontal" : "vertical")}.png");

    internal static void DrawMarker(CanvasItem canvas, Rect2 tile, BridgeSide side, bool external)
    {
        var strip = RailingBounds(tile, side, 0.14f);
        var center = strip.GetCenter();
        // Keep the south marker on the qualifying neighbor so it stays visible below the foreground rail.
        if (side == BridgeSide.South) center.Y += strip.Size.Y;
        canvas.DrawCircle(center, tile.Size.X * 0.045f, external ? ExteriorMarker : InternalMarker, antialiased: true);
    }

    internal static bool HideGrave(CellState cell, TileVisual visual) =>
        cell.Piece == PieceType.Grave && cell.GroundHealth == 0 && visual.Terrain == "bridge";
}
