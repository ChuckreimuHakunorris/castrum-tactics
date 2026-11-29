using System.Collections.Generic;
using CastrumTactics.Domain;

namespace CastrumTactics.RenderingBenchmarks;

internal static class ForestReviewFixtures
{
    internal static readonly string[] Scenarios =
        ["forest-isolated", "forest-small", "forest-dense", "forest-disconnected", "forest-water", "forest-updates"];

    internal static (MainPhaseState State, BoardVisuals Visuals) Create(string scenario, bool additionalPiece = false)
    {
        string[] pattern = scenario switch
        {
            "forest-isolated" => ["F"],
            "forest-horizontal" => ["FF"],
            "forest-vertical" => ["F", "F"],
            "forest-diagonal" => ["F.", ".F"],
            "forest-line" => ["FFF"],
            "forest-l" => ["FF", "F."],
            "forest-small" => ["FF", "FF"],
            "forest-nine" => ["FFF", "FFF", "FFF"],
            "forest-rim" => ["FFF", "FF.", "F.."],
            "forest-dense" => ["FFFFF..", "FFFFFF.", ".FFFFF.", ".FFFFFF", "..FF..."],
            "forest-disconnected" => ["FF..F", "FF...", ".....", "F..FF", "...FF"],
            "forest-water" or "forest-updates" => [".rFFBg", "..FFFF", "~~~~~~", "~~~~~~", "..F..."],
            "forest-piece-overlap" => [".r..B..g.", "FF.FF.FF.", ".r..B..g."],
            _ => [],
        };
        const int width = 10, height = 8;
        var terrain = new TerrainType[height, width];
        var tiles = new Dictionary<BoardPosition, TileVisual>();
        var pieces = new List<(BoardPosition, CellState)>();
        if (additionalPiece) pieces.Add((new(1, 1), new(TerrainType.Playable, PieceType.Knight, PlayerId.PlayerOne, 3)));
        int left = scenario == "forest-rim" ? 0 : (width - (pattern.Length == 0 ? 0 : pattern[0].Length)) / 2;
        int top = scenario == "forest-rim" ? 0 : (height - pattern.Length) / 2;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) terrain[y, x] = TerrainType.Playable;
        for (int y = 0; y < pattern.Length; y++)
            for (int x = 0; x < pattern[y].Length; x++)
            {
                int boardX = left + x, boardY = top + y;
                var position = new BoardPosition(boardX, boardY);
                switch (pattern[y][x])
                {
                    case 'F':
                        terrain[boardY, boardX] = TerrainType.Inaccessible;
                        tiles.Add(position, new(TileVariant.Original, false, false, "forest", x % 2 == 0 ? "single" : "cluster"));
                        break;
                    case '~':
                        terrain[boardY, boardX] = TerrainType.Inaccessible;
                        tiles.Add(position, new(TileVariant.Original, false, false, "lake"));
                        break;
                    case 'r':
                        pieces.Add((position, new(TerrainType.Playable, PieceType.Knight, PlayerId.PlayerOne, 3)));
                        break;
                    case 'B':
                        pieces.Add((position, new(TerrainType.Playable, PieceType.Castle, PlayerId.PlayerTwo, 3)));
                        break;
                    case 'g':
                        pieces.Add((position, new(TerrainType.Playable, PieceType.Grave, null, 0)));
                        break;
                }
            }
        var state = RenderBenchmarkFixtures.Evaluate(terrain, pieces);
        return (state, BoardVisuals.Anonymous(state.Board, tiles));
    }
}
