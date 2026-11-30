#nullable enable

using System;
using System.Collections.Generic;
using CastrumTactics.Domain;

internal enum BridgeOrientation { EastWest, NorthSouth }
internal enum BridgeSide { North, East, South, West }

internal readonly record struct BridgeDeck(BoardPosition Position, BridgeOrientation Orientation);
internal readonly record struct BridgeEdge(BoardPosition Position, BridgeSide Side)
{
    internal bool Horizontal => Side is BridgeSide.North or BridgeSide.South;
}

internal sealed class BridgeLayout
{
    private static readonly BoardPosition[] Directions = [new(0, -1), new(1, 0), new(0, 1), new(-1, 0)];

    private BridgeLayout(List<BridgeDeck> decks, List<BridgeEdge> railings, List<BridgeEdge> internalEdges)
    {
        Decks = decks;
        Railings = railings;
        InternalEdges = internalEdges;
    }

    internal IReadOnlyList<BridgeDeck> Decks { get; }
    internal IReadOnlyList<BridgeEdge> Railings { get; }
    internal IReadOnlyList<BridgeEdge> InternalEdges { get; }

    internal static BridgeLayout? Resolve(int width, int height, Func<BoardPosition, TileVisual> at)
    {
        List<BridgeDeck>? decks = null;
        List<BridgeEdge> railings = [], internalEdges = [];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var position = new BoardPosition(x, y);
                if (OrientationOf(at(position)) is not { } orientation) continue;
                (decks ??= []).Add(new(position, orientation));
                for (int i = 0; i < Directions.Length; i++)
                {
                    var direction = Directions[i];
                    var neighbor = new BoardPosition(x + direction.X, y + direction.Y);
                    if ((uint)neighbor.X >= (uint)width || (uint)neighbor.Y >= (uint)height) continue;
                    var edge = new BridgeEdge(position, (BridgeSide)i);
                    string? terrain = at(neighbor).Terrain;
                    if (WaterLayout.IsRiverOrLake(terrain) && edge.Horizontal == (orientation == BridgeOrientation.EastWest))
                        railings.Add(edge);
                    // Record each shared bridge boundary once for the placement diagnostic.
                    if (terrain == "bridge" && edge.Side is BridgeSide.East or BridgeSide.South)
                        internalEdges.Add(edge);
                }
            }
        }
        return decks is null ? null : new BridgeLayout(decks, railings, internalEdges);
    }

    private static BridgeOrientation? OrientationOf(TileVisual visual) => (visual.Terrain, visual.ArtVariant) switch
    {
        ("bridge", "ew") => BridgeOrientation.EastWest,
        ("bridge", "ns") => BridgeOrientation.NorthSouth,
        _ => null,
    };
}
