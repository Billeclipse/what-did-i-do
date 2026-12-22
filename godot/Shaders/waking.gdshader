// The ending: the picture of the dream breaks into blocks that drift upwards, first at the top, while the light behind
// them turns from the third layer's grey through the second's blue and the first's dusk into morning.
shader_type canvas_item;

uniform sampler2D screen_tex : hint_screen_texture, filter_nearest;
uniform float rise : hint_range(0.0, 1.0) = 0.0; // 0 = the dream still whole, 1 = morning

const float ROWS = 22.0;

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

// The light at height h: 0 = third layer, 1 = second, 2 = first, 3 = morning.
vec3 daylight(float h) {
	vec3 c = mix(vec3(0.17, 0.12, 0.14), vec3(0.13, 0.19, 0.36), smoothstep(0.3, 1.0, h));
	c = mix(c, vec3(0.62, 0.38, 0.27), smoothstep(1.2, 2.0, h));
	return mix(c, vec3(0.98, 0.93, 0.82), smoothstep(2.1, 3.0, h));
}

void fragment() {
	float cell = 1.0 / SCREEN_PIXEL_SIZE.y / ROWS;
	vec2 at = SCREEN_UV / SCREEN_PIXEL_SIZE / cell; // in blocks
	float h = rise * 3.0 + (1.0 - SCREEN_UV.y) * 0.5 * rise * (1.0 - rise) * 4.0;
	vec3 behind = daylight(h);
	// Specks falling past: the way up.
	vec2 speck = floor(vec2(at.x * 2.0, at.y * 2.0 - rise * 90.0));
	behind *= 1.0 + 0.12 * step(0.94, hash(speck)) * (1.0 - rise);
	vec3 c = behind;
	float column = floor(at.x);
	for (float k = 0.0; k < ROWS; k += 1.0) {
		vec2 block = vec2(column, floor(at.y) + k);
		if (block.y >= ROWS) break;
		float start = block.y / ROWS * 0.35 + hash(block) * 0.2;
		float age = clamp((rise - start) / 0.4, 0.0, 1.0);
		float up = age * age * ROWS * 1.1;
		vec2 inside = vec2(at.x - column, at.y + up - block.y); // 0..1 within the block when it covers this pixel
		float shrink = age * 0.35;
		if (inside.y < shrink || inside.y >= 1.0 - shrink || inside.x < shrink || inside.x >= 1.0 - shrink) continue;
		vec3 piece = texture(screen_tex, (block + inside) * cell * SCREEN_PIXEL_SIZE).rgb;
		c = mix(piece * mix(vec3(1.0), behind * 1.7, min(1.0, rise * 3.0)), behind, age * age);
	}
	COLOR = vec4(c, 1.0);
}
