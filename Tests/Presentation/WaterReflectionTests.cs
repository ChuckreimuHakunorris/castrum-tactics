using CastrumTactics.Domain;
using CastrumTactics.RenderingBenchmarks;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class WaterReflectionTests
{
    [Fact]
    public void OnlyAnInBoundsTileImmediatelySouthCanReceiveAReflection()
    {
        var water = WaterLayout.Resolve(3, 3, p => p == new BoardPosition(1, 1)
            ? new TileVisual(TileVariant.Original, false, false, "lake") : default)!;
        Assert.Equal(new BoardPosition(1, 1), WaterReflections.Target(water, new(1, 0)));
        Assert.Null(WaterReflections.Target(water, new(1, 2)));
        Assert.Null(WaterReflections.Target(water, new(0, 1)));
        Assert.Null(WaterReflections.Target(water, new(2, 1)));
        Assert.Null(WaterReflections.Target(water, new(0, 0)));
        Assert.Null(WaterReflections.Target(water, new(1, -1)));
        Assert.Null(WaterReflections.Target(water, new(1, int.MaxValue)));
    }

    [Fact]
    public void ReflectionBenchmarkCasesAreOptIn()
    {
        var options = RenderBenchmarkOptions.Parse("""
            {"cases":["water-dry","reflections-empty","reflections-mixed","reflections-wall","reflections-heavy","reflections-updates"],
             "reflections":false}
            """);
        Assert.False(options.Reflections);
        Assert.Equal(6, options.Cases!.Length);
        Assert.DoesNotContain("reflections-mixed", RenderBenchmarkOptions.Parse("{}").Cases!);
    }
}
