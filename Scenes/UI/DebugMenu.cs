#nullable enable

using System;
using System.Collections.Generic;
using Godot;

internal static class DebugMenu
{
    internal static Window Create(Control owner, Action<IReadOnlyDictionary<string, Variant>> applyWater,
        Action<ForestSettings> applyForest, Action<bool> applyCastleTiling, Action<SnowSettings> applySnow,
        Action<SandSettings> applySand, Action<ShorelineSettings> applyShoreline, Action<BridgeSettings> applyBridges,
        Action<TerrainOverflowSettings> applyOverflow, Action<SettlementSettings> applySettlements,
        Action<float, float> applyLastMove, Action<KnightIdleSettings> applyKnightIdle,
        Action<KnightPlacementSettings> applyKnightPlacement, PresentationSettings preferences)
    {
        const int width = 375;
        Vector2 viewport = owner.GetViewportRect().Size;
        var window = new Window
        {
            Name = "DebugMenu",
            Title = "Debug Menu",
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
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        column.AddChild(scroll);
        var fields = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        scroll.AddChild(fields);

        var waterValues = new Dictionary<string, Variant>();
        var surface = new Section(fields, "WaterSurface", "Water surface", ApplyWater);
        var reflections = new Section(fields, "Reflections", "Object reflections", ApplyWater);
        var foam = new Section(fields, "Foam", "Shoreline foam", ApplyWater);
        var shoreline = new Section(fields, "Shoreline", "Shoreline", ApplyShoreline);
        var bridges = new Section(fields, "Bridges", "Bridges", ApplyBridges);
        var forest = new Section(fields, "Forests", "Forests", ApplyForest);
        var castles = new Section(fields, "Castles", "Castles", ApplyCastles);
        var snow = new Section(fields, "Snow", "Snow terrain", ApplySnow);
        var sand = new Section(fields, "Sand", "Sand terrain", ApplySand);
        var overflow = new Section(fields, "TerrainOverflow", "Terrain overflow", ApplyOverflow);
        var settlements = new Section(fields, "Settlements", "Settlements", ApplySettlements);
        var lastMove = new Section(fields, "OpponentLastMove", "Opponent last move", ApplyLastMove);
        var knightIdle = new Section(fields, "KnightIdle", "Knight Idle Animation", ApplyKnightIdle);
        var knightPlacement = new Section(fields, "KnightPlacement", "Knight Placement Animation", ApplyKnightPlacement);
        var timing = new Section(fields, "TurnTiming", "Turn Animation Timing",
            _ => preferences.Update(preferences.Current with { TurnAnimationSpeed = TurnAnimationTiming.Default }));
        timing.Add(TurnAnimationControls.Create(preferences));
        AddWaterSections(surface, reflections, foam);
        AddKnightIdleSection(knightIdle);
        AddKnightPlacementSection(knightPlacement);
        shoreline.Toggle("shoreline_enabled", "Environment-independent ground", ShorelineSettings.Defaults.Enabled);
        shoreline.Choice("shoreline_family", "Ground family", ["Automatic", "Grass", "Snow", "Sand"]);
        shoreline.Choice("shoreline_view", "Show", ["Artwork", "Ground replacement mask", "Water coverage mask", "Ground family"]);
        shoreline.Number("shoreline_transition_width", "Corner blend (%)", ShorelineSettings.Defaults.Transition * 100, 8, 35, 1);
        bridges.Toggle("bridge_railings", "Draw railings", BridgeSettings.Defaults.Railings);
        bridges.Number("bridge_horizontal_height", "Horizontal height (%)", BridgeSettings.Defaults.HorizontalHeight * 100, 5, 40, 0.01);
        bridges.Number("bridge_vertical_width", "Vertical width (%)", BridgeSettings.Defaults.VerticalWidth * 100, 5, 40, 0.01);
        bridges.Toggle("bridge_markers", "Railing placement markers", BridgeSettings.Defaults.Markers);
        AddForestSection(forest);
        castles.Toggle("castle_tiling", "Connected castle artwork", BoardRenderer.DefaultCastleTiling);
        AddSnowSection(snow);
        var defaults = SandSettings.Defaults;
        sand.Choice("sand_base", "Sand base", ["Automatic", "Standard only", "Dunes only"]);
        sand.Toggle("sand_accents", "Sand accents", defaults.Accents);
        sand.Number("sand_density", "Accent chance (%)", defaults.Density, 0, 100, 1);
        sand.Toggle("sand_pebbles", "Sandstone pebbles", defaults.Pebbles);
        sand.Toggle("sand_grass", "Dry grass", defaults.Grass);
        sand.Toggle("sand_cacti", "Flowering cacti", defaults.Cacti);
        sand.Toggle("sand_bones", "Weathered bones", defaults.Bones);
        var overflowDefaults = TerrainOverflowSettings.Defaults;
        overflow.Toggle("overflow_enabled", "Terrain overflow", overflowDefaults.Enabled);
        overflow.Toggle("overflow_snow", "Snow overflow", overflowDefaults.Snow);
        overflow.Toggle("overflow_grass", "Grass overflow", overflowDefaults.Grass);
        overflow.Number("overflow_snow_depth", "Snow depth (%)", overflowDefaults.SnowDepth * 100, 0, 35, 1);
        overflow.Number("overflow_grass_depth", "Grass depth (%)", overflowDefaults.GrassDepth * 100, 0, 35, 1);
        overflow.Toggle("overflow_diagonals", "Diagonal overflow", overflowDefaults.Diagonals);
        overflow.Toggle("overflow_coverage", "Show coverage masks", overflowDefaults.Coverage);
        overflow.Toggle("overflow_boundaries", "Show source boundaries", overflowDefaults.Boundaries);
        overflow.Toggle("overflow_grid", "Show gameplay grid", overflowDefaults.Grid);
        settlements.Choice("settlement_bush", "Bushes", ["Automatic", "Plain", "Berries"]);
        settlements.Choice("settlement_ruin", "Ruins", ["Automatic", "Wall", "Arch", "Tower"]);
        settlements.Choice("settlement_house", "Cottages", ["Automatic", "Timber", "Stone", "Thatched"]);
        settlements.Choice("settlement_roof", "Roof palette",
            ["Automatic", "Terracotta", "Slate", "Green", "Ochre", "Brown", "Purple"]);
        settlements.Toggle("settlement_paving", "Show cobblestone", SettlementSettings.Defaults.Paving);
        lastMove.Number("last_move_opacity", "Peak opacity (%)", BoardRenderer.DefaultLastMoveOpacity * 100, 0, 100, 1);
        lastMove.Number("last_move_period", "Pulse period (s)", BoardRenderer.DefaultLastMovePeriod, 0.75, 4, 0.05);

        var reset = new Button { Name = "Reset", Text = "Reset all to defaults" };
        column.AddChild(reset);
        reset.Pressed += () =>
        {
            foreach (var section in new[] { surface, reflections, foam, shoreline, bridges, forest, castles, snow, sand,
                overflow, settlements, lastMove, knightIdle, knightPlacement })
                section.Reset(notify: false);
            foreach (var section in new[] { surface, reflections, foam }) MergeWater(section.Values);
            applyWater(waterValues);
            ApplyForest(forest.Values);
            ApplyCastles(castles.Values);
            ApplySnow(snow.Values);
            ApplySand(sand.Values);
            ApplyOverflow(overflow.Values);
            ApplyShoreline(shoreline.Values);
            ApplyBridges(bridges.Values);
            ApplySettlements(settlements.Values);
            ApplyLastMove(lastMove.Values);
            ApplyKnightIdle(knightIdle.Values);
            ApplyKnightPlacement(knightPlacement.Values);
        };
        return window;

        void ApplyWater(IReadOnlyDictionary<string, Variant> values)
        {
            MergeWater(values);
            applyWater(waterValues);
        }

        void MergeWater(IReadOnlyDictionary<string, Variant> values)
        {
            foreach (var (name, value) in values) waterValues[name] = value;
        }

        void ApplyForest(IReadOnlyDictionary<string, Variant> values) => applyForest(new(
            values["forest_enabled"].AsBool(), values["forest_connections"].AsBool(),
            values["forest_primary_size"].AsSingle() / 100, values["forest_connecting_size"].AsSingle() / 100,
            values["forest_offset"].AsSingle(), values["forest_variation"].AsSingle() / 100,
            values["forest_mirror"].AsBool(), values["forest_markers"].AsBool(), values["forest_boundaries"].AsBool()));

        void ApplyCastles(IReadOnlyDictionary<string, Variant> values) => applyCastleTiling(values["castle_tiling"].AsBool());

        void ApplyLastMove(IReadOnlyDictionary<string, Variant> values) =>
            applyLastMove(values["last_move_opacity"].AsSingle() / 100, values["last_move_period"].AsSingle());

        void ApplyKnightIdle(IReadOnlyDictionary<string, Variant> values)
        {
            applyKnightIdle(new(values["idle_enabled"].AsBool(), ReadMotion("breath"), ReadMotion("plume"), ReadMotion("cape"),
                values["idle_phase"].AsBool(), values["idle_intensity"].AsSingle()));

            KnightIdleMotion ReadMotion(string name) => new(values[$"{name}_enabled"].AsBool(),
                values[$"{name}_amplitude"].AsSingle(), values[$"{name}_period"].AsSingle());
        }

        void ApplyKnightPlacement(IReadOnlyDictionary<string, Variant> values)
        {
            applyKnightPlacement(new(values["placement_enabled"].AsBool(), Seconds("placement_base"),
                Seconds("placement_fade"), values["placement_descend"].AsBool(), Fraction("placement_elevation"),
                Seconds("placement_touchdown"), values["placement_easing"].AsSingle(), Fraction("placement_shadow"),
                values["placement_stars"].AsBool(), values["placement_count"].AsInt32(), Fraction("placement_size"),
                Fraction("placement_variation"), Fraction("placement_opacity"), Fraction("placement_drift"),
                Fraction("placement_rise"), Seconds("placement_lifetime"), Seconds("placement_spread"))
            {
                StarColor = values["placement_color"].AsColor()
            });

            double Seconds(string name) => values[name].AsDouble() / 1000;
            float Fraction(string name) => values[name].AsSingle() / 100;
        }

        void ApplyBridges(IReadOnlyDictionary<string, Variant> values) => applyBridges(new(
            values["bridge_railings"].AsBool(), values["bridge_horizontal_height"].AsSingle() / 100,
            values["bridge_vertical_width"].AsSingle() / 100, values["bridge_markers"].AsBool()));

        void ApplyShoreline(IReadOnlyDictionary<string, Variant> values)
        {
            ShorelineFamily? family = values["shoreline_family"].AsInt32() switch
            {
                1 => ShorelineFamily.Grass,
                2 => ShorelineFamily.Snow,
                3 => ShorelineFamily.Sand,
                _ => null,
            };
            applyShoreline(new(values["shoreline_enabled"].AsBool(), family,
                (ShorelineView)values["shoreline_view"].AsInt32(), values["shoreline_transition_width"].AsSingle() / 100));
        }

        void ApplySnow(IReadOnlyDictionary<string, Variant> values) => applySnow(new(
            values["snow_accents"].AsBool(), values["snow_mounds"].AsBool(), values["snow_mound_weight"].AsInt32(),
            values["snow_accent_chance"].AsInt32(), values["snow_pebbles"].AsInt32(), values["snow_grass"].AsInt32(),
            values["snow_ice"].AsInt32(), values["snow_branch"].AsInt32(), values["snow_size"].AsSingle() / 100,
            values["snow_position"].AsSingle() / 100, values["snow_mirror"].AsBool()));

        void ApplySand(IReadOnlyDictionary<string, Variant> values) => applySand(new(
            (SandBase)values["sand_base"].AsInt32(), values["sand_accents"].AsBool(), values["sand_density"].AsInt32(),
            values["sand_pebbles"].AsBool(), values["sand_grass"].AsBool(),
            values["sand_cacti"].AsBool(), values["sand_bones"].AsBool()));

        void ApplyOverflow(IReadOnlyDictionary<string, Variant> values) => applyOverflow(new(
            values["overflow_enabled"].AsBool(), values["overflow_snow"].AsBool(), values["overflow_grass"].AsBool(),
            values["overflow_snow_depth"].AsSingle() / 100, values["overflow_grass_depth"].AsSingle() / 100,
            values["overflow_diagonals"].AsBool(), values["overflow_coverage"].AsBool(),
            values["overflow_boundaries"].AsBool(), values["overflow_grid"].AsBool()));

        void ApplySettlements(IReadOnlyDictionary<string, Variant> values) => applySettlements(new(
            values["settlement_bush"].AsInt32(), values["settlement_ruin"].AsInt32(), values["settlement_house"].AsInt32(),
            (RoofPalette)values["settlement_roof"].AsInt32(), values["settlement_paving"].AsBool()));
    }

    private static void AddKnightIdleSection(Section section)
    {
        var defaults = KnightIdleSettings.Defaults;
        section.Toggle("idle_enabled", "Animate knights", defaults.Enabled);
        AddMotion("breath", "Breathing", defaults.Breathing, 2.5);
        AddMotion("plume", "Plume", defaults.Plume, 6);
        AddMotion("cape", "Cape", defaults.Cape, 4);
        section.Toggle("idle_phase", "Vary timing per knight", defaults.PhaseVariation);
        section.Number("idle_intensity", "Overall intensity", defaults.Intensity, 0, 2, 0.05);

        void AddMotion(string name, string label, KnightIdleMotion motion, double maximum)
        {
            section.Toggle($"{name}_enabled", label, motion.Enabled);
            section.Number($"{name}_amplitude", $"{label} (px @128)", motion.Amplitude, 0, maximum, 0.05);
            section.Number($"{name}_period", $"{label} cycle (s)", motion.Period, 0.5, 8, 0.05);
        }
    }

    private static void AddKnightPlacementSection(Section section)
    {
        var defaults = KnightPlacementSettings.Defaults;
        section.Toggle("placement_enabled", "Animate placement", defaults.Enabled);
        section.Number("placement_base", "Base duration (ms)", defaults.BaseDuration * 1000, 100, 800, 10);
        section.Explain("Component timings below use the 400 ms base.");
        section.Number("placement_fade", "Fade-in (ms)", defaults.FadeDuration * 1000, 50, 600, 10);
        section.Toggle("placement_descend", "Descend on placement", defaults.Descend);
        section.Number("placement_elevation", "Initial height (% tile)", defaults.Elevation * 100, 0, 10, 0.5);
        section.Number("placement_touchdown", "Touchdown (ms)", defaults.TouchdownDuration * 1000, 50, 700, 10);
        section.Number("placement_easing", "Descent ease-out", defaults.DescentPower, 1, 4, 0.1);
        section.Number("placement_shadow", "Contact shadow (%)", defaults.ShadowOpacity * 100, 0, 35, 1);
        section.Toggle("placement_stars", "Show star particles", defaults.Stars);
        section.Number("placement_count", "Star count", defaults.StarCount, 1, 10, 1);
        section.Number("placement_size", "Star size (% tile)", defaults.StarSize * 100, 2, 12, 0.5);
        section.Number("placement_variation", "Size variation (%)", defaults.SizeVariation * 100, 0, 60, 1);
        section.Color("placement_color", "Star color", defaults.StarColor);
        section.Number("placement_opacity", "Star intensity (%)", defaults.StarOpacity * 100, 0, 100, 1);
        section.Number("placement_drift", "Outward drift (% tile)", defaults.Drift * 100, 0, 25, 1);
        section.Number("placement_rise", "Upward drift (% tile)", defaults.Rise * 100, 0, 25, 1);
        section.Number("placement_lifetime", "Star lifetime (ms)", defaults.Lifetime * 1000, 60, 700, 10);
        section.Number("placement_spread", "Emission spread (ms)", defaults.Spread * 1000, 0, 300, 10);
    }

    private static void AddWaterSections(Section surface, Section reflections, Section foam)
    {
        const string path = WaterSurface.ShaderPath;
        if (!ResourceLoader.Exists(path) || GD.Load<Shader>(path) is not { } shader)
        {
            foreach (var section in new[] { surface, reflections, foam }) section.Explain("Water shader unavailable");
            return;
        }

        surface.Color("shallow_color", "Shallow color", Default("shallow_color").AsColor());
        surface.Color("deep_color", "Deep color", Default("deep_color").AsColor());
        Number(surface, "min_opacity", "Shallow opacity", 0, 1, 0.01);
        Number(surface, "max_opacity", "Deep opacity", 0, 1, 0.01);
        Number(surface, "depth_falloff", "Depth falloff", 0, 8, 0.05);
        Number(surface, "ripple_scale", "Ripple frequency", 0.5, 20, 0.1);
        Number(surface, "ripple_amplitude", "Ripple strength", 0, 0.15, 0.001);
        Number(surface, "ripple_speed", "Ripple speed", 0, 4, 0.01);
        Number(surface, "reflection_intensity", "Highlights", 0, 0.2, 0.001);
        Number(surface, "lapping_amplitude", "Lapping strength", 0, 0.1, 0.001);
        Number(surface, "lapping_speed", "Lapping speed", 0, 4, 0.01);
        Number(surface, "wet_bank_width", "Wet-bank width", 0.12, 0.32, 0.01);
        Number(surface, "refraction_intensity", "Refraction", 0, 0.04, 0.001);
        Number(surface, "caustic_intensity", "Caustics", 0, 0.2, 0.001);
        reflections.Toggle("object_reflections_enabled", "Object reflections", Default("object_reflections_enabled").AsBool());
        Number(reflections, "object_reflection_strength", "Reflection opacity", 0, 1, 0.01);
        Number(reflections, "object_reflection_scale", "Reflection height", 0.5, 1, 0.01);
        Number(reflections, "object_reflection_fade", "Reflection fade", 0.1, 3, 0.05);
        Number(reflections, "object_reflection_displacement", "Reflection ripple", 0, 0.05, 0.001);
        Number(reflections, "object_reflection_speed", "Reflection speed", 0, 3, 0.05);
        Number(reflections, "object_reflection_tint", "Reflection tint", 0, 1, 0.01);
        foam.Toggle("shore_foam_enabled", "Shoreline foam", Default("shore_foam_enabled").AsBool());
        Number(foam, "shore_foam_width", "Foam thickness", 0.5, 6, 0.5);
        Number(foam, "shore_foam_strength", "Foam strength", 0, 1, 0.05);

        void Number(Section section, string name, string label, double min, double max, double step) =>
            section.Number(name, label, Default(name).AsDouble(), min, max, step);

        Variant Default(string name) => name switch
        {
            "ripple_amplitude" => WaterSurface.DefaultRippleStrength,
            "reflection_intensity" => WaterSurface.DefaultHighlightIntensity,
            "lapping_amplitude" => WaterSurface.DefaultLappingStrength,
            "refraction_intensity" => WaterSurface.DefaultRefractionIntensity,
            "caustic_intensity" => WaterSurface.DefaultCausticIntensity,
            _ => RenderingServer.ShaderGetParameterDefault(shader.GetRid(), name),
        };
    }

    private static void AddForestSection(Section forest)
    {
        var defaults = ForestSettings.Defaults;
        forest.Toggle("forest_enabled", "Forest artwork", defaults.Enabled);
        forest.Toggle("forest_connections", "Connecting trees", defaults.Connections);
        forest.Number("forest_primary_size", "Primary size (%)", defaults.PrimarySize * 100, 50, 150, 1);
        forest.Number("forest_connecting_size", "Connector size (%)", defaults.ConnectingSize * 100, 25, 150, 1);
        forest.Number("forest_offset", "Connector offset", defaults.Offset, 0, 0.5, 0.025);
        forest.Number("forest_variation", "Size variation (%)", defaults.Variation * 100, 0, 25, 1);
        forest.Toggle("forest_mirror", "Horizontal mirroring", defaults.Mirror);
        forest.Toggle("forest_markers", "Placement markers", defaults.Markers);
        forest.Toggle("forest_boundaries", "Forest tile boundaries", defaults.Boundaries);
    }

    private static void AddSnowSection(Section snow)
    {
        var defaults = SnowSettings.Defaults;
        snow.Toggle("snow_accents", "Snow accents", defaults.Accents);
        snow.Toggle("snow_mounds", "Snow mound base", defaults.Mounds);
        snow.Number("snow_mound_weight", "Mound chance (%)", defaults.MoundWeight, 0, 100, 1);
        snow.Number("snow_accent_chance", "Accent chance (%)", defaults.AccentChance, 0, 100, 1);
        snow.Number("snow_pebbles", "Snow pebbles weight", defaults.Pebbles, 0, 100, 1);
        snow.Number("snow_grass", "Dry grass weight", defaults.Grass, 0, 100, 1);
        snow.Number("snow_ice", "Frozen puddle weight", defaults.Ice, 0, 100, 1);
        snow.Number("snow_branch", "Fallen twig weight", defaults.Branch, 0, 100, 1);
        snow.Number("snow_size", "Accent size (%)", defaults.Size * 100, 50, 150, 1);
        snow.Number("snow_position", "Accent displacement (%)", defaults.Position * 100, 0, 50, 1);
        snow.Toggle("snow_mirror", "Mirror snow accents", defaults.Mirror);
    }

    private sealed class Section
    {
        private readonly VBoxContainer _fields;
        private readonly Dictionary<string, Variant> _values = [];
        private readonly Dictionary<string, Variant> _defaults = [];
        private readonly List<Action> _restore = [];
        private readonly Action<IReadOnlyDictionary<string, Variant>> _apply;

        internal Section(VBoxContainer parent, string name, string title, Action<IReadOnlyDictionary<string, Variant>> apply)
        {
            _apply = apply;
            var header = new Button { Name = name + "Header", Text = "▸ " + title, ToggleMode = true };
            parent.AddChild(header);
            _fields = new VBoxContainer { Name = name + "Controls", Visible = false };
            parent.AddChild(_fields);
            header.Toggled += expanded =>
            {
                header.Text = (expanded ? "▾ " : "▸ ") + title;
                _fields.Visible = expanded;
            };
            var reset = new Button { Name = name + "Reset", Text = "Reset to defaults" };
            _fields.AddChild(reset);
            reset.Pressed += () => Reset(notify: true);
        }

        internal IReadOnlyDictionary<string, Variant> Values => _values;

        internal void Reset(bool notify)
        {
            foreach (var restore in _restore) restore();
            foreach (var (name, value) in _defaults) _values[name] = value;
            if (notify) _apply(_values);
        }

        internal void Explain(string text) => Add(new Label { Text = text });

        internal void Toggle(string name, string label, bool initial)
        {
            var toggle = new CheckButton { Name = name, Text = label, ButtonPressed = initial };
            Add(toggle);
            toggle.Toggled += enabled => Change(name, enabled);
            Store(name, initial, () => toggle.SetPressedNoSignal(initial));
        }

        internal void Color(string name, string label, Color initial)
        {
            var picker = new ColorPickerButton
            {
                Name = name,
                Color = initial,
                EditAlpha = false,
                CustomMinimumSize = new Vector2(70, 26),
            };
            Row(label).AddChild(picker);
            picker.ColorChanged += color => Change(name, color);
            Store(name, initial, () => picker.Color = initial);
        }

        internal void Choice(string name, string label, string[] options)
        {
            var picker = new OptionButton { Name = name, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            foreach (string option in options) picker.AddItem(option);
            picker.Select(0);
            Row(label).AddChild(picker);
            picker.ItemSelected += index => Change(name, (int)index);
            Store(name, 0, () => picker.Select(0));
        }

        internal void Number(string name, string label, double initial, double minimum, double maximum, double step)
        {
            var row = Row(label);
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
            slider.ValueChanged += value => Change(name, (float)value);
            Store(name, (float)initial, () => slider.SetValueNoSignal(initial));
        }

        private HBoxContainer Row(string label)
        {
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = label, CustomMinimumSize = new Vector2(120, 0) });
            Add(row);
            return row;
        }

        internal void Add(Control control)
        {
            _fields.AddChild(control);
            _fields.MoveChild(control, -2); // Keep the section reset after its controls.
        }

        private void Store(string name, Variant value, Action restore)
        {
            _defaults.Add(name, value);
            _values.Add(name, value);
            _restore.Add(restore);
        }

        private void Change(string name, Variant value)
        {
            _values[name] = value;
            _apply(_values);
        }
    }
}
