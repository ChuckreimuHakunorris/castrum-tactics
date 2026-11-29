#nullable enable

using System;
using System.Collections.Generic;
using Godot;

internal static class WaterTuningPanel
{
    internal static Window Create(Control owner, Shader shader, Action<IReadOnlyDictionary<string, Variant>> apply)
    {
        const int width = 345;
        Vector2 viewport = owner.GetViewportRect().Size;
        var window = new Window
        {
            Name = "WaterTuning",
            Title = "Water tuning",
            Visible = false,
            Transient = true,
            Size = new Vector2I(width, Mathf.Clamp((int)viewport.Y - 52, 170, 490)),
            Position = new Vector2I(Math.Max(0, (int)viewport.X - width - 10), 36),
        };
        owner.AddChild(window);
        window.CloseRequested += window.Hide;

        var panel = new PanelContainer { Theme = owner.Theme };
        window.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var column = new VBoxContainer();
        panel.AddChild(column);
        var scroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        column.AddChild(scroll);
        var fields = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(fields);

        var values = new Dictionary<string, Variant>();
        var defaults = new Dictionary<string, Variant>();
        var resets = new List<Action>();
        AddColor("shallow_color", "Shallow color");
        AddColor("deep_color", "Deep color");
        AddNumber("min_opacity", "Shallow opacity", 0, 1, 0.01);
        AddNumber("max_opacity", "Deep opacity", 0, 1, 0.01);
        AddNumber("depth_falloff", "Depth falloff", 0, 8, 0.05);
        AddNumber("ripple_scale", "Ripple frequency", 0.5, 20, 0.1);
        AddNumber("ripple_amplitude", "Ripple strength", 0, 0.15, 0.001);
        AddNumber("ripple_speed", "Ripple speed", 0, 4, 0.01);
        AddNumber("reflection_intensity", "Highlights", 0, 0.2, 0.001);
        AddNumber("lapping_amplitude", "Lapping strength", 0, 0.1, 0.001);
        AddNumber("lapping_speed", "Lapping speed", 0, 4, 0.01);
        AddNumber("wet_bank_width", "Wet-bank width", 0.12, 0.32, 0.01);
        AddNumber("refraction_intensity", "Refraction", 0, 0.04, 0.001);
        AddNumber("caustic_intensity", "Caustics", 0, 0.2, 0.001);
        AddToggle("object_reflections_enabled", "Object reflections");
        AddNumber("object_reflection_strength", "Reflection opacity", 0, 0.5, 0.01);
        AddNumber("object_reflection_scale", "Reflection height", 0.5, 1, 0.01);
        AddNumber("object_reflection_fade", "Reflection fade", 0.1, 3, 0.05);
        AddNumber("object_reflection_displacement", "Reflection ripple", 0, 0.05, 0.001);
        AddNumber("object_reflection_speed", "Reflection speed", 0, 3, 0.05);
        AddNumber("object_reflection_tint", "Reflection tint", 0, 1, 0.01);
        AddToggle("shore_foam_enabled", "Shoreline foam");
        AddNumber("shore_foam_width", "Foam thickness", 0.5, 6, 0.5);
        AddNumber("shore_foam_strength", "Foam strength", 0, 1, 0.05);

        var reset = new Button { Name = "Reset", Text = "Reset to defaults" };
        column.AddChild(reset);
        reset.Pressed += () =>
        {
            foreach (var restore in resets) restore();
            values.Clear();
            foreach (var (name, value) in defaults) values.Add(name, value);
            apply(values);
        };
        return window;

        void AddToggle(string name, string label)
        {
            bool initial = Default(name).AsBool();
            var toggle = new CheckButton { Name = name, Text = label, ButtonPressed = initial };
            fields.AddChild(toggle);
            toggle.Toggled += enabled => Update(name, enabled);
            resets.Add(() => toggle.SetPressedNoSignal(initial));
        }

        void AddColor(string name, string label)
        {
            var initial = Default(name).AsColor();
            var picker = new ColorPickerButton
            {
                Name = name,
                Color = initial,
                EditAlpha = false,
                CustomMinimumSize = new Vector2(70, 26),
            };
            AddRow(label).AddChild(picker);
            picker.ColorChanged += color => Update(name, color);
            resets.Add(() => picker.Color = initial);
        }

        void AddNumber(string name, string label, double minimum, double maximum, double step)
        {
            double initial = Default(name).AsDouble();
            var row = AddRow(label);
            var slider = new HSlider
            {
                Name = name,
                MinValue = minimum,
                MaxValue = maximum,
                Step = step,
                Value = initial,
                CustomMinimumSize = new Vector2(66, 0),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            var number = new SpinBox { CustomMinimumSize = new Vector2(68, 0) };
            row.AddChild(slider);
            row.AddChild(number);
            slider.Share(number);
            slider.ValueChanged += value => Update(name, (float)value);
            resets.Add(() => slider.SetValueNoSignal(initial));
        }

        HBoxContainer AddRow(string label)
        {
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(120, 0) });
            fields.AddChild(row);
            return row;
        }

        Variant Default(string name)
        {
            Variant value = name switch
            {
                "ripple_amplitude" => WaterSurface.DefaultRippleStrength,
                "reflection_intensity" => WaterSurface.DefaultHighlightIntensity,
                "lapping_amplitude" => WaterSurface.DefaultLappingStrength,
                "refraction_intensity" => WaterSurface.DefaultRefractionIntensity,
                "caustic_intensity" => WaterSurface.DefaultCausticIntensity,
                _ => RenderingServer.ShaderGetParameterDefault(shader.GetRid(), name),
            };
            defaults.Add(name, value);
            return value;
        }

        void Update(string name, Variant value)
        {
            values[name] = value;
            apply(values);
        }
    }
}
