// People palette swap and outline silhouette (design-art G2; the Stop Playing GOD! villager shader's method).
// One canvas item draws every walker, so the per-person look cannot be a uniform: the draw call's modulate colour
// carries a CODE, decoded here (PeopleView.Code writes it):
//   r = (hair + 16 * body) / 255   body: the RPG Urban Pack walker 0-5, hair: index into hair[]
//   g = clothes / 255              index into clothes[]
//   b = mode / 255                 0 recolour, 1 plain (the player), 2 silhouette (outline colour),
//                                  3 silhouette (crowd outline colour: a Projection's pale rim on the dusk)
//   a = alpha
// Skin, eyes and the dark outline are never changed; only each walker's own hair and top colours are swapped.
shader_type canvas_item;

uniform vec3 hair[8];
uniform vec3 clothes[16];
uniform vec3 outline_colour = vec3(1.0);
uniform vec3 crowd_outline = vec3(0.72, 0.76, 0.86);

varying vec4 code;

void vertex() {
	code = COLOR;
	COLOR = vec4(1.0);
}

bool near(vec3 a, vec3 b) {
	return distance(a, b) < 0.02;
}

vec3 hex(int h) {
	return vec3(float((h >> 16) & 255), float((h >> 8) & 255), float(h & 255)) / 255.0;
}

float luma(vec3 c) {
	return dot(c, vec3(0.299, 0.587, 0.114));
}

// The new colour keeps the source pixel's light and shade relative to the walker's lighter tone.
vec3 shaded(vec3 target, vec3 source, vec3 reference) {
	return clamp(target * (luma(source) / luma(reference)), 0.0, 1.0);
}

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	int r = int(round(code.r * 255.0));
	int body = r / 16;
	int hair_index = clamp(r - body * 16, 0, 7);
	int clothes_index = clamp(int(round(code.g * 255.0)), 0, 15);
	int mode = int(round(code.b * 255.0));
	float alpha = tex.a * code.a;
	if (mode == 2) {
		COLOR = vec4(outline_colour, alpha);
	} else if (mode == 3) {
		COLOR = vec4(crowd_outline, alpha);
	} else if (mode == 1) {
		COLOR = vec4(tex.rgb, alpha);
	} else {
		float row = mod(floor(UV.y / TEXTURE_PIXEL_SIZE.y), 16.0);
		vec3 c = tex.rgb;
		// Per walker: the top's light / dark tone, the hair's tones and the lowest row hair reaches (shoes share them).
		vec3 top_light = hex(0x42a379); vec3 top_dark = hex(0x369069); vec3 top_extra = vec3(-1.0);
		vec3 hair_light = vec3(-1.0); vec3 hair_mid = vec3(-1.0); vec3 hair_dark = vec3(-1.0);
		float hair_rows = -1.0;
		if (body == 0) { hair_light = hex(0xdc8652); hair_dark = hex(0xc57652); hair_rows = 8.0; }
		else if (body == 1) { top_light = hex(0xc2504d); top_dark = hex(0xa54240); hair_light = hex(0xdc8652); hair_dark = hex(0xc57652); hair_rows = 12.0; }
		else if (body == 2) { top_light = hex(0xaaaeba); top_dark = hex(0x898ca6); }
		else if (body == 3) { top_light = hex(0x918eb9); top_dark = hex(0x7a77a4); top_extra = hex(0xa19dcc); }
		else if (body == 4) { top_light = hex(0xaaa8bd); top_dark = hex(0x898ca6); }
		else { top_light = hex(0xc77b47); top_dark = hex(0xa9673b); hair_light = hex(0x60605a); hair_mid = hex(0x50504a); hair_dark = hex(0x373733); hair_rows = 11.0; }
		if (near(c, top_light) || near(c, top_dark) || near(c, top_extra)) {
			c = shaded(clothes[clothes_index], c, top_light);
		} else if (row <= hair_rows && (near(c, hair_light) || near(c, hair_mid) || near(c, hair_dark))) {
			c = shaded(hair[hair_index], c, hair_light);
		}
		COLOR = vec4(c, alpha);
	}
}
