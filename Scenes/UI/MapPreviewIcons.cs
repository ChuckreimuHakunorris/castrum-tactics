using CastrumTactics.Domain;
using Godot;

internal enum MapPreviewIcon
{
    Grass, Water, Forest, Mountain, Rock, BridgeEastWest, BridgeNorthSouth, Snow, Sand,
    Bush, BerryBush, Ruin, House, Town, SnowMountain, SnowForest, Pyramid,
}

internal static class MapPreviewIcons
{
    private static readonly Color Grass = new("#8CBA58");
    private static readonly Color BlockedGround = new("#6E914F");
    private static readonly Color Water = new("#419FCE");
    private static readonly Color Snow = new("#E0E9ED");
    private static readonly Color Sand = new("#DCC18A");
    private static readonly Color PyramidRear = new("#A96929");
    private static readonly Color PyramidEast = new("#D48631");
    private static readonly Color PyramidFront = new("#F8CE76");
    private static readonly Color PyramidWest = new("#EAA34E");
    private static readonly Vector2 Apex = new(.5f, .3f);
    private static readonly Vector2[] PyramidNorthFace = [Vector2.Zero, Vector2.Right, Apex];
    private static readonly Vector2[] PyramidEastFace = [Vector2.Right, Vector2.One, Apex];
    private static readonly Vector2[] PyramidSouthFace = [Vector2.One, Vector2.Down, Apex];
    private static readonly Vector2[] PyramidWestFace = [Vector2.Down, Vector2.Zero, Apex];
    private static readonly Color Deck = new("#B68B53");
    private static readonly Color Plank = new("#896438");
    private static readonly Color Rail = new("#795732");
    private static readonly Color Leaves = new("#315F3B");
    private static readonly Color Canopy = new("#447F45");
    private static readonly Color Stone = new("#626975");
    private static readonly Color Facet = new("#838C98");
    private static readonly Color Snowcap = new("#FCFDFE");
    private static readonly Color Berry = new("#C84442");
    private static readonly Color Wall = new("#E7CA92");
    private static readonly Color Roof = new("#9D483A");
    private static readonly Color Door = new("#61472D");
    private static readonly Color Shield = new("#FFDA53");
    private static readonly Color ShieldOutline = new("#513A24");

    private static readonly Vector2[] Peak = [new(.13f, .77f), new(.46f, .22f), new(.76f, .77f)];
    private static readonly Vector2[] SecondPeak = [new(.47f, .77f), new(.68f, .39f), new(.87f, .77f)];
    private static readonly Vector2[] Cap = [new(.32f, .45f), new(.46f, .22f), new(.59f, .46f), new(.48f, .41f), new(.42f, .46f)];
    private static readonly Vector2[] SecondCap = [new(.60f, .53f), new(.68f, .39f), new(.75f, .53f), new(.68f, .50f)];
    private static readonly Vector2[] Boulder = [new(.19f, .63f), new(.28f, .41f), new(.51f, .29f), new(.72f, .36f),
        new(.83f, .55f), new(.74f, .72f), new(.36f, .76f)];
    private static readonly Vector2[] BoulderFacet = [new(.28f, .41f), new(.51f, .29f), new(.72f, .36f),
        new(.63f, .52f), new(.36f, .58f)];
    private static readonly Vector2[] BrokenWall = [new(.19f, .75f), new(.19f, .34f), new(.33f, .34f), new(.33f, .42f),
        new(.44f, .42f), new(.44f, .59f), new(.59f, .59f), new(.59f, .49f), new(.72f, .49f),
        new(.72f, .61f), new(.81f, .61f), new(.81f, .75f)];
    private static readonly Vector2[] HouseRoof = [new(.03f, .45f), new(.50f, .05f), new(.97f, .45f)];
    private static readonly Vector2[] ShieldEdge = [new(.24f, .18f), new(.76f, .18f), new(.73f, .59f), new(.64f, .72f),
        new(.50f, .82f), new(.36f, .72f), new(.27f, .59f)];
    private static readonly Vector2[] ShieldFace = [new(.30f, .24f), new(.70f, .24f), new(.67f, .57f), new(.60f, .68f),
        new(.50f, .75f), new(.40f, .68f), new(.33f, .57f)];
    private static readonly Vector2[] ShieldMark = [new(.50f, .33f), new(.60f, .47f), new(.50f, .61f), new(.40f, .47f)];

    internal static MapPreviewIcon Resolve(TerrainType terrain, TileVisual visual)
    {
        if (terrain == TerrainType.Playable)
            return (visual.Terrain, visual.ArtVariant) switch
            {
                ("snow", _) => MapPreviewIcon.Snow,
                ("sand", _) => MapPreviewIcon.Sand,
                ("bridge", "ew") => MapPreviewIcon.BridgeEastWest,
                ("bridge", "ns") => MapPreviewIcon.BridgeNorthSouth,
                _ => MapPreviewIcon.Grass,
            };
        return (visual.Terrain, visual.ArtVariant) switch
        {
            ("river" or "lake", _) => MapPreviewIcon.Water,
            ("forest", _) => MapPreviewIcon.Forest,
            ("snow-forest", _) => MapPreviewIcon.SnowForest,
            ("mountain", _) => MapPreviewIcon.Mountain,
            ("snow-mountain", _) => MapPreviewIcon.SnowMountain,
            ("pyramid", _) => MapPreviewIcon.Pyramid,
            ("bush", _) when visual.Settlement.Object == SettlementObject.Berries || visual.ArtVariant == "berries"
                => MapPreviewIcon.BerryBush,
            ("bush", _) => MapPreviewIcon.Bush,
            ("ruin", _) => MapPreviewIcon.Ruin,
            ("house", _) => MapPreviewIcon.House,
            ("town", _) => MapPreviewIcon.Town,
            _ => MapPreviewIcon.Rock,
        };
    }

    internal static Color Background(MapPreviewIcon icon) => icon switch
    {
        MapPreviewIcon.Grass => Grass,
        MapPreviewIcon.Snow or MapPreviewIcon.SnowMountain or MapPreviewIcon.SnowForest => Snow,
        MapPreviewIcon.Sand => Sand,
        MapPreviewIcon.Pyramid => PyramidRear,
        MapPreviewIcon.Water => Water,
        MapPreviewIcon.BridgeEastWest or MapPreviewIcon.BridgeNorthSouth => Deck,
        _ => BlockedGround,
    };

    internal static void Draw(CanvasItem canvas, Rect2 tile, MapPreviewIcon icon, TileVisual visual)
    {
        switch (icon)
        {
            case MapPreviewIcon.Forest:
            case MapPreviewIcon.SnowForest:
                SetTile(canvas, tile);
                canvas.DrawRect(new Rect2(.44f, .50f, .12f, .30f), Rail);
                canvas.DrawCircle(new(.36f, .49f), .17f, Leaves);
                canvas.DrawCircle(new(.64f, .49f), .17f, Leaves);
                canvas.DrawCircle(new(.50f, .36f), .19f, Canopy);
                if (icon == MapPreviewIcon.SnowForest)
                    canvas.DrawCircle(new(.50f, .29f), .125f, Snowcap);
                break;
            case MapPreviewIcon.Mountain:
            case MapPreviewIcon.SnowMountain:
                SetTile(canvas, tile);
                canvas.DrawColoredPolygon(Peak, Stone);
                canvas.DrawColoredPolygon(SecondPeak, Facet);
                if (icon == MapPreviewIcon.SnowMountain)
                {
                    canvas.DrawColoredPolygon(Cap, Snowcap);
                    canvas.DrawColoredPolygon(SecondCap, Snowcap);
                }
                break;
            case MapPreviewIcon.Rock:
                SetTile(canvas, tile);
                canvas.DrawColoredPolygon(Boulder, Stone);
                canvas.DrawColoredPolygon(BoulderFacet, Facet);
                break;
            case MapPreviewIcon.Pyramid:
                SetTile(canvas, tile);
                canvas.DrawColoredPolygon(PyramidNorthFace, PyramidRear);
                canvas.DrawColoredPolygon(PyramidEastFace, PyramidEast);
                canvas.DrawColoredPolygon(PyramidSouthFace, PyramidFront);
                canvas.DrawColoredPolygon(PyramidWestFace, PyramidWest);
                break;
            case MapPreviewIcon.BridgeEastWest:
            case MapPreviewIcon.BridgeNorthSouth:
                SetTile(canvas, tile);
                DrawBridge(canvas, icon == MapPreviewIcon.BridgeEastWest);
                break;
            case MapPreviewIcon.Bush:
            case MapPreviewIcon.BerryBush:
                SetTile(canvas, tile);
                canvas.DrawCircle(new(.32f, .59f), .16f, Leaves);
                canvas.DrawCircle(new(.68f, .59f), .16f, Leaves);
                canvas.DrawCircle(new(.50f, .51f), .20f, Canopy);
                if (icon == MapPreviewIcon.BerryBush)
                {
                    canvas.DrawCircle(new(.36f, .56f), .038f, Berry);
                    canvas.DrawCircle(new(.52f, .44f), .038f, Berry);
                    canvas.DrawCircle(new(.64f, .60f), .038f, Berry);
                }
                break;
            case MapPreviewIcon.Ruin:
                SetTile(canvas, tile);
                canvas.DrawColoredPolygon(BrokenWall, Stone);
                canvas.DrawRect(new Rect2(.19f, .61f, .35f, .045f), Facet);
                break;
            case MapPreviewIcon.House:
            case MapPreviewIcon.Town:
                Color roof = visual.Settlement.Object == SettlementObject.Thatched ? new("#D3A551") :
                    visual.Settlement.Roof == RoofPalette.Automatic ? Roof :
                    new(SettlementTerrain.RoofColors[(int)visual.Settlement.Roof]);
                DrawHouse(canvas, tile, new(.19f, .19f), .62f, roof);
                break;
        }
        if (SettlementTerrain.IsPaved(visual))
        {
            SetTile(canvas, tile);
            for (int row = 0; row < 3; row++)
                for (int column = 0; column < 3; column++)
                    canvas.DrawRect(new Rect2(.065f + column * .3f + (row % 2) * .055f,
                        .095f + row * .29f, .22f, .17f), (column + row) % 2 == 0 ? Stone : Facet);
        }
    }

    internal static void DrawStart(CanvasItem canvas, Rect2 tile)
    {
        SetTile(canvas, tile);
        canvas.DrawColoredPolygon(ShieldEdge, ShieldOutline);
        canvas.DrawColoredPolygon(ShieldFace, Shield);
        canvas.DrawColoredPolygon(ShieldMark, ShieldOutline);
    }

    private static void SetTile(CanvasItem canvas, Rect2 tile) => canvas.DrawSetTransform(tile.Position, 0, tile.Size);

    private static void DrawBridge(CanvasItem canvas, bool eastWest)
    {
        for (int plank = 1; plank <= 3; plank++)
        {
            float edge = plank * .25f - .018f;
            canvas.DrawRect(eastWest ? new Rect2(edge, 0, .036f, 1) : new Rect2(0, edge, 1, .036f), Plank);
        }
    }

    internal static void DrawRailing(CanvasItem canvas, Rect2 tile, BridgeEdge edge) =>
        canvas.DrawRect(BridgeArt.RailingBounds(tile, edge.Side, edge.Horizontal
            ? BridgeSettings.Defaults.HorizontalHeight : BridgeSettings.Defaults.VerticalWidth), Rail);

    private static void DrawHouse(CanvasItem canvas, Rect2 tile, Vector2 offset, float scale, Color roof)
    {
        canvas.DrawSetTransform(tile.Position + offset * tile.Size, 0, scale * tile.Size);
        canvas.DrawRect(new Rect2(.14f, .40f, .72f, .53f), Wall);
        canvas.DrawColoredPolygon(HouseRoof, roof);
        canvas.DrawRect(new Rect2(.42f, .64f, .17f, .29f), Door);
    }
}
