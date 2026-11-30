shader_type canvas_item;

uniform sampler2D piece_art : filter_linear, repeat_disable;
uniform vec2 piece_size;
uniform float railing_height;
uniform float overlap_opacity = 0.5;

void fragment() {
    // Map the railing strip into the same unit tile and centered quad used by the piece sprite.
    vec2 tile_position = vec2(UV.x, 1.0 - railing_height + UV.y * railing_height);
    vec2 piece_uv = (tile_position - 0.5) / piece_size + 0.5;
    if (all(greaterThanEqual(piece_uv, vec2(0.0))) && all(lessThanEqual(piece_uv, vec2(1.0)))) {
        COLOR.a *= mix(1.0, overlap_opacity, texture(piece_art, piece_uv).a);
    }
}
