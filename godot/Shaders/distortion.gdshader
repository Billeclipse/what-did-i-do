// Dream distortion: wobble + colour shift + vignette, all scaled by Dream Tension (0..1).
shader_type canvas_item;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform float tension : hint_range(0.0, 1.0) = 0.0;

void fragment() {
	vec2 uv = SCREEN_UV;
	float wobble = tension * tension * 0.006;
	uv.x += sin(uv.y * 28.0 + TIME * 2.7) * wobble;
	uv.y += cos(uv.x * 22.0 + TIME * 2.1) * wobble;
	vec3 c = texture(screen_tex, uv).rgb;
	vec3 dreamy = vec3(dot(c, vec3(0.3, 0.59, 0.11))) * vec3(1.25, 0.7, 0.85);
	c = mix(c, dreamy, tension * 0.55);
	float d = distance(SCREEN_UV, vec2(0.5));
	c *= 1.0 - tension * smoothstep(0.35, 0.85, d) * 0.7;
	COLOR = vec4(c, 1.0);
}
