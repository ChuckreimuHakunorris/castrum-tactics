using Godot;

internal readonly record struct CameraPose(float Zoom, Vector2 Offset)
{
    internal static CameraPose Fit => new(1, Vector2.Zero);
    internal Vector2 Project(Vector2 point) => point * Zoom + Offset;
    internal Vector2 Unproject(Vector2 point) => (point - Offset) / Zoom;
    internal Rect2 Project(Rect2 area) => new(Project(area.Position), area.Size * Zoom);
}

internal readonly record struct BattlefieldCamera(Rect2 Board, Rect2 View)
{
    internal const float MaximumZoom = 3;
    private const float EdgeRoom = 5;
    private const float EventMargin = 6;
    internal bool Ready => Board.HasArea() && View.HasArea();

    internal CameraPose Move(CameraPose pose, Vector2 previous, Vector2 current, float ratio = 1)
    {
        float zoom = Mathf.Clamp(pose.Zoom * ratio, 1, MaximumZoom);
        return Clamp(new(zoom, current - pose.Unproject(previous) * zoom));
    }

    internal CameraPose Clamp(CameraPose pose)
    {
        float zoom = Mathf.Clamp(pose.Zoom, 1, MaximumZoom);
        if (zoom == 1 || !Ready) return CameraPose.Fit;
        var (min, max) = OffsetBounds(zoom);
        return new CameraPose(zoom, pose.Offset.Clamp(min, max));
    }

    internal CameraPose Reflow(BattlefieldCamera previous, CameraPose pose)
    {
        if (!previous.Ready || !Ready || pose.Zoom == 1) return CameraPose.Fit;
        Vector2 focus = (pose.Unproject(previous.View.GetCenter()) - previous.Board.Position) / previous.Board.Size;
        return Clamp(new(pose.Zoom, View.GetCenter() - (Board.Position + Board.Size * focus) * pose.Zoom));
    }

    internal CameraPose Reveal(CameraPose current, Rect2 events)
    {
        if (!Ready || current.Zoom == 1 || !events.HasArea()) return current;
        var preferred = View.Grow(-EventMargin);
        if (preferred.HasArea() && Contains(preferred, current.Project(events))) return current;
        if (events.Encloses(Board)) return CameraPose.Fit;
        if (TryReveal(current, events, preferred, out var target) ||
            TryReveal(current, events, View, out target)) return target;

        // Find the closest zoom that can contain the padded region, then clamp the desired translation.
        Vector2 fit = (preferred.HasArea() ? preferred.Size : View.Size) / events.Size;
        float zoom = Mathf.Min(current.Zoom, Mathf.Min(fit.X, fit.Y));
        if (zoom <= 1) return CameraPose.Fit;
        var centered = Move(current, View.GetCenter(), View.GetCenter(), zoom / current.Zoom);
        return TryReveal(centered, events, preferred, out target) || TryReveal(centered, events, View, out target)
            ? target : CameraPose.Fit;
    }

    private bool TryReveal(CameraPose pose, Rect2 events, Rect2 view, out CameraPose target)
    {
        var (min, max) = OffsetBounds(pose.Zoom);
        min = min.Max(view.Position - events.Position * pose.Zoom);
        max = max.Min(view.End - events.End * pose.Zoom);
        if (!view.HasArea() || min.X > max.X || min.Y > max.Y)
        {
            target = default;
            return false;
        }
        target = new CameraPose(pose.Zoom, pose.Offset.Clamp(min, max));
        return true;
    }

    private (Vector2 Min, Vector2 Max) OffsetBounds(float zoom)
    {
        // The extra room keeps outer grid edges and the frame reachable at the panning limits.
        var outer = Board.Grow(EdgeRoom);
        Vector2 center = View.GetCenter() - Board.GetCenter() * zoom;
        return ((View.End - outer.End * zoom).Min(center), (View.Position - outer.Position * zoom).Max(center));
    }

    private static bool Contains(Rect2 view, Rect2 events) => view.Encloses(events);
}
