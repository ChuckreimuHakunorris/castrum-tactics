using System;
using CastrumTactics.Domain;

internal static class WaterDepth
{
    internal const int Samples = 24;
    private const int Limit = Samples * 25;

    internal static byte[] Build(WaterLayout water, Func<WaterShape, int, int, bool> bankAt)
    {
        int width = water.Width * Samples, height = water.Height * Samples;
        var distance = new int[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var tile = water.At(new BoardPosition(x / Samples, y / Samples));
                if (tile is { } wet && !bankAt(wet.Shape, x % Samples, y % Samples)) distance[y * width + x] = Limit;
            }
        }

        // Two chamfer sweeps approximate Euclidean distance over the complete board mask.
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) Relax(x, y, -1);
        for (int y = height - 1; y >= 0; y--)
            for (int x = width - 1; x >= 0; x--) Relax(x, y, 1);

        var values = new byte[distance.Length];
        for (int i = 0; i < values.Length; i++) values[i] = (byte)(255 * distance[i] / Limit);
        return values;

        void Relax(int x, int y, int step)
        {
            int i = y * width + x;
            if (distance[i] == 0) return;
            int d = Math.Min(distance[i], Sample(x + step, y) + 10);
            d = Math.Min(d, Sample(x, y + step) + 10);
            d = Math.Min(d, Sample(x - 1, y + step) + 14);
            distance[i] = Math.Min(d, Sample(x + 1, y + step) + 14);
        }

        // The edge of the board is an open water boundary, not a source of shallow water.
        int Sample(int x, int y) => (uint)x < (uint)width && (uint)y < (uint)height ? distance[y * width + x] : Limit;
    }
}
