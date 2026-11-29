shader_type canvas_item;

uniform sampler2D piece_art : filter_linear, repeat_disable;
uniform vec2 piece_size;
uniform float overlap_opacity = 0.5;
varying vec2 board_position;

void vertex() {
    board_position = VERTEX;
}

void fragment() {
    // Geometry is clipped to the centered piece quad. Its texture alpha supplies the exact silhouette.
    vec2 piece_uv = (fract(board_position) - 0.5) / piece_size + 0.5;
    COLOR.a *= overlap_opacity * texture(piece_art, piece_uv).a;
}
