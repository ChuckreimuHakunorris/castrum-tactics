shader_type canvas_item;

uniform sampler2D recolor_mask_linear : filter_linear, repeat_disable;
uniform sampler2D idle_weights : filter_linear, repeat_disable;
uniform vec4 faction_color : source_color;
uniform vec3 amplitudes;
uniform vec3 periods;
uniform float phase_variation = 1.0;
uniform float review_time = -1.0;

varying vec3 movement;
varying float sprite_opacity;

void vertex()
{
    // Sprite self-modulation carries a stable phase in red. Time and the
    // oscillator values are constant across the quad, so evaluate them here.
    float seconds = review_time >= 0.0 ? review_time : TIME;
    vec3 phase = vec3(seconds) / periods + COLOR.r * phase_variation + vec3(0.0, 0.23, 0.47);
    movement = sin(TAU * phase) * amplitudes;
    sprite_opacity = COLOR.a;
}

void fragment()
{
    vec3 weights = texture(idle_weights, UV).rgb;
    float plume = weights.r * movement.g;
    float breath = weights.g * movement.r;
    float cape = weights.b * movement.b;
    vec2 shift = vec2(plume + 0.45 * cape, -breath + 0.14 * plume + 0.85 * cape);

    // Keep the padded silhouette inside the original quad even at exaggerated settings.
    vec2 edge = min(UV, 1.0 - UV);
    shift *= smoothstep(vec2(0.0), TEXTURE_PIXEL_SIZE * 6.0, edge);
    vec2 lower = 0.5 * TEXTURE_PIXEL_SIZE;
    vec2 uv = clamp(UV - shift, lower, 1.0 - lower);
    vec4 base = texture(TEXTURE, uv);
    vec4 mask_sample = texture(recolor_mask_linear, uv);
    float mask_strength = clamp(mask_sample.r * mask_sample.a, 0.0, 1.0);
    COLOR = vec4(mix(base.rgb, base.rgb * faction_color.rgb, mask_strength), base.a * sprite_opacity);
}
