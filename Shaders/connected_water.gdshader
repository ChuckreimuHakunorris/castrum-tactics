shader_type canvas_item;
render_mode unshaded;

uniform sampler2D shore_distance : filter_linear, repeat_disable;
uniform vec2 board_size = vec2(1.0);
uniform bool modular_shoreline = false;
uniform sampler2D ground_weight : filter_linear, repeat_disable;
uniform sampler2D shoreline_grass : filter_linear, repeat_disable;
uniform sampler2D shoreline_snow : filter_linear, repeat_disable;
uniform sampler2D shoreline_sand : filter_linear, repeat_disable;
uniform sampler2D shoreline_tiles : filter_nearest, repeat_disable;
uniform bool shoreline_has_sand = false;
uniform int shoreline_override = -1;
uniform int shoreline_view = 0;
uniform float shoreline_transition = 0.23;
uniform vec4 shallow_color : source_color = vec4(0.07, 0.76, 0.94, 1.0);
uniform vec4 deep_color : source_color = vec4(0.05490196, 0.24705882, 0.46274510, 1.0);
uniform float min_opacity = 0.57;
uniform float max_opacity = 1.0;
uniform float depth_falloff = 3.5;
uniform float ripple_scale = 5.8;
uniform float ripple_amplitude = 0.019;
uniform float ripple_speed = 0.55;
uniform float reflection_intensity = 0.032;
uniform float lapping_amplitude = 0.075;
uniform float lapping_speed = 0.84;
uniform float wet_bank_width = 0.24;
uniform float refraction_intensity = 0.014;
uniform float caustic_intensity = 0.2;
uniform bool animation_enabled = true;
uniform bool water_enabled = true;
uniform sampler2D reflected_art : filter_linear, repeat_disable;
uniform sampler2D reflected_tiles : filter_nearest, repeat_disable;
uniform vec4 placement_reflection_one = vec4(-1.0, -1.0, 1.0, 0.0);
uniform vec4 placement_reflection_two = vec4(-1.0, -1.0, 1.0, 0.0);
uniform bool has_reflection_sources = false;
uniform sampler2D railing_reflection_art : filter_linear, repeat_disable;
uniform sampler2D railing_reflection_tiles : filter_nearest, repeat_disable;
uniform bool has_railing_reflections = false;
uniform float railing_reflection_height = 0.20;
uniform bool object_reflections_enabled = true;
uniform float object_reflection_strength = 0.80;
uniform float object_reflection_scale = 1.0;
uniform float object_reflection_fade = 1.8;
uniform float object_reflection_displacement = 0.029;
uniform float object_reflection_speed = 1.05;
uniform float object_reflection_tint = 0.31;
uniform bool shore_foam_enabled = true;
uniform float shore_foam_strength : hint_range(0.0, 1.0, 0.05) = 0.75;
uniform float shore_foam_width : hint_range(0.5, 6.0, 0.5) = 2.0;
uniform vec4 shore_foam_core : source_color = vec4(0.97254902, 1.0, 0.98823529, 1.0);
uniform vec4 shore_foam_fringe : source_color = vec4(0.83529412, 0.97254902, 0.97647059, 1.0);
uniform float shore_foam_fringe_width = 2.7;
uniform float shore_foam_fringe_opacity = 0.16;
uniform float shore_foam_thickness_variation = 0.33;
uniform float shore_foam_brightness_variation = 1.0;
uniform float shore_foam_speed = 1.0;

varying vec2 field_uv;

void vertex() {
    // Vertex colors carry map coordinates independently of the atlas tile and viewport.
    field_uv = COLOR.rg;
}

float shoreline_weight(ivec2 lookup, vec2 local) {
    vec4 sides = texelFetch(shoreline_tiles, lookup, 0);
    vec4 corners = texelFetch(shoreline_tiles, lookup + ivec2(1, 0), 0);
    if (all(equal(sides, vec4(sides.r))) && all(equal(corners, vec4(sides.r)))) {
        return sides.r;
    }
    bool left = local.x < 0.5;
    bool top = local.y < 0.5;
    vec2 edge = min(local, 1.0 - local);
    vec2 nearby = vec2(1.0) - smoothstep(vec2(0.04), vec2(shoreline_transition), edge);
    float corner = top ? (left ? corners.r : corners.g) : (left ? corners.a : corners.b);
    float side_x = left ? sides.a : sides.g;
    float side_y = top ? sides.r : sides.b;
    vec2 interior = smoothstep(vec2(0.23), vec2(0.40), edge);
    float nearest = mix(side_y, side_x, smoothstep(-0.08, 0.08, edge.y - edge.x));
    float middle = mix(nearest, dot(sides, vec4(0.25)), interior.x * interior.y);
    return mix(mix(middle, side_x, nearby.x), mix(side_y, corner, nearby.x), nearby.y);
}

vec2 shoreline_weights(ivec2 tile, vec2 local) {
    if (shoreline_override >= 0) {
        return vec2(shoreline_override == 1 ? 1.0 : 0.0, shoreline_override == 2 ? 1.0 : 0.0);
    }
    ivec2 lookup = ivec2(tile.x * 2, tile.y);
    float snow = shoreline_weight(lookup, local);
    float sand = shoreline_has_sand ? shoreline_weight(lookup + ivec2(0, int(board_size.y)), local) : 0.0;
    return vec2(snow, min(sand, 1.0 - snow));
}

vec3 shoreline_palette(vec3 grass, vec3 snow, vec3 sand, vec2 weights) {
    return mix(grass, snow, weights.x) + (sand - grass) * weights.y;
}

vec3 reconstruct_shore(vec3 retained, float replacement, ivec2 tile, vec2 local) {
    if (replacement <= 0.0) {
        return retained;
    }
    vec2 weights = shoreline_weights(tile, local);
    if (weights.x <= 0.0 && weights.y <= 0.0) {
        return retained + texture(shoreline_grass, local).rgb * replacement;
    }
    if (weights.x >= 1.0) {
        return retained + texture(shoreline_snow, local).rgb * replacement;
    }
    if (weights.y >= 1.0) {
        return retained + texture(shoreline_sand, local).rgb * replacement;
    }
    vec3 grass = texture(shoreline_grass, local).rgb;
    vec3 snow = weights.x > 0.0 ? texture(shoreline_snow, local).rgb : grass;
    vec3 sand = weights.y > 0.0 ? texture(shoreline_sand, local).rgb : grass;
    return retained + shoreline_palette(grass, snow, sand, weights) * replacement;
}

float reflection_drift_x(vec2 p, vec2 local, float time) {
    float drift = time * object_reflection_speed;
    float wave = 0.68 * sin(p.y * 26.0 + drift * 1.7) + 0.32 * sin(p.y * 55.0 - drift * 1.1);
    // Keep adjoining artwork flush while the interior of each tile undulates.
    float boundary = smoothstep(0.0, 0.045, min(local.x, 1.0 - local.x));
    return wave * boundary * object_reflection_displacement;
}

vec3 composite_reflection(vec3 surface, vec3 tint, vec4 sprite, float fade) {
    return mix(surface, mix(sprite.rgb, tint, object_reflection_tint), sprite.a * object_reflection_strength * fade);
}

vec3 add_object_reflection(vec3 surface, vec3 tint, ivec2 tile, vec2 p, vec2 local, float time) {
    ivec2 lookup = ivec2(tile.x * 3, tile.y);
    vec4 pixels = texelFetch(reflected_tiles, lookup, 0);
    if (pixels.z <= 0.0) {
        return surface;
    }
    vec4 footprint = texelFetch(reflected_tiles, lookup + ivec2(1, 0), 0);
    // A negative start trims a bridge grave's transparent margin at the waterline.
    float start = footprint.y < 0.0 ? footprint.y * object_reflection_scale : footprint.y;
    float opacity = 1.0;
    if (all(equal(vec2(tile), placement_reflection_one.xy))) {
        opacity = placement_reflection_one.z;
        start += placement_reflection_one.w;
    } else if (all(equal(vec2(tile), placement_reflection_two.xy))) {
        opacity = placement_reflection_two.z;
        start += placement_reflection_two.w;
    }
    float height = footprint.w * object_reflection_scale;
    float distance = local.y - start;
    float end = min(height, 1.0 - start);
    if (distance < 0.0 || distance >= end) {
        return surface;
    }
    vec2 image_uv = vec2((local.x - footprint.x + reflection_drift_x(p, local, time)) / footprint.z,
        1.0 - distance / height);
    if (image_uv.x < 0.0 || image_uv.x > 1.0) {
        return surface;
    }
    vec4 faction = texelFetch(reflected_tiles, lookup + ivec2(2, 0), 0);
    if (faction.a >= 2.0) {
        image_uv.x = 1.0 - image_uv.x;
    }
    vec2 atlas_size = vec2(textureSize(reflected_art, 0));
    vec2 uv = (pixels.xy + clamp(image_uv * pixels.zw, vec2(0.5), pixels.zw - 0.5)) / atlas_size;
    vec4 sprite = texture(reflected_art, uv);
    if (mod(faction.a, 2.0) > 0.0) {
        vec4 mask = texture(reflected_art, uv + vec2(0.0, 0.5));
        sprite.rgb = mix(sprite.rgb, sprite.rgb * faction.rgb, mask.r * mask.a);
    }
    float clipped = max(0.0, -start);
    float fade = pow(clamp(1.0 - (distance - clipped) / (end - clipped), 0.0, 1.0), object_reflection_fade);
    return composite_reflection(surface, tint, sprite, fade * opacity);
}

vec3 add_railing_reflection(vec3 surface, vec3 tint, ivec2 tile, vec2 p, vec2 local, float time) {
    float height = railing_reflection_height * object_reflection_scale;
    if (local.y >= height || texelFetch(railing_reflection_tiles, tile, 0).r == 0.0) {
        return surface;
    }
    float x = local.x + reflection_drift_x(p, local, time);
    if (x < 0.0 || x > 1.0) {
        return surface;
    }
    vec4 rail = texture(railing_reflection_art, vec2(x, 1.0 - local.y / height));
    return composite_reflection(surface, tint, rail, 1.0);
}

vec3 add_shore_foam(vec3 surface, float boundary_delta, float bank_alpha, vec2 p, vec2 atlas_uv, vec2 atlas_size, float time) {
    // Convert the signed mask difference at the half-coverage contour to distance in board tiles.
    vec2 pixel_size = max(vec2(length(dFdx(atlas_uv) * atlas_size), length(dFdy(atlas_uv) * atlas_size)) / 128.0, vec2(0.00001));
    float gradient = length(vec2(dFdx(boundary_delta), dFdy(boundary_delta)) / pixel_size);
    float distance = boundary_delta / max(gradient, 0.5);
    float nominal_width = shore_foam_width / 128.0;
    if (bank_alpha <= 0.0 || gradient < 0.5 || distance <= 0.0 ||
        distance > nominal_width * (shore_foam_fringe_width + 1.0)) {
        return surface;
    }

    float drift = time * shore_foam_speed;
    float light = 0.67 + shore_foam_brightness_variation *
        (0.20 * sin(dot(p, vec2(5.33, 3.99)) + drift * 1.1) +
         0.13 * cos(dot(p, vec2(-8.64, 17.15)) - drift * 0.8));
    float pulse = sin(dot(p, vec2(8.60, -8.60)) + drift * 0.6);
    float width = nominal_width * (1.0 - shore_foam_thickness_variation * (1.0 - pulse * pulse));
    float feather = min(0.55 * max(pixel_size.x, pixel_size.y), 0.80 * width);
    float start = smoothstep(0.0, feather, distance);
    float strength = clamp(shore_foam_strength * light, 0.0, 1.0);
    float core = start * (1.0 - smoothstep(width - feather, width + feather, distance));
    float fringe_width = width * shore_foam_fringe_width;
    float fringe = start * (1.0 - smoothstep(width, fringe_width + feather, distance));
    vec3 softened = mix(surface, shore_foam_fringe.rgb, fringe * strength * shore_foam_fringe_opacity);
    return mix(softened, shore_foam_core.rgb, core * strength);
}

void fragment() {
    vec4 artwork = texture(TEXTURE, UV);
    vec2 atlas_size = vec2(textureSize(TEXTURE, 0));
    vec2 local = clamp(mod(UV * atlas_size - 2.0, 132.0) / 128.0, vec2(0.0), vec2(1.0));
    vec2 p = field_uv * board_size;
    ivec2 tile = ivec2(clamp(floor(p - local + 0.5), vec2(0.0), board_size - 1.0));
    float replacement = modular_shoreline ? texture(ground_weight, UV).r : 0.0;
    artwork.rgb = reconstruct_shore(artwork.rgb, replacement, tile, local);
    vec3 result = artwork.rgb;
    if (shoreline_view == 1) {
        result = vec3(replacement);
    } else if (shoreline_view == 2) {
        result = mix(vec3(0.02, 0.09, 0.24), vec3(0.55, 0.94, 1.0), artwork.a);
    } else if (shoreline_view == 3) {
        vec2 weights = replacement > 0.0 ? shoreline_weights(tile, local) : vec2(0.0);
        vec3 family = shoreline_palette(vec3(0.27, 0.89, 0.16), vec3(0.72, 0.55, 1.0), vec3(1.0, 0.66, 0.12), weights);
        result = mix(vec3(0.04, 0.08, 0.14), family, replacement);
    } else if (water_enabled && replacement < 1.0) {
        float time = animation_enabled ? TIME : 0.0;
        float depth = 1.0 - exp(-texture(shore_distance, field_uv).r * depth_falloff);
        float lap = lapping_amplitude * sin(dot(p, vec2(3.2, -2.5)) + time * lapping_speed);
        // Only the soft portion of the approved alpha contour can be wetted.
        float water = 1.0 - smoothstep(0.11 + lap, 0.11 + wet_bank_width + lap, artwork.a);
        vec3 sediment = artwork.rgb;
        if (refraction_intensity > 0.0 && artwork.a < 0.06) {
            vec2 edge = min(local, 1.0 - local);
            float taper = smoothstep(0.0, 0.10, min(edge.x, edge.y));
            vec2 wave = vec2(sin(p.y * 8.0 + time), cos(p.x * 7.0 - time * 0.8));
            vec2 delta = wave * (128.0 / atlas_size) * refraction_intensity
                * taper * (1.0 - 0.45 * depth);
            vec4 shifted = texture(TEXTURE, UV + delta);
            if (modular_shoreline) {
                float shifted_weight = texture(ground_weight, UV + delta).r;
                shifted.rgb = reconstruct_shore(shifted.rgb, shifted_weight, tile,
                    clamp(local + delta * atlas_size / 128.0, vec2(0.0), vec2(1.0)));
            }
            sediment = mix(sediment, shifted.rgb, 1.0 - smoothstep(0.0, 0.08, shifted.a));
        }
        vec2 phase = p * ripple_scale;
        float drift = time * ripple_speed;
        float ripple = sin(phase.x + 0.65 * phase.y + sin(phase.y * 0.7 - drift) * 0.9 + drift);
        float fleck = pow(max(0.0, sin(phase.y * 1.3 - phase.x * 0.8 - drift * 0.81) * ripple), 5.0);
        if (caustic_intensity > 0.0) {
            float bands = sin(phase.x * 1.9 + sin(phase.y * 1.4 + drift))
                * sin(phase.y * 1.5 - sin(phase.x * 1.1 - drift * 0.7));
            sediment += vec3(0.76, 0.92, 1.0) * pow(max(bands, 0.0), 4.0) * caustic_intensity * (1.0 - depth);
        }
        vec3 tint = mix(shallow_color.rgb, deep_color.rgb, depth);
        vec3 surface = mix(sediment, tint, mix(min_opacity, max_opacity, depth));
        if (object_reflections_enabled && water > 0.0) {
            if (has_reflection_sources) {
                surface = add_object_reflection(surface, tint, tile, p, local, time);
            }
            if (has_railing_reflections) {
                surface = add_railing_reflection(surface, tint, tile, p, local, time);
            }
        }
        surface += vec3(0.66, 0.88, 1.0) * (ripple * ripple_amplitude + fleck * reflection_intensity);
        float rim = 1.0 - smoothstep(0.025, 0.15, abs(artwork.a - (0.19 + lap)));
        surface += vec3(0.40, 0.82, 0.86) * rim * abs(lapping_amplitude) * 0.56;
        if (shore_foam_enabled && shore_foam_strength > 0.0) {
            float boundary_delta = 0.11 + 0.5 * wet_bank_width + lap - artwork.a;
            surface = add_shore_foam(surface, boundary_delta, artwork.a, p, UV, atlas_size, time);
        }
        result = mix(artwork.rgb, surface, water);
    }
    COLOR = vec4(result, 1.0);
}
