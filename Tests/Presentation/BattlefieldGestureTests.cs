using Godot;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class BattlefieldGestureTests
{
    [Fact]
    public void TapsEmitOnlyOnReleaseAndPanningCannotBecomeATapAgain()
    {
        var gesture = new BattlefieldGesture();
        var start = new Vector2(20, 30);
        Assert.True(gesture.Press(0, start, true, false));
        Assert.Null(gesture.Drag(0, start + Vector2.One, 10));
        Assert.Equal(start, gesture.Release(0, start, false, 10));

        gesture.Press(0, start, true, false);
        Assert.NotNull(gesture.Drag(0, start + new Vector2(40, 0), 10));
        Assert.NotNull(gesture.Drag(0, start, 10));
        Assert.Null(gesture.Release(0, start, false, 10));
    }

    [Fact]
    public void AChangingPinchPairReanchorsWithoutLeakingReleases()
    {
        var gesture = new BattlefieldGesture();
        gesture.Press(7, new(50, 50), true, false);
        gesture.Press(4, new(80, 50), true, false);
        var pinch = gesture.Drag(4, new(100, 60), 10)!.Value;
        Assert.Equal(new Vector2(65, 50), pinch.Previous);
        Assert.Equal(new Vector2(75, 55), pinch.Current);
        Assert.True(pinch.Ratio > 1);

        gesture.Press(2, new(10, 10), false, false);
        Assert.Null(gesture.Drag(7, new(45, 50), 10));
        Assert.Null(gesture.Release(4, new(100, 60), false, 10));
        Assert.Null(gesture.Release(2, new(10, 10), false, 10));
        Assert.Equal(new CameraGestureDelta(new(45, 50), new(48, 52), 1), gesture.Drag(7, new(48, 52), 10));
        Assert.Null(gesture.Release(7, new(48, 52), false, 10));
        Assert.False(gesture.Captured);
    }

    [Fact]
    public void SuppressionAndCancellationRequireAFreshSequence()
    {
        var gesture = new BattlefieldGesture();
        gesture.Press(0, Vector2.Zero, true, false);
        gesture.Suppress();
        gesture.Press(1, Vector2.One, true, true);
        Assert.Null(gesture.Release(0, Vector2.Zero, false, 10));
        Assert.Null(gesture.Release(1, Vector2.One, false, 10));
        gesture.Press(0, Vector2.Zero, true, false);
        Assert.Null(gesture.Release(0, Vector2.Zero, true, 10));
        Assert.False(gesture.Press(0, Vector2.Zero, false, false));
        Assert.False(gesture.Press(1, Vector2.One, true, false));
        Assert.Null(gesture.Release(1, Vector2.One, false, 10));
        gesture.Reset();
        Assert.Null(gesture.Release(0, Vector2.Zero, false, 10));
        gesture.Press(0, Vector2.Zero, true, false);
        Assert.Equal(Vector2.Zero, gesture.Release(0, Vector2.Zero, false, 10));
    }
}
