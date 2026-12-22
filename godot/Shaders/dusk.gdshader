// Dream at dusk (design-art option A, G3): the map drawn so far is lit by max(ambient, cone light), never brighter than
// the cap. The light mask is the Projections' cone polygons drawn into a viewport brightest-last, so overlapping cones
// take the brighter one (a max), never a sum: no burn-out to white. The ambient is the layer's mood tint and never drops
// below ~45 % brightness, so walls, furniture, doors and the counter always read. People are drawn after this node.
shader_type canvas_item;

uniform sampler2D screen_tex : hint_screen_texture, filter_nearest;
uniform sampler2D light_tex : filter_linear;
uniform vec3 ambient = vec3(0.6, 0.5, 0.42);
// 0 = full colour; 1 = grey except reds (layer 3 keeps its red accents).
uniform float desaturate : hint_range(0.0, 1.0) = 0.0;
uniform float cap = 0.95;

void fragment() {
	vec3 light = min(max(ambient, texture(light_tex, SCREEN_UV).rgb), vec3(cap));
	vec3 c = texture(screen_tex, SCREEN_UV).rgb * light;
	// Greyed after lighting, so warm lamplight turns grey too (else the deeper layers' hue shift turns it pink).
	float grey = dot(c, vec3(0.3, 0.59, 0.11));
	float red = smoothstep(0.35, 0.5, (c.r - max(c.g, c.b)) / max(c.r, 0.001));
	COLOR = vec4(mix(c, vec3(grey), desaturate * (1.0 - red)), 1.0);
}
