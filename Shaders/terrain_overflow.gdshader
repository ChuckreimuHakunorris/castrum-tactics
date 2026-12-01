shader_type canvas_item;
render_mode unshaded;

uniform sampler2D source_tiles : filter_nearest, repeat_disable;
uniform sampler2D edge_profiles : filter_linear, repeat_disable;
uniform sampler2D surface_atlas : filter_linear, repeat_disable;
uniform float grass_depth = 0.2;
uniform float snow_depth = 0.2;
uniform float seed_phase = 0.0;
uniform bool diagonal_edges = true;
uniform bool coverage_view = false;

varying flat vec4 sides;
varying flat vec4 corners;
varying vec2 board_point;

void vertex() {
    // The local UV is 0–1 on each quad, so both triangles read the same donor codes.
    ivec2 tile = ivec2(round(VERTEX - UV));
    ivec2 row = ivec2(tile.x * 2, tile.y);
    sides = round(texelFetch(source_tiles, row, 0) * 255.0);
    corners = diagonal_edges ? round(texelFetch(source_tiles, row + ivec2(1, 0), 0) * 255.0) : vec4(0.0);
    board_point = VERTEX;
}

vec4 distances_for(vec4 distance_to, vec4 codes, bool snow) {
    vec4 slot = mod(codes, 8.0);
    vec4 layer = snow ? step(vec4(5.0), slot) : step(vec4(1.0), slot) * (1.0 - step(vec4(5.0), slot));
    return mix(vec4(2.0), distance_to, layer);
}

float min4(vec4 d) {
    return min(min(d.x, d.y), min(d.z, d.w));
}

float relaxed_corner(float a, float b, float radius) {
    float join = max(radius - abs(a - b), 0.0) / radius;
    return min(a, b) - join * join * (0.25 * radius);
}

float extent(float depth, bool snow, vec2 point) {
    float row = snow ? 0.75 : 0.25;
    // Tile-independent coordinates let the outline run across receiver seams and rotate through turns.
    vec2 p = point + vec2(seed_phase, -seed_phase);
    float phase = dot(p, vec2(0.19, -0.23)) + 0.09 * sin(dot(p, vec2(0.63, 0.51)));
    float broad = texture(edge_profiles, vec2(fract(phase), row)).r;
    float detail = texture(edge_profiles, vec2(fract(dot(p, vec2(1.63, 1.21))), row)).r;
    return depth * (0.55 + 0.44 * broad + (snow ? 0.04 : 0.09) * (detail - 0.5));
}

vec3 ground_sample(float code, vec2 local) {
    float slot = mod(code, 8.0) - 1.0;
    vec2 origin = vec2(130.0 * slot + 1.5, 1.5);
    vec3 surface = texture(surface_atlas, (origin + local * 127.0) / vec2(780.0, 130.0)).rgb;
    return code >= 8.0 ? surface * vec3(0.91, 0.94, 0.90) : surface;
}

vec4 layer(float depth, bool snow, vec2 local, vec2 point) {
    if (depth <= 0.0) return vec4(0.0);
    vec4 edge = vec4(local.y, 1.0 - local.x, 1.0 - local.y, local.x);
    vec4 adjacent = edge.yzwx;
    vec4 card = distances_for(edge, sides, snow);
    vec4 corner = distances_for(sqrt(edge * edge + adjacent * adjacent), corners, snow);
    float distance_to = min(min4(card), min4(corner));
    // Soften the exposed contour while keeping the attachment opaque, even at shallow depths.
    float feather = min(0.020, depth * 0.34);
    if (distance_to > depth * 1.19 + feather) return vec4(0.0);

    // Only adjacent sides round a concave join. Opposite strips remain independent.
    float radius = depth * 0.54;
    float joined = min(min(relaxed_corner(card.x, card.y, radius), relaxed_corner(card.y, card.z, radius)),
        min(relaxed_corner(card.z, card.w, radius), relaxed_corner(card.w, card.x, radius)));
    distance_to = min(distance_to, joined);
    float edge_at = extent(depth, snow, point);
    float alpha = 1.0 - smoothstep(edge_at - feather, edge_at + feather, distance_to);
    if (alpha <= 0.0) return vec4(0.0);
    if (coverage_view) return vec4(snow ? vec3(0.70, 0.54, 1.0) : vec3(0.15, 0.90, 0.44), alpha);

    // Blend only donors of the same family near their equal-distance line.
    float best = 2.0;
    float next = 2.0;
    float first_code = 0.0;
    float next_code = 0.0;
    for (int i = 0; i < 8; i++) {
        float distance_candidate = i < 4 ? card[i] : corner[i - 4];
        float code = i < 4 ? sides[i] : corners[i - 4];
        if (distance_candidate < best) {
            next = best;
            next_code = first_code;
            best = distance_candidate;
            first_code = code;
        } else if (distance_candidate < next) {
            next = distance_candidate;
            next_code = code;
        }
    }
    vec3 result = ground_sample(first_code, local);
    if (next - best < 0.055 && next_code != first_code) {
        vec3 other = ground_sample(next_code, local);
        result = mix(result, other, 0.5 * (1.0 - smoothstep(0.0, 0.055, next - best)));
    }
    return vec4(result, alpha);
}

void fragment() {
    vec4 grass = layer(grass_depth, false, UV, board_point);
    vec4 snow = layer(snow_depth, true, UV, board_point);
    float shown_grass = grass.a * (1.0 - snow.a);
    float alpha = shown_grass + snow.a;
    if (alpha <= 0.0) discard;
    COLOR = vec4((snow.rgb * snow.a + grass.rgb * shown_grass) / alpha, alpha);
}
