#nullable enable

using System;
using System.Collections.Generic;
using CastrumTactics.Domain;

namespace CastrumTactics.RenderingBenchmarks;

internal sealed class TerrainOverflowReviewFixture
{
    internal static readonly string[] Cases =
        ["overflow-grass-control", "overflow-snow-control", "overflow-sand-control",
         "overflow-snow-grass", "overflow-grass-sand", "overflow-snow-sand", "overflow-mixed",
         "overflow-irregular", "overflow-checkerboard", "overflow-water", "overflow-damage"];

    private readonly string[] _rows;
    private readonly TerrainType[,] _terrain;
    internal BoardVisuals Visuals { get; }

    private TerrainOverflowReviewFixture(string[] rows)
    {
        _rows = rows;
        int width = rows[0].Length;
        _terrain = new TerrainType[rows.Length, width];
        var tiles = new Dictionary<BoardPosition, TileVisual>();
        var grass = TerrainCatalog.VariationPool("grass", TerrainCatalog.DefaultPoolVersion)!;
        for (int y = 0; y < rows.Length; y++)
            for (int x = 0; x < width; x++)
            {
                var position = new BoardPosition(x, y);
                char mark = rows[y][x];
                string type = mark switch
                {
                    's' or 'S' or 'A' => "snow",
                    'a' or 'D' or 'x' => "sand",
                    'f' => "forest",
                    'F' => "snow-forest",
                    'R' => "rock",
                    'b' => "bush",
                    'H' => "house",
                    'q' => "ruin",
                    't' => "town",
                    'm' => "mountain",
                    'M' => "snow-mountain",
                    'p' => "pyramid",
                    '~' => "lake",
                    '|' => "river",
                    '=' => "bridge",
                    _ => "grass",
                };
                _terrain[y, x] = TerrainOverflowLayout.FamilyOf(type) == OverflowFamily.None && type != "bridge" ||
                    mark is 'f' or 'F' or 'R' or 'b' or 'H' or 'q' or 't'
                    ? TerrainType.Inaccessible : TerrainType.Playable;
                string? variant = mark switch
                {
                    '=' => "ew",
                    'R' or 'q' or 'b' or 'H' or 't' or 'p' or 'm' or 'M' or 's' => "plain",
                    'F' or 'f' => "cluster",
                    'D' => "dunes",
                    'S' => "mounds",
                    _ => null,
                };
                var appearance = mark is >= '1' and <= '4' ? grass.Select(0, position, $"grass_base_0{mark}",
                    suppressAutomaticAccent: true) : (TerrainAppearance?)null;
                string? prop = mark switch { 'x' => "cacti", '*' => "flowers", _ => null };
                tiles.Add(position, new(TileVariant.Original, false, false, type, variant, prop,
                    AuthoredVariant: variant is not null, Appearance: appearance));
            }
        Visuals = BoardVisuals.Anonymous(State(0).Board, tiles);
    }

    internal static TerrainOverflowReviewFixture Create(string scenario)
    {
        string[] rows = scenario switch
        {
            "overflow-grass-control" => Uniform('g'),
            "overflow-snow-control" => Uniform('s'),
            "overflow-sand-control" => Uniform('a'),
            "overflow-snow-grass" => ["ssssSSssssSS", "ssssSSssssSS", "123412341234", "gggggggggggg",
                "gssssgsssggg", "gsggsgsgsggg", "gssssgsssggg", "ggggsggggggg", "gsgsggsssggg", "gggggggggggg"],
            "overflow-grass-sand" => ["112233441234", "112233441234", "aDDaaDDaaDDa", "aaaaaaaaaaaa",
                "a1234a123aaa", "a1aa4a1a3aaa", "a1234a123aaa", "aaaa4aaaaaaa", "a1a3aa123aaa", "aaaaaaaaaaaa"],
            "overflow-snow-sand" => ["ssssSSssssSS", "ssssSSssssSS", "aDDaaDDaaDDa", "aaaaaaaaaaaa",
                "aSSSsaSSsaaa", "aSaasasassaa", "aSSSsaSSsaaa", "aaaasaaaaaaa", "aSaSaaSSsaaa", "aaaaaaaaaaaa"],
            "overflow-mixed" => ["ssssssSSssss", "sssssSSsssss", "ggggssSssaaa", "gggg1sSaaaaa",
                "ggggg1aaaaaa", "ggg11aaaaaaa", "gg113aaaaaaa", "ggg1aaaasaaa", "ggaaasaasaaa", "gaaaaassaaaa"],
            "overflow-irregular" => ["ggsaaggsasgg", "gsasggaggsaa", "asggasaasgsg", "saggssggaaas",
                "aggsasgagsga", "gsgasaagsags", "agagssaaggas", "ssaaaggassga", "gasssaaggass", "aaagssggaaga"],
            "overflow-checkerboard" => ["sgsgsgsgsgsg", "gsasgsasgsas", "sgsgsgsgsgsg", "gsasgsasgsas",
                "sgsgsgsgsgsg", "gsasgsasgsas", "sgsgsgsgsgsg", "gsasgsasgsas", "sgsgsgsgsgsg", "gsasgsasgsas"],
            "overflow-corners" => ["aaaaaaaaaaaa", "aagsaaasssaa", "aasaasasasaa", "aaaaaaasssaa", "aaaaaaaaaaaa",
                "aaaassssaaaa", "aaaasaasaaaa", "aaaassssaaaa", "aagsaaaasgaa", "aaaaaggaaaaa"],
            "overflow-water" => ["sssssss||||s", "gggssss||||g", "ggggsss||||g", "aaggggs====a",
                "aaggggp||||a", "aa~~~ga||||a", "aa~~~~a||||s", "sa~~~sa||||s", "saaaaaa||||s", "sssaaaa||||a"],
            "overflow-damage" => ["ssssssssssss", "sssAsSSsssss", "gkfRgFggbbgg", "g*ggcggggggg",
                "ggggccggmmgg", "gHgtgqggMggg", "axaaaaaaaaaa", "aazaaaapaaaa", "aasaasaaaaaa", "aaaaaaaaaaaa"],
            _ => throw new ArgumentException("Unknown terrain overflow fixture.", nameof(scenario)),
        };
        return new(rows);

        static string[] Uniform(char family)
        {
            var rows = new string[10];
            Array.Fill(rows, new string(family, 12));
            return rows;
        }
    }

    internal MainPhaseState State(int stage)
    {
        var pieces = new List<(BoardPosition, CellState)>();
        for (int y = 0; y < _rows.Length; y++)
            for (int x = 0; x < _rows[y].Length; x++)
            {
                char mark = _rows[y][x];
                var position = new BoardPosition(x, y);
                if (mark is 'k' or 'c')
                    pieces.Add((position, new(TerrainType.Playable, mark == 'k' ? PieceType.Knight : PieceType.Castle,
                        mark == 'k' ? PlayerId.PlayerOne : PlayerId.PlayerTwo, 3)));
                if (mark == 'z')
                    pieces.Add((position, new(TerrainType.Playable, PieceType.Grave, null, 2)));
                if (stage > 0 && (mark == 'A' || (x, y) is (4, 2) or (5, 3)))
                {
                    int health = mark == 'A' ? 3 - stage : (x, y) == (4, 2) ? 2 : 1;
                    pieces.Add((position, new(TerrainType.Playable, health == 0 ? PieceType.Grave : PieceType.None, null, health)));
                }
            }
        return RenderBenchmarkFixtures.Evaluate(_terrain, pieces);
    }
}
