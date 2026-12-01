using System.Collections.Generic;
using System.Text.Json;
using CastrumTactics.Domain;
using Godot;

namespace CastrumTactics.Presentation.Tests;

internal partial class MapPreviewFixture : Control
{
    private static readonly string[] TerrainSheet = ["gfmrq", "lwesn", "bvhtu", "Ggggp"];
    private static readonly string[] BridgeSheet =
    [
        "ggggggggggggggg",
        "rgrrrrrrrwrwwwr",
        "gegrrrrrrgrwwwr",
        "rrrgrrrrrrrgrwr",
        "geeggrrrrrrrrwr",
        "reegggrrrrrrrgr",
        "geeeegggggggggg",
        "rrrrrrggggggggg",
    ];

    private static readonly string[] RidgeAndWoods =
    [
        "fffgggmmmqqqggg",
        "ffffgggmmmqqqgg",
        "fffffgggmmqqqgg",
        "gffffffggmmmqgg",
        "ggffffggggmmggg",
        "gggffffggggmggs",
        "Ggggffffgfggsss",
        "gggggggfggggssG",
    ];

    private void Populate(int fixture)
    {
        string[] rows = fixture switch
        {
            1 => BridgeSheet,
            2 => RidgeAndWoods,
            _ => TerrainSheet,
        };
        int width = rows[0].Length, height = rows.Length;
        var terrain = new TerrainType[height, width];
        var tiles = new List<object>();
        var starts = new List<BoardPosition>();
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                char symbol = rows[y][x];
                var (type, variant) = symbol switch
                {
                    'f' => ("forest", "cluster"),
                    'm' => ("mountain", "ridge"),
                    'r' when fixture == 1 => ("river", "ns"),
                    'r' => ("rock", "cluster"),
                    'q' => ("snow-mountain", "ridge"),
                    'p' => ("pyramid", "plain"),
                    'l' => ("lake", "open"),
                    'e' => ("bridge", "ew"),
                    'w' => ("bridge", "ns"),
                    's' => ("sand", "plain"),
                    'n' => ("snow", "plain"),
                    'b' => ("bush", "plain"),
                    'v' => ("bush", "berries"),
                    'h' => ("house", "plain"),
                    't' => ("town", "plain"),
                    'u' => ("ruin", "plain"),
                    _ => ("grass", "plain"),
                };
                terrain[y, x] = type is "grass" or "bridge" or "snow" or "sand" ?
                    TerrainType.Playable : TerrainType.Inaccessible;
                if (symbol == 'G') starts.Add(new BoardPosition(x, y));
                tiles.Add(new { x, y, terrain = type, variant });
            }
        var map = new MapDefinition(width, height, terrain, starts);
        var visuals = BoardVisuals.LoadPreview(map, "schematic-fixture",
            JsonSerializer.Serialize(new { version = 2, width, height, tiles }), message => GD.PushWarning(message));
        var preview = new MapPreview { Name = "Board" };
        AddChild(preview);
        preview.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        preview.ShowMap(map, visuals);
    }
}
