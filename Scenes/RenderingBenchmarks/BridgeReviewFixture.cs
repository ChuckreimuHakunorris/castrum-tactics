#nullable enable

using System;
using System.Collections.Generic;
using CastrumTactics.Domain;

namespace CastrumTactics.RenderingBenchmarks;

internal sealed class BridgeReviewFixture
{
    internal static readonly string[] Cases =
        ["bridge-ew", "bridge-ns", "bridge-wide", "bridge-irregular", "bridge-damage", "bridge-updates"];

    private readonly TerrainType[,] _terrain;
    private readonly bool _damageRow;
    private readonly BoardPosition _destructionSample;
    internal BoardVisuals Visuals { get; }

    private BridgeReviewFixture(string[] rows, string environment, bool damageRow)
    {
        _damageRow = damageRow;
        _terrain = new TerrainType[rows.Length, rows[0].Length];
        var visuals = new Dictionary<BoardPosition, TileVisual>();
        for (int y = 0; y < rows.Length; y++)
        {
            for (int x = 0; x < rows[0].Length; x++)
            {
                char mark = rows[y][x];
                bool snow = environment == "snow" || (environment == "mixed" && x >= rows[0].Length / 2);
                string terrain = mark switch
                {
                    '~' => "river",
                    'e' or 'n' => "bridge",
                    'f' => snow ? "snow-forest" : "forest",
                    'm' => snow ? "snow-mountain" : "mountain",
                    _ => snow ? "snow" : "grass",
                };
                string? variant = mark switch { 'e' => "ew", 'n' => "ns", _ => null };
                _terrain[y, x] = mark is '~' or 'm' or 'f' ? TerrainType.Inaccessible : TerrainType.Playable;
                visuals.Add(new(x, y), new(TileVariant.Original, false, false, terrain, variant));
            }
        }
        Visuals = BoardVisuals.Anonymous(RenderBenchmarkFixtures.Evaluate(_terrain, []).Board, visuals);
        if (Visuals.Bridges is not { Decks: var decks }) return;
        var first = decks[0].Position;
        var last = decks[^1].Position;
        var center = new BoardPosition((first.X + last.X) / 2, (first.Y + last.Y) / 2);
        _destructionSample = Visuals.At(center).Terrain == "bridge" ? center : decks[decks.Count / 2].Position;
    }

    internal static BridgeReviewFixture Create(string shape, int width, int length, string environment, bool waterReference = false)
    {
        string[] rows = shape switch
        {
            "ew" => Rectangle(width, length, false),
            "ns" => Rectangle(width, length, true),
            "irregular" => [
                "ggg~gggggg", "ggee~~nggg", "g~eee~nggg", "m~ee~~n~gg",
                "g~e~~eee~g", "ggf~~~~~~g", "gnn~~~gggg", "g~~ggggggg",
            ],
            "damage" => [
                "g~~~~~~~~g", "ge~e~e~egg", "g~~~~~~~~g", "~g~g~g~g~g",
                "~n~n~n~n~g", "~g~g~g~g~g", "gggggggggg", "gggggggggg",
            ],
            "lake" => [
                "gggggggggg", "g~~~~~~~~g", "g~~~~~~~~g", "g~~~~~~~~g", "g~~eeen~~g",
                "g~~eeen~~g", "g~~eeen~~g", "g~~~~~~~~g", "g~~~~~~~~g", "gggggggggg",
            ],
            _ => throw new ArgumentException("Unknown bridge fixture.", nameof(shape)),
        };
        if (waterReference)
            for (int y = 0; y < rows.Length; y++) rows[y] = rows[y].Replace('e', '~').Replace('n', '~');
        return new(rows, environment, shape == "damage" && !waterReference);
    }

    internal MainPhaseState State(int stage)
    {
        var cells = new List<(BoardPosition, CellState)>();
        if (Visuals.Bridges is not { Decks: var decks }) return RenderBenchmarkFixtures.Evaluate(_terrain, cells);
        for (int i = 0; i < decks.Count; i++)
        {
            var position = decks[i].Position;
            int damage = stage == 0 ? 0 : _damageRow ? (i + stage - 1) % 4 : (i + stage + 1) % 4;
            if (!_damageRow && stage > 0)
            {
                if (i == 0) damage = 0;
                if (position == _destructionSample) damage = 3;
            }
            PieceType piece = damage == 3 ? PieceType.Grave : (i % 4) switch
            {
                0 => PieceType.Knight,
                1 => PieceType.Castle,
                2 when _damageRow && stage > 0 => PieceType.Grave,
                _ => PieceType.None,
            };
            PlayerId? owner = piece switch { PieceType.Knight => PlayerId.PlayerOne, PieceType.Castle => PlayerId.PlayerTwo, _ => null };
            cells.Add((position, new(TerrainType.Playable, piece, owner, 3 - damage)));
        }
        if (_damageRow) cells.Add((new(0, 6), new(TerrainType.Playable, PieceType.Grave, null, 0)));
        return RenderBenchmarkFixtures.Evaluate(_terrain, cells);
    }

    private static string[] Rectangle(int width, int length, bool transpose)
    {
        var rows = new string[8];
        for (int y = 0; y < rows.Length; y++)
        {
            var line = new char[8];
            for (int x = 0; x < line.Length; x++)
            {
                int along = transpose ? y : x, across = transpose ? x : y;
                bool inChannel = along >= 2 && along < 2 + length;
                line[x] = !inChannel ? 'g' : across >= 2 && across < 2 + width
                    ? transpose ? 'n' : 'e' : '~';
            }
            rows[y] = new string(line);
        }
        return rows;
    }
}
