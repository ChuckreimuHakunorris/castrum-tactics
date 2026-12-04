using Godot;

internal readonly record struct CameraPose(float Zoom, Vector2 Offset)
{
    internal static CameraPose Fit => new(1, Vector2.Zero);
    internal Vector2 Project(Vector2 point) => point * Zoom + Offset;
    internal Vector2 Unproject(Vector2 point) => (point - Offset) / Zoom;
    internal Rect2 Project(Rect2 area) => new(Project(area.Position), area.Size * Zoom);
}

internal readonly record struct BattlefieldCamera(Rect2 Board, Rect2 Limits)
{
    internal const float MaximumZoom = 3;
    private const float EventMargin = 6;
    internal bool Ready => Board.HasArea() && Limits.HasArea();

    internal Rect2 WindowAt(float zoom)
    {
        if (!Ready || zoom == 1) return Board;
        Vector2 size = (Board.Size * zoom).Min(Limits.Size);
        Vector2 position = (Board.GetCenter() - size / 2)
            .Clamp(Limits.Position, (Limits.End - size).Max(Limits.Position));
        return new Rect2(position, size);
    }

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
        Vector2 focus = (pose.Unproject(previous.WindowAt(pose.Zoom).GetCenter()) - previous.Board.Position) / previous.Board.Size;
        return Clamp(new(pose.Zoom, WindowAt(pose.Zoom).GetCenter() - (Board.Position + Board.Size * focus) * pose.Zoom));
    }

    internal CameraPose Reveal(CameraPose current, Rect2 events)
    {
        if (!Ready || current.Zoom == 1 || !events.HasArea()) return current;
        var view = WindowAt(current.Zoom);
        var preferred = view.Grow(-EventMargin);
        if (preferred.HasArea() && Contains(preferred, current.Project(events))) return current;
        if (events.Encloses(Board)) return CameraPose.Fit;
        if (TryReveal(current, events, preferred, out var target) ||
            TryReveal(current, events, view, out target)) return target;

        // Find the closest zoom that can contain the padded region, then clamp the desired translation.
        Vector2 fit = (preferred.HasArea() ? preferred.Size : view.Size) / events.Size;
        float zoom = Mathf.Min(current.Zoom, Mathf.Min(fit.X, fit.Y));
        if (zoom <= 1) return CameraPose.Fit;
        var smallerView = WindowAt(zoom);
        var centered = new CameraPose(zoom, smallerView.GetCenter() - current.Unproject(view.GetCenter()) * zoom);
        return TryReveal(centered, events, smallerView.Grow(-EventMargin), out target) ||
            TryReveal(centered, events, smallerView, out target)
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
        // Stop at the board edges so panning keeps the full opening covered.
        var view = WindowAt(zoom);
        Vector2 center = view.GetCenter() - Board.GetCenter() * zoom;
        return ((view.End - Board.End * zoom).Min(center), (view.Position - Board.Position * zoom).Max(center));
    }

    private static bool Contains(Rect2 view, Rect2 events) => view.Encloses(events);
}
