#nullable enable

using System;
using System.Collections.Generic;
using CastrumTactics.Domain;

namespace CastrumTactics.RenderingBenchmarks;

internal sealed class SettlementReviewFixture
{
    internal static readonly string[] Cases =
        ["settlement-grass", "settlement-bush", "settlement-berries", "settlement-ruins",
         "settlement-houses", "settlement-paving", "settlement-village", "settlement-mixed"];

    internal BoardVisuals Visuals { get; }
    internal MapDefinition Map { get; }
    internal BoardPosition? DamagePosition { get; }
    private readonly MainPhaseState[] _states;

    private SettlementReviewFixture(string[] rows, bool palette)
    {
        int width = rows[0].Length;
        var terrain = new TerrainType[rows.Length, width];
        var authored = new Dictionary<BoardPosition, TileVisual>();
        var pieces = new List<(BoardPosition, CellState)>();
        var starts = new List<BoardPosition>();
        for (int y = 0; y < rows.Length; y++)
        {
            if (rows[y].Length != width) throw new ArgumentException("Settlement fixture has uneven rows.", nameof(rows));
            for (int x = 0; x < width; x++)
            {
                var position = new BoardPosition(x, y);
                char mark = rows[y][x];
                var (type, variant) = mark switch
                {
                    's' or 'i' => ("snow", "plain"),
                    'S' or 'I' => ("snow", "mounds"),
                    'd' or 'a' => ("sand", "plain"),
                    'D' or 'A' => ("sand", "dunes"),
                    'b' => ("bush", "plain"),
                    'B' => ("bush", "berries"),
                    'u' => ("ruin", "wall"),
                    'U' => ("ruin", "arch"),
                    'o' => ("ruin", "tower"),
                    'h' => ("house", "timber"),
                    'H' => ("house", "stone"),
                    't' => ("house", "thatched"),
                    'v' => ("town", "plain"),
                    'f' => ("forest", "cluster"),
                    'r' => ("rock", "plain"),
                    '~' => ("lake", "open"),
                    _ => ("grass", (string?)null),
                };
                bool paved = mark is 'p' or 'i' or 'I' or 'a' or 'A' or 'k' or 'c';
                bool playable = TerrainCatalog.Types[type].Playable;
                terrain[y, x] = playable ? TerrainType.Playable : TerrainType.Inaccessible;
                if (playable && (x == 0 || x == width - 1) && (y == 0 || y == rows.Length - 1))
                    starts.Add(position);
                if (paved && DamagePosition is null && mark is not ('k' or 'c')) DamagePosition = position;
                var roof = palette && mark is 'h' or 'H' ? RoofPalette.Terracotta + (x - 2) :
                    type == "house" && mark != 't' ? RoofPalette.Terracotta + (x + y) % 6 : RoofPalette.Automatic;
                if (mark != '.')
                    authored[position] = new(TileVariant.Original, false, false, type, variant,
                        paved ? SettlementTerrain.Paving : null, variant is not null, AuthoredRoof: roof);
                if (mark is 'k' or 'c')
                    pieces.Add((position, new(TerrainType.Playable, mark == 'k' ? PieceType.Knight : PieceType.Castle,
                        mark == 'k' ? PlayerId.PlayerOne : PlayerId.PlayerTwo, 3)));
            }
        }
        Map = new(width, rows.Length, terrain, starts);
        var healthy = RenderBenchmarkFixtures.Evaluate(terrain, pieces);
        Visuals = BoardVisuals.Anonymous(healthy.Board, authored);
        _states = [healthy, healthy, healthy, healthy];
        if (DamagePosition is { } damaged)
            for (int level = 1; level < 4; level++)
            {
                var changed = new List<(BoardPosition, CellState)>(pieces)
                {
                    (damaged, new(TerrainType.Playable, level == 3 ? PieceType.Grave : PieceType.None, null, 3 - level)),
                };
                _states[level] = RenderBenchmarkFixtures.Evaluate(terrain, changed);
            }
    }

    internal MainPhaseState State(int stage) => _states[stage];

    internal static SettlementReviewFixture Create(string scenario) => new(scenario switch
    {
        "settlement-grass" => Repeat("............", "............"),
        "settlement-bush" => Repeat(".b.b.b.b.b..", "..b.b.b.b.b."),
        "settlement-berries" => Repeat(".B.B.B.B.B..", "..B.B.B.B.B."),
        "settlement-ruins" => Repeat(".u.U.o.u.U..", "..o.u.U.o.u."),
        "settlement-houses" => Repeat(".h.H.t.h.H..", "..t.h.H.t.h."),
        "settlement-paving" => ["............", "..pppppppp..", "..pppppppp..", "..pp..pp....", ".ppp..ppppp.",
            "..pp........", ".pppppppppp.", "..pp........", "..pp........", "............"],
        "settlement-village" => ["............", ".bhpH.rf....", "..pppppt....", ".utpkp.....o", "...pcpH.....",
            "...pHpt..b..", "...p........", "...pppppp...", "....vU.B....", "............"],
        "settlement-mixed" => ["sssss~~~ss..", ".uBiIp~~s...", ".sippp~~D...", "..hppp~Dd...", ".dDaaH~ad...",
            "..aUAA~dt...", ".dAaa~~ad...", ".dAp~~~Dd...", ".Do~ddddd...", "............"],
        "settlement-palettes" => ["............", "..hhhhhh....", "............", "..HHHHHH....", "............",
            "..t.bB.rf...", "............", "..uUo.kc....", "............", "............"],
        _ => throw new ArgumentException("Unknown settlement fixture.", nameof(scenario)),
    }, scenario == "settlement-palettes");

    private static string[] Repeat(string first, string second) =>
        ["............", first, second, first, second, first, second, first, second, "............"];
}
