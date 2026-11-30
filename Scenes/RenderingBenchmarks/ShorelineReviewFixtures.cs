#nullable enable

using System;
using System.Collections.Generic;
using CastrumTactics.Domain;

namespace CastrumTactics.RenderingBenchmarks;

internal static class ShorelineReviewFixtures
{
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
                    'e' or 'n' => "bridge",
                    'F' => "snow-forest",
                    'M' => "snow-mountain",
                    's' => "snow",
                    'k' when scenario is "lake" or "snow-bridges" => "snow",
                    _ => "grass",
                };
                bool blocked = mark is '~' or 'F' or 'M';
                terrain[y, x] = blocked ? TerrainType.Inaccessible : TerrainType.Playable;
                string? variant = mark switch { 'e' => "ew", 'n' => "ns", 's' or 'g' => "plain", _ => null };
                var ground = mark == '~' && !overrideUsed ? authored : null;
                overrideUsed |= ground.HasValue;
                tiles.Add(position, new(TileVariant.Original, false, false, type, variant,
                    AuthoredVariant: variant is not null, ShorelineGround: ground));
                if (mark == 'k') cells.Add((position, new(TerrainType.Playable, PieceType.Knight, PlayerId.PlayerOne, 3)));
            }
        }
        var state = RenderBenchmarkFixtures.Evaluate(terrain, cells);
        return (state, BoardVisuals.Anonymous(state.Board, tiles));
    }
}
