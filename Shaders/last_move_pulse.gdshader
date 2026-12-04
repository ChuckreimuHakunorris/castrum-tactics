shader_type canvas_item;
render_mode unshaded;

uniform vec4 opponent_color : source_color;
uniform float peak_opacity = 0.60;
uniform float period = 1.25;
uniform bool animated = true;

void fragment() {
    float strength = animated ? mix(0.25, 1.0, 0.5 + 0.5 * cos(TAU * TIME / period)) : 0.6;
    COLOR = vec4(opponent_color.rgb, texture(TEXTURE, UV).a * peak_opacity * strength);
}
