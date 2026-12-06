using CastrumTactics.Domain;
using Godot;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class KnightIdleTests
{
    [Fact]
    public void DefaultsUseArtworkPixelAmplitudesAndIndependentMotionDurations()
    {
        var settings = KnightIdleSettings.Defaults;
        Assert.Equal(new Vector3(0.75f, 2.5f, 1.1f) / 128f, settings.Amplitudes);
        Assert.Equal(3.2f, settings.Breathing.Period);
        Assert.Equal(1.8f, settings.Plume.Period);
        Assert.Equal(2.5f, settings.Cape.Period);
        Assert.True(settings.PhaseVariation);
    }

    [Fact]
    public void ReducedMotionMasterToggleAndZeroMotionSelectTheStaticPath()
    {
        var settings = KnightIdleSettings.Defaults;
        Assert.True(settings.UsesAnimation(reduceMotion: false));
        Assert.False(settings.UsesAnimation(reduceMotion: true));
        Assert.False((settings with { Enabled = false }).UsesAnimation(reduceMotion: false));
        Assert.False((settings with { Intensity = 0 }).UsesAnimation(reduceMotion: false));

        var solo = settings with
        {
            Breathing = settings.Breathing with { Enabled = false },
            Plume = settings.Plume with { Enabled = false },
            Intensity = 2,
        };
        Assert.True(solo.UsesAnimation(reduceMotion: false));
        Assert.Equal(new Vector3(0, 0, 2.2f / 128f), solo.Amplitudes);
    }

    [Fact]
    public void PhaseIsStableAndVariesAcrossCellsAndFactions()
    {
        var position = new BoardPosition(4, 3);
        float phase = KnightIdleArt.Phase(position, PlayerId.PlayerOne);
        Assert.Equal(phase, KnightIdleArt.Phase(position, PlayerId.PlayerOne));
        Assert.NotEqual(phase, KnightIdleArt.Phase(position, PlayerId.PlayerTwo));
        Assert.NotEqual(phase, KnightIdleArt.Phase(new BoardPosition(5, 3), PlayerId.PlayerOne));
        var phases = new HashSet<float>();
        for (int y = 0; y < 12; y++)
            for (int x = 0; x < 12; x++)
            {
                float value = KnightIdleArt.Phase(new BoardPosition(x, y), PlayerId.PlayerOne);
                Assert.InRange(value, 0, 0.99999994f);
                phases.Add(value);
            }

        Assert.True(phases.Count > 130);
    }
}
