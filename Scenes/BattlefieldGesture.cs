using System.Collections.Generic;
using Godot;

internal readonly record struct CameraGestureDelta(Vector2 Previous, Vector2 Current, float Ratio);

internal sealed class BattlefieldGesture
{
    private enum State { Idle, Tap, Pan, Pinch, Suppressed }
    private readonly Dictionary<int, Vector2> _touches = [];
    private State _state;
    private Vector2 _start;
    internal bool Captured { get; private set; }
    internal bool Navigation => _state is State.Pan or State.Pinch;

    internal bool Press(int id, Vector2 point, bool onBattlefield, bool blocked)
    {
        // An identifier reused without a release signals the end of the interrupted stream.
        if (_touches.ContainsKey(id)) Reset();
        _touches.Add(id, point);
        if (_touches.Count == 1)
        {
            _start = point;
            Captured = onBattlefield;
            _state = onBattlefield && !blocked ? State.Tap : State.Suppressed;
        }
        else if (Captured && _state != State.Suppressed)
        {
            _state = State.Pinch;
        }
        if (blocked) Suppress();
        return Captured;
    }

    internal CameraGestureDelta? Drag(int id, Vector2 point, float threshold)
    {
        if (!_touches.TryGetValue(id, out Vector2 previous)) return null;
        if (_state == State.Pinch)
        {
            // Choose a deterministic pair. Membership changes reanchor at the last positions.
            var (first, second) = Pair();
            var a = _touches[first];
            var b = _touches[second];
            _touches[id] = point;
            if (id != first && id != second) return null;
            var nextA = _touches[first];
            var nextB = _touches[second];
            float distance = a.DistanceTo(b);
            float nextDistance = nextA.DistanceTo(nextB);
            float ratio = distance < 2 || nextDistance < 2 ? 1 : nextDistance / distance;
            return new((a + b) * 0.5f, (nextA + nextB) * 0.5f, ratio);
        }

        _touches[id] = point;
        if (_state == State.Tap && _start.DistanceSquaredTo(point) > threshold * threshold)
        {
            _state = State.Pan;
            previous = _start;
        }
        return _state == State.Pan ? new(previous, point, 1) : null;
    }

    internal Vector2? Release(int id, Vector2 point, bool canceled, float threshold)
    {
        if (!_touches.Remove(id)) return null;
        bool tap = !canceled && _state == State.Tap && _start.DistanceSquaredTo(point) <= threshold * threshold;
        if (_touches.Count == 0) Reset();
        else if (canceled) Suppress();
        else if (_state == State.Pinch && _touches.Count == 1) _state = State.Pan;
        return tap ? point : null;
    }

    internal void Suppress()
    {
        if (_touches.Count > 0) _state = State.Suppressed;
    }

    internal void Reset()
    {
        _touches.Clear();
        _state = State.Idle;
        Captured = false;
    }

    private (int First, int Second) Pair()
    {
        int first = int.MaxValue, second = int.MaxValue;
        foreach (int id in _touches.Keys)
            if (id < first) (first, second) = (id, first);
            else if (id < second) second = id;
        return (first, second);
    }
}
