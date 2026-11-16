// Dream distortion: wobble + colour shift + vignette, scaled by Dream Tension (0..1), on top of what the layer itself
// brings: a constant strangeness (depth, 0..1) and a rotated palette (hue_shift, in turns). Layer 1 has neither.
shader_type canvas_item;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform float tension : hint_range(0.0, 1.0) = 0.0;
uniform float depth : hint_range(0.0, 1.0) = 0.0;
uniform float hue_shift : hint_range(-0.5, 0.5) = 0.0;

// Rotates a colour around the grey axis (hue rotation that keeps brightness).
vec3 rotate_hue(vec3 c, float turns) {
	float a = turns * 6.28318530718;
	vec3 k = vec3(0.57735026919);
	float ca = cos(a);
	return c * ca + cross(k, c) * sin(a) + k * dot(k, c) * (1.0 - ca);
}

void fragment() {
	vec2 uv = SCREEN_UV;
	float wobble = (tension * tension + depth * 0.35) * 0.006;
	float slow = 1.0 - depth * 0.45; // deeper layers sway more slowly, like something breathing
	uv.x += sin(uv.y * 28.0 + TIME * 2.7 * slow) * wobble;
	uv.y += cos(uv.x * 22.0 + TIME * 2.1 * slow) * wobble;
	vec3 c = texture(screen_tex, uv).rgb;
	// Strongly saturated colours are signals (the Projections' moods, suspicion arcs, noticed rings): they keep their
	// hue at any depth, or "friendly" would drift towards "uneasy". Only the muted world palette turns.
	float hi = max(c.r, max(c.g, c.b));
	float lo = min(c.r, min(c.g, c.b));
	float signal = smoothstep(0.5, 0.62, (hi - lo) / max(hi, 0.001));
	c = mix(rotate_hue(c, hue_shift), c, signal);
	vec3 grey = vec3(dot(c, vec3(0.3, 0.59, 0.11)));
	c = mix(c, grey, depth * 0.25 * (1.0 - signal));
	vec3 dreamy = grey * vec3(1.25, 0.7, 0.85);
	c = mix(c, dreamy, tension * 0.55);
	float d = distance(SCREEN_UV, vec2(0.5));
	c *= 1.0 - max(tension, depth * 0.45) * smoothstep(0.35, 0.85, d) * 0.7;
	COLOR = vec4(c, 1.0);
}
