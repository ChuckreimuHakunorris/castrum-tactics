shader_type canvas_item;
render_mode unshaded;

uniform sampler2D source_tiles : filter_nearest, repeat_disable;
uniform sampler2D paint_atlas : filter_linear, repeat_disable;
uniform sampler2D surface_atlas : filter_linear, repeat_disable;
uniform float grass_depth = 0.2;
uniform float snow_depth = 0.2;
uniform float seed_phase = 0.0;
uniform bool diagonal_edges = true;
uniform bool coverage_view = false;

varying flat vec4 sides;
varying flat vec4 corners;
varying flat float tile_variant;

void vertex() {
    // The local UV is 0–1 on each quad, so both triangles read the same donor codes.
    ivec2 tile = ivec2(round(VERTEX - UV));
    ivec2 row = ivec2(tile.x * 2, tile.y);
    sides = round(texelFetch(source_tiles, row, 0) * 255.0);
    corners = diagonal_edges ? round(texelFetch(source_tiles, row + ivec2(1, 0), 0) * 255.0) : vec4(0.0);
    tile_variant = mod(float(tile.x + tile.y * 3 + tile.x / 3 + tile.y / 3) + floor(seed_phase * 4.0), 4.0);
}

bool donor(float code, bool snow) {
    float slot = mod(code, 8.0);
    return snow ? slot >= 5.0 : slot >= 1.0 && slot < 5.0;
}

// Four crops per direction, each with a duplicate one-texel guard.
vec4 paint(bool snow, int direction, float along, float distance) {
    if (distance >= 0.28) return vec4(0.0);
    float row = float(direction / 2) + (snow ? 2.0 : 0.0);
    vec2 origin = vec2((4.0 * float(direction % 2) + tile_variant) * 130.0, row * 66.0);
    vec2 uv = vec2(along * 127.0, clamp(distance / 0.28, 0.0, 1.0) * 63.0);
    return texture(paint_atlas, (origin + vec2(1.5) + uv) / vec2(1040.0, 264.0));
}

vec3 ground_sample(float code, vec2 local) {
    float slot = mod(code, 8.0) - 1.0;
    vec2 origin = vec2(130.0 * slot + 1.5, 1.5);
    vec3 surface = texture(surface_atlas, (origin + local * 127.0) / vec2(780.0, 130.0)).rgb;
    return code >= 8.0 ? surface * vec3(0.91, 0.94, 0.90) : surface;
}

vec4 layer(float depth, bool snow, vec2 local) {
    if (depth <= 0.0) return vec4(0.0);
    // At 35% tuning the paint still reaches less than half a tile. Each quadrant has two possible sides.
    bool north = local.y < 0.5;
    bool west = local.x < 0.5;
    int vertical = north ? 0 : 2;
    int horizontal = west ? 3 : 1;
    float v = (north ? local.y : 1.0 - local.y) * 0.20 / depth;
    float h = (west ? local.x : 1.0 - local.x) * 0.20 / depth;
    float first = sides[vertical];
    float second = sides[horizontal];
    bool vertical_on = donor(first, snow);
    bool horizontal_on = donor(second, snow);
    vec4 art = vec4(0.0);
    float distance = 1.0;
    float weight = 1.0;

    if (vertical_on && horizontal_on) {
        // Bring the two scans to their shared endpoint in the turn. Interpolate one premultiplied edge.
        float reach = (1.0 - smoothstep(0.0, 0.095, abs(v - h))) *
            (1.0 - smoothstep(0.21, 0.275, max(v, h)));
        distance = min(v, h);
        float rounded = max(distance - reach * 0.025, 0.0);
        weight = mix(step(v, h), smoothstep(-0.06, 0.06, h - v),
            1.0 - smoothstep(0.22, 0.28, max(v, h)));
        vec4 a = paint(snow, vertical, mix(local.x, west ? 0.0 : 1.0, reach), rounded);
        vec4 b = paint(snow, horizontal, mix(local.y, north ? 0.0 : 1.0, reach), rounded);
        art = mix(b, a, weight);
    } else if (vertical_on) {
        distance = v;
        art = paint(snow, vertical, local.x, distance);
    } else if (horizontal_on) {
        first = second;
        distance = h;
        art = paint(snow, horizontal, local.y, distance);
    } else {
        int diagonal = north ? (west ? 3 : 0) : (west ? 2 : 1);
        first = corners[diagonal];
        distance = length(vec2(v, h));
        if (!donor(first, snow) || distance >= 0.28) return vec4(0.0);
        // Wrap the painted component around the vertex. Both axes land on its shared RGBA endpoint.
        float angle = atan(v, max(h, 0.00001)) * 0.63661977;
        float arc = sin(angle * 3.14159265);
        float along = 0.17 * arc;
        distance *= 1.0 + 0.10 * arc;
        vec4 a = paint(snow, vertical, along, distance);
        vec4 b = paint(snow, horizontal, along, distance);
        art = mix(a, b, smoothstep(0.35, 0.65, angle));
    }

    if (art.a <= 0.0) return vec4(0.0);
    if (coverage_view) return vec4(snow ? vec3(0.70, 0.54, 1.0) : vec3(0.15, 0.90, 0.44), art.a);
    vec3 color = art.rgb / art.a;
    // The donor base matches the exact edge pixels, and the painted rim owns the remaining strip.
    if (distance < 0.085) {
        vec3 attachment = ground_sample(first, local);
        if (weight < 1.0 && first != second) {
            attachment = mix(ground_sample(second, local), attachment, weight);
        }
        color = mix(attachment, color, smoothstep(0.01, 0.085, distance));
    }
    return vec4(color, art.a);
}

void fragment() {
    vec4 grass = layer(grass_depth, false, UV);
    vec4 snow = layer(snow_depth, true, UV);
    float shown_grass = grass.a * (1.0 - snow.a);
    float alpha = shown_grass + snow.a;
    if (alpha <= 0.0) discard;
    COLOR = vec4((snow.rgb * snow.a + grass.rgb * shown_grass) / alpha, alpha);
}
