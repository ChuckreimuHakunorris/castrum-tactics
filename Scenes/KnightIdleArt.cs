#nullable enable

using System.Collections.Generic;
using CastrumTactics.Domain;
using Godot;

internal readonly record struct KnightIdleMotion(bool Enabled, float Amplitude, float Period)
{
    internal float UvAmplitude => Enabled ? Amplitude / 128f : 0;
}

internal readonly record struct KnightIdleSettings(
    bool Enabled, KnightIdleMotion Breathing, KnightIdleMotion Plume, KnightIdleMotion Cape,
    bool PhaseVariation, float Intensity)
{
    internal static KnightIdleSettings Defaults => new(true, new(true, 0.75f, 3.2f),
        new(true, 2.5f, 1.8f), new(true, 1.1f, 2.5f), true, 1f);

    internal Vector3 Amplitudes => Intensity * new Vector3(Breathing.UvAmplitude, Plume.UvAmplitude, Cape.UvAmplitude);

    internal bool UsesAnimation(bool reduceMotion) => Enabled && !reduceMotion && Amplitudes != Vector3.Zero;
}

internal sealed class KnightIdleArt
{
    private readonly Shader _shader = GD.Load<Shader>("res://Shaders/knight_idle.gdshader");
    private readonly Texture2D _weights = BoardTerrainArt.GetTexture(TerrainCatalog.AssetDirectory + "knight_idle_weights.png");
    private readonly Texture2D _recolorMask;
    private readonly Dictionary<PlayerId, ShaderMaterial> _materials = [];
    private KnightIdleSettings _settings;
    private float _reviewTime;

    internal KnightIdleArt(Texture2D recolorMask, KnightIdleSettings settings, float reviewTime)
    {
        _recolorMask = recolorMask;
        _settings = settings;
        _reviewTime = reviewTime;
    }

    internal ShaderMaterial MaterialFor(PlayerId owner)
    {
        if (_materials.TryGetValue(owner, out var material)) return material;
        material = new ShaderMaterial { Shader = _shader };
        material.SetShaderParameter("idle_weights", _weights);
        // Keep the same mask binding for the water reflection cache.
        material.SetShaderParameter("recolor_mask_linear", _recolorMask);
        material.SetShaderParameter("faction_color", FactionPalette.GetColor(owner));
        material.SetShaderParameter("review_time", _reviewTime);
        ApplySettings(material);
        _materials.Add(owner, material);
        return material;
    }

    internal void Update(KnightIdleSettings settings)
    {
        _settings = settings;
        foreach (var material in _materials.Values) ApplySettings(material);
    }

    internal void SetReviewTime(float seconds)
    {
        _reviewTime = seconds;
        foreach (var material in _materials.Values) material.SetShaderParameter("review_time", seconds);
    }

    private void ApplySettings(ShaderMaterial material)
    {
        material.SetShaderParameter("amplitudes", _settings.Amplitudes);
        material.SetShaderParameter("periods", new Vector3(_settings.Breathing.Period, _settings.Plume.Period, _settings.Cape.Period));
        material.SetShaderParameter("phase_variation", _settings.PhaseVariation ? 1f : 0f);
    }

    internal static float Phase(BoardPosition position, PlayerId owner)
    {
        // Pieces are stationary. Hash their board position and faction without touching session RNG.
        uint value = unchecked((uint)(position.X * 73856093 ^ position.Y * 19349663 ^ (int)owner * 83492791));
        value ^= value >> 16;
        value = unchecked(value * 0x7feb352du);
        value ^= value >> 15;
        return (value & 0x00ffffff) / 16777216f;
    }
}
