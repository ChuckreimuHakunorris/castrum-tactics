#nullable enable

using System.Collections.Generic;
using CastrumTactics.Domain;

namespace CastrumTactics.RenderingBenchmarks;

internal static class SnowReviewFixtures
{
    internal static readonly string[] SyntheticCases =
        ["snow-plain", "snow-field", "snow-dense", "snow-mixed", "snow-mountains", "snow-updates"];
    internal static readonly string[] WinterCases = ["snow-frostcrag", "snow-flintmoor"];

    internal static (MainPhaseState State, BoardVisuals Visuals) Create(string scenario, bool additionalPiece = false)
    {
        const int size = 12;
        string[] pattern = scenario switch
        {
            "snow-samples" => ["PPPPMMMM....", "PPPPMMMM....", "PPPPMMMM....", "PPPPMMMM....",
                "PMPMMPMP....", "MPMPPMPM....", "...eait.....", "...taie....."],
            "snow-damage" => ["............", "..rBg.......", "..21z.......", "..PMP......."],
            "snow-dense" => ["..F..FF.....", "............", "..F.FFFFFFF.", "..F.FFFFFFF.",
                "....FFFFFFF.", "....FFFFFF..", "....FFFFF..."],
            "snow-mixed" or "snow-updates" => ["............", "..r..B..g...", ".FF.FF.FF...",
                "............", "..r..B..g...", "..FFOOFF....", "..FFOOFF....", "......^....."],
            "snow-mountains" => ["............", ".^...^^.....", ".....^^.....", "....m^F.....",
                "......FF....", "......FF...."],
            "snow-reflections" => ["............", "..F..O......", "..~~~~......", "..~~~~......"],
            _ => [],
        };
        var terrain = new TerrainType[size, size];
        var visuals = new Dictionary<BoardPosition, TileVisual>();
        var cells = new List<(BoardPosition, CellState)>();
        char background = scenario switch { "snow-plain" => 'P', "snow-mounds" => 'M', _ => '.' };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var position = new BoardPosition(x, y);
                int row = y - 2;
                char mark = (uint)row < pattern.Length && x < pattern[row].Length ? pattern[row][x] : background;
                string kind = mark switch
                {
                    'F' => "snow-forest",
                    'O' => "forest",
                    '^' => "snow-mountain",
                    'm' => "mountain",
                    '~' => "lake",
                    _ => "snow",
                };
                terrain[y, x] = kind == "snow" ? TerrainType.Playable : TerrainType.Inaccessible;
                string? variant = mark switch { 'P' => "plain", 'M' => "mounds", _ => null };
                string? accent = mark switch { 'e' => "snow-pebbles", 'a' => "dry-grass", 'i' => "ice", 't' => "snow-branch", _ => null };
                visuals.Add(position, new(TileVariant.Original, false, false, kind,
                    variant ?? (kind is "snow-mountain" or "mountain" ? "plain" : null), accent, variant is not null));

                var piece = mark switch { 'r' => PieceType.Knight, 'B' => PieceType.Castle, 'g' => PieceType.Grave, _ => PieceType.None };
                if (additionalPiece && x == 10 && y == 10) piece = PieceType.Knight;
                bool damagedPiece = scenario == "snow-damage";
                int health = mark switch
                {
                    '2' => 2,
                    '1' => 1,
                    'z' => 0,
                    'r' when damagedPiece => 2,
                    'B' when damagedPiece => 1,
                    'g' when damagedPiece => 0,
                    _ => 3,
                };
                PlayerId? owner = piece switch { PieceType.Knight => PlayerId.PlayerOne, PieceType.Castle => PlayerId.PlayerTwo, _ => null };
                if (piece != PieceType.None || health < 3) cells.Add((position, new(TerrainType.Playable, piece, owner, health)));
            }
        var state = RenderBenchmarkFixtures.Evaluate(terrain, cells);
        return (state, BoardVisuals.Anonymous(state.Board, visuals));
    }
}
