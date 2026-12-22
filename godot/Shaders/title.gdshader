// The title painting: fills the screen without being stretched, drifts very slowly, and its lamp flickers a little.
// Done here and not with a moving node, because the project snaps 2D nodes to whole pixels and a slow drift would step.
shader_type canvas_item;

uniform vec2 view = vec2(1280.0, 720.0); // the size it is drawn at

// Which part is kept when the screen has another shape: a little left and up, for the counter and the dark wall.
const vec2 KEEP = vec2(0.3);
const float DRIFT = 0.04; // of the picture is spare, for the drift
const vec2 LAMP = vec2(0.154, 0.41);

void fragment() {
	vec2 art = 1.0 / TEXTURE_PIXEL_SIZE;
	vec2 whole = view / (art * max(view.x / art.x, view.y / art.y)); // the part of the picture that fits the screen
	vec2 shown = whole * (1.0 - DRIFT);
	vec2 drift = 0.5 + 0.5 * vec2(sin(TIME * TAU / 75.0), cos(TIME * TAU / 100.0)); // both divide the hour TIME wraps at
	vec2 at = KEEP * (1.0 - whole) + whole * DRIFT * drift + UV * shown;
	vec3 c = texture(TEXTURE, at).rgb;

	vec2 away = (at - LAMP) * vec2(art.x / art.y, 1.0);
	float flicker = 0.5 * sin(TIME * TAU * 1.1) * sin(TIME * TAU * 0.37) + 0.3 * sin(TIME * TAU * 2.9) * sin(TIME * TAU * 0.13);
	c *= 1.0 + 0.16 * flicker * exp(-dot(away, away) * 14.0);

	// The corner of the menu, darker still.
	c *= mix(1.0, 0.4, smoothstep(0.45, 0.05, UV.x) * smoothstep(0.5, 0.85, UV.y));
	COLOR = vec4(c, 1.0);
}
