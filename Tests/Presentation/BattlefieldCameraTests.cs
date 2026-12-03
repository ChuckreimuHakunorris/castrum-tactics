using Godot;
using Xunit;

namespace CastrumTactics.Presentation.Tests;

public sealed class BattlefieldCameraTests
{
    private static readonly BattlefieldCamera Wide = new(new Rect2(10, 55, 300, 150), new Rect2(0, 40, 320, 180));

    [Fact]
    public void PinchAnchorsTheBoardPointAndClampsZoomWithoutRetainingOvershoot()
    {
        var old = new Vector2(150, 128);
        var moved = new Vector2(157, 125);
        var pose = Wide.Move(CameraPose.Fit, old, moved, 2);
        Assert.Equal(2, pose.Zoom);
        Assert.Equal(moved, pose.Project(old));
        Assert.Equal(old, pose.Unproject(moved));
        var maximum = Wide.Move(pose, moved, moved, 4);
        Assert.Equal(3, maximum.Zoom);
        Assert.Equal(2.7f, Wide.Move(maximum, moved, moved, .9f).Zoom, 4);
        Assert.Equal(CameraPose.Fit, Wide.Move(pose, old, moved, .01f));
    }

    [Fact]
    public void EachAxisCentersOrAllowsBothEdgesToBeReached()
    {
        var shallow = new BattlefieldCamera(new Rect2(10, 110, 300, 40), Wide.View);
        var first = shallow.Clamp(new(2, new Vector2(900, 900)));
        var last = shallow.Clamp(new(2, new Vector2(-900, -900)));
        Assert.Equal(shallow.View.GetCenter().Y, first.Project(shallow.Board.GetCenter()).Y);
        Assert.Equal(first.Offset.Y, last.Offset.Y);
        Assert.True(shallow.View.HasPoint(first.Project(shallow.Board.Position)));
        Assert.True(shallow.View.HasPoint(last.Project(shallow.Board.End)));
    }

    [Fact]
    public void RotationRetainsBoardRelativeFocusAndZoom()
    {
        var tall = new BattlefieldCamera(new Rect2(10, 92, 170, 85), new Rect2(0, 40, 190, 189));
        var focus = Wide.Board.Position + Wide.Board.Size * new Vector2(.53f, .52f);
        var old = Wide.Clamp(new(3, Wide.View.GetCenter() - 3 * focus));
        var after = tall.Reflow(Wide, old);
        var relative = (after.Unproject(tall.View.GetCenter()) - tall.Board.Position) / tall.Board.Size;
        Assert.Equal(3, after.Zoom);
        Assert.Equal(.53f, relative.X, 4);
        Assert.Equal(.52f, relative.Y, 4);
        Assert.Equal(CameraPose.Fit, tall.Reflow(Wide, CameraPose.Fit));
    }

    [Fact]
    public void RevealPansForClippedCellsAndZoomsOutForDistributedEvents()
    {
        var center = Wide.View.GetCenter();
        var pose = Wide.Move(CameraPose.Fit, center, center, 3);
        var visible = new Rect2(150, 120, 10, 10);
        Assert.Equal(pose, Wide.Reveal(pose, visible));

        var edge = new Rect2(208, 120, 12, 12);
        Assert.False(Wide.View.Encloses(pose.Project(edge)));
        var pan = Wide.Reveal(pose, edge);
        Assert.Equal(pose.Zoom, pan.Zoom);
        Assert.True(Wide.View.Encloses(pan.Project(edge)));

        var spread = new Rect2(20, 70, 260, 100);
        var zoom = Wide.Reveal(pose, spread);
        Assert.InRange(zoom.Zoom, 1, 2.99f);
        Assert.True(Wide.View.Encloses(zoom.Project(spread)));
        Assert.Equal(CameraPose.Fit, Wide.Reveal(pose, Wide.Board));
    }
}
