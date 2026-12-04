#nullable enable

using System;
using CastrumTactics.Domain;
using Godot;

public partial class BoardRenderer
{
    private const float TapSlop = 10;
    private Control? _battlefieldClip;
    private Node2D? _battlefieldContent;
    private BattlefieldGesture? _gesture;
    private BattlefieldCamera _camera;
    private Rect2 _cameraWindow;
    private CameraPose _cameraPose = CameraPose.Fit;
    private bool _cameraReview;
    private bool _navigationSuspended;
    private bool _emulatedMouseCaptured;

    internal bool CameraEnabled => _battlefieldContent is not null;
    internal bool PresentationBlocked { get; private set; }
    internal CameraPose CameraPosition => _cameraPose;
    internal event Action? CameraChanged;
    internal event Action? CameraReflowed;
    internal Action<long>? BenchmarkCameraUpdate { get; set; }
    internal Action<long, string>? BenchmarkCameraReveal { get; set; }

    private CanvasItem BattlefieldContent => (CanvasItem?)_battlefieldContent ?? this;

    internal void EnableCameraReview() => _cameraReview = OS.IsDebugBuild();

    private void InitializeBattlefieldCamera()
    {
        if (!OS.HasFeature("android") && !_cameraReview) return;
        _gesture = new BattlefieldGesture();
        _battlefieldClip = new Control { Name = "BattlefieldClip", ClipContents = true, MouseFilter = MouseFilterEnum.Ignore };
        _battlefieldContent = new Node2D { Name = "BattlefieldContent" };
        _battlefieldContent.Draw += DrawZoomedBattlefield;
        AddChild(_battlefieldClip);
        _battlefieldClip.AddChild(_battlefieldContent);
        SetProcessInput(true);
    }

    private void RedrawTerrain() => BattlefieldContent.QueueRedraw();

    private void RefreshBattlefieldCamera()
    {
        if (!CameraEnabled || _board is not { } board) return;
        // The board control is inside the safe area. Reserve space for the frame and banner.
        var limits = new Rect2(new Vector2(FrameReserve, BannerReserve + FrameReserve),
            (Size - new Vector2(2 * FrameReserve, BannerReserve + 2 * FrameReserve)).Max(Vector2.Zero));
        var next = new BattlefieldCamera(GetGeometry(board).Bounds, limits);
        if (next == _camera) return;
        _gesture?.Suppress();
        var pose = next.Reflow(_camera, _cameraPose);
        _camera = next;
        ApplyCamera(pose, force: true);
        CameraReflowed?.Invoke();
    }

    internal void SetNavigationSuspended(bool suspended)
    {
        _navigationSuspended = suspended;
        ResetGesture();
    }

    internal void ResetGesture()
    {
        _gesture?.Reset();
        _emulatedMouseCaptured = false;
    }

    internal void ReturnToFit()
    {
        _gesture?.Suppress();
        ApplyCamera(CameraPose.Fit);
    }

    internal void SetPresentationBlocked(bool blocked)
    {
        if (PresentationBlocked == blocked) return;
        PresentationBlocked = blocked;
        _gesture?.Suppress();
        if (_legalOverlay is { } legal) legal.Visible = !blocked;
        if (_selectionOverlay is { } selection) selection.Visible = !blocked;
        UpdateLastMovePulse();
    }

    internal CameraPose CameraTarget(TurnPresentationContext context)
    {
        if (!CameraEnabled || _cameraPose.Zoom == 1 || _board is not { } board) return _cameraPose;
        var geometry = GetGeometry(board);
        var events = geometry.GetCellRect(context.Turn.PlayerOne);
        foreach (var position in context.EventPositions()) events = events.Merge(geometry.GetCellRect(position));
        return _camera.Reveal(_cameraPose, events);
    }

    internal void ApplyCamera(CameraPose pose, bool force = false)
    {
        if (_battlefieldContent is not { } content || _battlefieldClip is not { } clip) return;
        long start = BenchmarkCameraUpdate is null ? 0 : System.Diagnostics.Stopwatch.GetTimestamp();
        pose = _camera.Clamp(pose);
        if (!force && pose == _cameraPose) return;
        _cameraPose = pose;
        var window = _camera.WindowAt(pose.Zoom);
        if (force || window != _cameraWindow)
        {
            _cameraWindow = window;
            clip.Position = window.Position;
            clip.Size = window.Size;
            _scoreBanner?.AlignWith(window, BannerReserve);
            QueueRedraw();
        }
        content.Transform = new Transform2D(0, Vector2.One * pose.Zoom, 0, pose.Offset - window.Position);
        CameraChanged?.Invoke();
        BenchmarkCameraUpdate?.Invoke(start);
    }

    /// <summary>Routes Android battlefield gestures before GUI handling, including touches released outside the board.</summary>
    /// <param name="inputEvent">The original viewport input event.</param>
    public override void _Input(InputEvent inputEvent)
    {
        if (_gesture is not { } gesture || !IsVisibleInTree() || _navigationSuspended || !_camera.Ready) return;
        if (inputEvent is InputEventMouse mouse && mouse.Device == InputEvent.DeviceIdEmulation)
        {
            if (mouse is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
            {
                if (button.Pressed) _emulatedMouseCaptured = gesture.Captured ||
                    _cameraWindow.HasPoint(MakeCanvasPositionLocal(button.Position));
                if (_emulatedMouseCaptured) GetViewport().SetInputAsHandled();
                if (!button.Pressed) _emulatedMouseCaptured = false;
            }
            else if (_emulatedMouseCaptured) GetViewport().SetInputAsHandled();
            return;
        }

        if (inputEvent.Device == InputEvent.DeviceIdEmulation) return;
        if (inputEvent is InputEventScreenTouch touch)
        {
            Vector2 point = MakeCanvasPositionLocal(touch.Position);
            if (touch.Pressed && !touch.Canceled)
            {
                if (gesture.Press(touch.Index, point, _cameraWindow.HasPoint(point), PresentationBlocked))
                    GetViewport().SetInputAsHandled();
                return;
            }
            if (gesture.Captured) GetViewport().SetInputAsHandled();
            if (gesture.Release(touch.Index, point, touch.Canceled, TapSlop) is { } tap &&
                _cameraWindow.HasPoint(tap) && _board is { } board)
                SelectAt(board, _cameraPose.Unproject(tap));
            return;
        }
        if (inputEvent is InputEventScreenDrag drag && gesture.Captured)
        {
            GetViewport().SetInputAsHandled();
            if (!PresentationBlocked && gesture.Drag(drag.Index, MakeCanvasPositionLocal(drag.Position), TapSlop) is { } movement)
                ApplyCamera(_camera.Move(_cameraPose, movement.Previous, movement.Current, movement.Ratio));
        }
    }

    // The test harness calls these only in a desktop debug scene explicitly configured for camera review.
    private Vector2 GetCameraReviewPoint(int x, int y) => _board is { } board
        ? GetGlobalTransformWithCanvas() * _cameraPose.Project(GetGeometry(board).GetCellRect(new(x, y)).GetCenter()) : Vector2.Zero;
    private float GetCameraReviewZoom() => _cameraPose.Zoom;
    private Rect2 GetCameraReviewView() => GetGlobalTransformWithCanvas() * _cameraWindow;
    private void FocusCameraForReview(float zoom, int x, int y)
    {
        if (_cameraReview && _board is { } board) FocusCamera(zoom, GetGeometry(board).GetCellRect(new(x, y)).GetCenter());
    }

    internal void FocusCamera(float zoom, Vector2 fittedPoint) =>
        ApplyCamera(new(zoom, _camera.WindowAt(zoom).GetCenter() - fittedPoint * zoom));

    internal void DriveCameraBenchmark(string motion, double elapsed, float zoom)
    {
        if (!_camera.Ready) return;
        float phase = (float)elapsed;
        var focus = _camera.Board.Position + _camera.Board.Size * new Vector2(
            .5f + .38f * Mathf.Sin(phase), .5f + .34f * Mathf.Cos(phase * .8f));
        FocusCamera(motion == "pinch" ? 2 + Mathf.Sin(phase * 1.4f) : zoom, focus);
    }
}
