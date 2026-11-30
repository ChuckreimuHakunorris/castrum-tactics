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
    public void LowerRailingReflectsOnlyIntoOrdinaryWaterBelowItsDeck()
    {
        string[] rows = ["bbbbb", "rlb.."];
        var water = WaterLayout.Resolve(5, 2, position => new(TileVariant.Original, false, false,
            rows[position.Y][position.X] switch { 'r' => "river", 'l' => "lake", 'b' => "bridge", _ => null }))!;

        Assert.Equal(new BoardPosition(0, 1), WaterReflections.RailingTarget(water, new(new(0, 0), BridgeSide.South)));
        Assert.Equal(new BoardPosition(1, 1), WaterReflections.RailingTarget(water, new(new(1, 0), BridgeSide.South)));
        Assert.Null(WaterReflections.RailingTarget(water, new(new(2, 0), BridgeSide.South)));
        Assert.Null(WaterReflections.RailingTarget(water, new(new(3, 0), BridgeSide.South)));
        Assert.Null(WaterReflections.RailingTarget(water, new(new(2, 1), BridgeSide.South)));
        foreach (var side in new[] { BridgeSide.North, BridgeSide.West, BridgeSide.East })
            Assert.Null(WaterReflections.RailingTarget(water, new(new(0, 0), side)));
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
