#nullable enable

using System;
using System.Collections.Generic;
using CastrumTactics.Domain;

namespace CastrumTactics.RenderingBenchmarks;

internal static class ShorelineReviewFixtures
{
    internal static readonly string[] DesertCases =
        ["desert-dry", "desert-accents", "desert-river", "desert-lake", "desert-oasis", "desert-junction", "desert-pyramids"];

    internal static (MainPhaseState State, BoardVisuals Visuals) Create(string scenario, ShorelineFamily? authored = null)
    {
        string[] rows = scenario switch
        {
            "straight" => ["ggg~ssss", "ggg~sFss", "ggg~ssss", "ggkessss", "ggg~sMss", "ggg~ssss"],
            "bend" => ["gg~sssss", "gg~sssss", "gk~~~sss", "gggs~sss", "ggss~sss", "ggss~sFs"],
            "lake" => ["gggksssss", "gg~~~~sss", "gg~~~~sMs", "gg~~~ssFs", "gggssssss", "ggggsssss"],
            "outer" => ["gggsssss", "gggssssF", "ggg~~sss", "ggg~~sss", "gggsssss", "gggsssss"],
            "inner" => ["gggsssss", "gg~~~~ss", "gg~~s~ss", "gg~ss~ss", "gg~~~~ss", "ggssssss"],
            "junction" => ["gggsssss", "ggg~ssss", "g~~~~sss", "gg~~~sss", "ggs~ssss", "gggsssss"],
            "snow-boundary" => ["ss~~~sss", "sF~~~sss", "ss~~~sss", "ss~~Msss", "sss~ssss", "ssssssss"],
            "mixed-bridge" => ["ggg~sFss", "gkgesMss", "ggg~ssss", "ggggssss", "gg~n~~ss", "gggsssss"],
            "snow-bridges" => ["sss~sFss", "sksesMss", "sss~ssss", "ssssssss", "ss~n~~ss", "ssssssss"],
            "desert-dry" => ["bbdbbdbdbb", "dbdbbdbbbd", "bdbdbdbbdb", "bdbbdbdbbd", "dbbbddbbdb", "bbdbbbdbdb", "dbbbdbbdbb", "bdbdbbdbbd"],
            "desert-accents" => ["aaaaaaaaaa", "a1234aaaaa", "aKCaadaaaa", "a1234aaaaa", "ahijaaaaaa", "aaaaaaaaaa", "aaaaaaaaaa", "aaaaaaaaaa"],
            "desert-river" => ["aaa||||aaa", "aaa||||aaa", "aaaEUVXaaa", "aaa||||aaa", "aaa||||aaa", "aaP||||aaa", "aaa||||aaa", "aaa||||aaa"],
            "desert-lake" => ["aaaaaaaaaa", "aa~~~~aaaa", "a~~~~~~aaa", "a~~~a~~Paa", "a~~~~~~aaa", "aa~~~~aaaa", "aaaaaaaaaa", "aaaaaaaaaa"],
            "desert-oasis" => ["aaaaaaaaaa", "aaggggaaaa", "aa~~~~gaaa", "ag~~~~gaaa", "aaa~~gaaaa", "aaaaaaaaaa", "aaaaaaaaaa", "aaaaaaaaaa"],
            "desert-junction" => ["sssssaaaaa", "sss~~aaaaa", "ss~~~~aaaa", "ss~~~~aPaa", "gg~~~aaaaa", "gFg~aaassa", "ggggaassss", "ggggaassss"],
            "desert-pyramids" => ["aaaaaaaaaa", "aaPaaPPaaa", "aaaaaaaaaa", "aKCPaaaaaa", "aa~~~Paaaa", "a~~~~~aaaa", "aa~~~aaaaa", "aaaaaaaaaa"],
            _ => throw new ArgumentException("Unknown shoreline fixture.", nameof(scenario)),
        };
        int width = rows[0].Length, height = rows.Length;
        var terrain = new TerrainType[height, width];
        var tiles = new Dictionary<BoardPosition, TileVisual>();
        var cells = new List<(BoardPosition, CellState)>();
        bool overrideUsed = false;
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var position = new BoardPosition(x, y);
                char mark = rows[y][x];
                string type = mark switch
                {
                    '~' => "lake",
                    '|' => "river",
                    'e' or 'n' or 'E' or 'U' or 'V' or 'X' => "bridge",
                    'F' => "snow-forest",
                    'M' => "snow-mountain",
                    'P' => "pyramid",
                    'a' or 'b' or 'd' or 'K' or 'C' or 'h' or 'i' or 'j' or '1' or '2' or '3' or '4' => "sand",
                    's' => "snow",
                    'k' when scenario is "lake" or "snow-bridges" => "snow",
                    _ => "grass",
                };
                bool blocked = mark is '~' or '|' or 'F' or 'M' or 'P';
                terrain[y, x] = blocked ? TerrainType.Inaccessible : TerrainType.Playable;
                string? variant = mark switch
                {
                    'e' or 'E' or 'U' or 'V' or 'X' => "ew",
                    'n' => "ns",
                    's' or 'g' or 'b' or 'P' => "plain",
                    'd' => "dunes",
                    _ => null,
                };
                string? prop = mark switch
                {
                    '1' or 'h' => "sandstone-pebbles",
                    '2' or 'i' => "dry-grass",
                    '3' or 'j' => "cacti",
                    '4' => "weathered-bones",
                    _ => null,
                };
                var ground = mark is '~' or '|' && !overrideUsed ? authored : null;
                overrideUsed |= ground.HasValue;
                tiles.Add(position, new(TileVariant.Original, false, false, type, variant, prop,
                    AuthoredVariant: variant is not null, ShorelineGround: ground));
                if (mark is 'k' or 'K') cells.Add((position, new(TerrainType.Playable, PieceType.Knight, PlayerId.PlayerOne, 3)));
                if (mark == 'C') cells.Add((position, new(TerrainType.Playable, PieceType.Castle, PlayerId.PlayerTwo, 3)));
                if (mark is 'U' or 'V' or 'h' or 'i')
                    cells.Add((position, new(TerrainType.Playable, PieceType.None, null, mark is 'U' or 'h' ? 2 : 1)));
                if (mark is 'X' or 'j') cells.Add((position, new(TerrainType.Playable, PieceType.Grave, null, 0)));
            }
        }
        var state = RenderBenchmarkFixtures.Evaluate(terrain, cells);
        return (state, BoardVisuals.Anonymous(state.Board, tiles));
    }
}
