using Godot;

internal static class TurnAnimationControls
{
    internal static VBoxContainer Create(PresentationSettings settings)
    {
        var controls = new VBoxContainer { Name = "TurnAnimationControls" };
        controls.AddThemeConstantOverride("separation", 6);
        var enabled = new CheckButton { Name = "TurnAnimations", Text = "Turn animations" };
        controls.AddChild(enabled);
        var row = new HBoxContainer { Name = "SpeedRow" };
        controls.AddChild(row);
        row.AddChild(new Label { Text = "Animation speed", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        var value = new Label { Name = "SpeedValue" };
        row.AddChild(value);
        var speed = new HSlider
        {
            Name = "AnimationSpeed",
            AccessibilityName = "Turn animation speed",
            MinValue = TurnAnimationTiming.Minimum,
            MaxValue = TurnAnimationTiming.Maximum,
            Step = TurnAnimationTiming.Increment,
            CustomMinimumSize = new Vector2(0, 28)
        };
        controls.AddChild(speed);
        enabled.Toggled += animate => settings.Update(settings.Current with { PlayTurnResolutionAnimations = animate });
        speed.ValueChanged += multiplier => settings.Update(settings.Current with { TurnAnimationSpeed = multiplier });
        settings.Changed += Synchronize;
        controls.TreeExited += () => settings.Changed -= Synchronize;
        Synchronize(settings.Current);
        return controls;

        void Synchronize(PresentationPreferences preferences)
        {
            enabled.SetPressedNoSignal(preferences.PlayTurnResolutionAnimations);
            speed.SetValueNoSignal(preferences.TurnAnimationSpeed);
            speed.Editable = preferences.PlayTurnResolutionAnimations;
            speed.FocusMode = speed.Editable ? Control.FocusModeEnum.All : Control.FocusModeEnum.None;
            value.Text = TurnAnimationTiming.Label(preferences.TurnAnimationSpeed);
        }
    }

    internal static void Fit(VBoxContainer controls, Vector2 target)
    {
        controls.GetNode<CheckButton>("TurnAnimations").CustomMinimumSize = target;
        controls.GetNode<HSlider>("AnimationSpeed").CustomMinimumSize = target.Max(new Vector2(0, 28));
    }
}
