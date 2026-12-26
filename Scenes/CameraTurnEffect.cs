using Godot;

internal sealed class CameraTurnEffect(BoardRenderer board, double baseDurationSeconds = CameraTurnEffect.DefaultDurationSeconds) : ITurnEffect
{
    internal const double DefaultDurationSeconds = 0.35;
    private readonly double _duration = System.Math.Clamp(baseDurationSeconds, 0.05, 2);
    private CameraPose _start;
    private CameraPose _target;
    private double _elapsed;

    public TurnEffectGroup Group => TurnEffectGroup.Camera;

    public bool Applies(TurnPresentationContext context) => board.CameraEnabled && board.CameraPosition.Zoom > 1;

    public bool Start(TurnPresentationContext context, bool animate)
    {
        long start = board.BenchmarkCameraReveal is null ? 0 : System.Diagnostics.Stopwatch.GetTimestamp();
        _start = board.CameraPosition;
        _target = board.CameraTarget(context);
        _elapsed = 0;
        board.BenchmarkCameraReveal?.Invoke(start, _target == _start ? "visible" : _target.Zoom == _start.Zoom ? "pan" : "zoom-out");
        if (_target == _start) return true;
        if (animate) return false;
        board.ApplyCamera(_target);
        return true;
    }

    public bool Advance(double seconds)
    {
        _elapsed += seconds;
        if (_elapsed >= _duration)
        {
            board.ApplyCamera(_target);
            return true;
        }
        float progress = (float)(_elapsed / _duration);
        float eased = progress * progress * (3 - 2 * progress);
        board.ApplyCamera(new CameraPose(Mathf.Lerp(_start.Zoom, _target.Zoom, eased), _start.Offset.Lerp(_target.Offset, eased)));
        return false;
    }

    public void Cancel() { }
}
