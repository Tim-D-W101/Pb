// A sports pitch (game/world/PitchGround.cs): a photo of short grass brought to the pitch's own colour, mown in stripes
// across the field, worn to the soil where the mask says, its lines and start boxes painted on the blades. The mask
// (PitchPainter.cs): red how worn, green how far the nearest line is, blue and alpha the start boxes. Shared by the ground
// (pitch.gdshader) and the blades standing on it near the camera (pitch_blades.gdshader), so the two are the same grass.

uniform bool has_grass_tex = false;
uniform sampler2D grass_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool has_grass_normal = false;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform bool has_worn_tex = false;
uniform sampler2D worn_tex : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D mask : filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec4 grass_color : source_color = vec4(0.3, 0.5, 0.15, 1.0);
uniform vec4 worn_color : source_color = vec4(0.4, 0.33, 0.24, 1.0);
uniform float grass_tile_m = 2.0;
uniform float worn_tile_m = 3.0;
uniform float roughness_base = 0.95;
uniform vec2 mask_from;
uniform vec2 mask_size;
uniform float line_reach_m = 0.4;
uniform float line_half_m = 0.06;
uniform vec4 line_color : source_color = vec4(1.0);
uniform float stripe_m = 4.5;
uniform float stripe_contrast = 0.2;
uniform vec4 box_south : source_color = vec4(1.0, 0.4, 0.1, 1.0);
uniform vec4 box_north : source_color = vec4(0.1, 0.4, 0.9, 1.0);
uniform float box_paint = 0.5;

// The photos' own average colours (their smallest mipmaps, looked up in vertex()), to take them to the pitch's.
varying flat vec3 grass_mean;
varying flat vec3 worn_mean;

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash12(i), hash12(i + vec2(1.0, 0.0)), f.x), mix(hash12(i + vec2(0.0, 1.0)), hash12(i + vec2(1.0, 1.0)), f.x), f.y);
}

// +1 where the grass is mown away along x, −1 where it's mown back.
float stripe_at(vec2 at) {
	float band = at.y / stripe_m;
	float edge = fwidth(band) + 0.012;
	float t = abs(fract(band * 0.5) - 0.5) * 2.0;
	return smoothstep(0.5 - edge, 0.5 + edge, t) * 2.0 - 1.0;
}

// The pitch at a point on the plan, seen from to_eye; bare how far it's worn through, line how much line there is.
vec3 pitch_color(vec2 at, vec3 to_eye, out float bare, out float line) {
	vec2 uv = at / grass_tile_m;
	vec4 m = texture(mask, (at - mask_from) / mask_size);

	// The grass, at its own size and again larger and turned, so its repeat doesn't show across the field.
	vec3 blades = vec3(1.0);
	if (has_grass_tex) {
		vec2 turned = vec2(uv.x * 0.31 - uv.y * 0.21, uv.x * 0.21 + uv.y * 0.31) + 0.37;
		blades = mix(texture(grass_tex, uv).rgb, texture(grass_tex, turned).rgb, 0.35) / grass_mean;
	}

	// Broad patches a touch yellower and greener, as any lawn has.
	float broad = noise(at * 0.23) * 0.6 + noise(at * 0.9 + 9.0) * 0.4;
	vec3 grass = grass_color.rgb * blades * mix(vec3(0.9, 0.97, 0.9), vec3(1.12, 1.04, 0.95), broad);

	// Mown up and down in stripes across the field: the blades of one lie away from you and catch the light, the next's lie
	// towards you and show their shade; more so looking along them than over them.
	float stripe = stripe_at(at);
	grass *= 1.0 + stripe * stripe_contrast * (0.8 + 0.35 * to_eye.x * stripe);

	// Worn through: the grass thins, then goes, by its own light and dark, so the soil shows between the tufts first.
	float tuft = clamp(dot(blades, vec3(0.333)), 0.0, 2.0) * 0.5;
	bare = smoothstep(0.34, 0.62, m.r + (0.5 - tuft) * 0.55 + (noise(at * 11.0) - 0.5) * 0.16);
	vec3 soil = worn_color.rgb;
	if (has_worn_tex) {
		soil *= mix(vec3(1.0), texture(worn_tex, at / worn_tile_m).rgb / worn_mean, 0.8);
	}

	grass = mix(grass, grass * vec3(1.1, 0.98, 0.72), smoothstep(0.08, 0.4, m.r));
	vec3 col = mix(grass, soil, bare);

	// The start boxes sprayed in their side's colour, and the lines over all: on the tips of the blades, thinner where worn.
	float shade = clamp(tuft * 1.5 + 0.25, 0.4, 1.25);
	float takes = 1.0 - 0.75 * bare;
	col = mix(col, box_south.rgb * shade, m.b * box_paint * takes);
	col = mix(col, box_north.rgb * shade, m.a * box_paint * takes);
	float away = m.g * line_reach_m;
	float px = max(fwidth(at.x) + fwidth(at.y), 0.004) * 0.5;
	line = (1.0 - smoothstep(line_half_m - px, line_half_m + px, away)) * step(m.g, 0.99);
	line *= 0.94 - 0.55 * bare - 0.22 * smoothstep(0.62, 0.9, noise(at * 6.0));
	line = clamp(line, 0.0, 1.0);
	return mix(col, line_color.rgb * clamp(shade + 0.12, 0.6, 1.08), line);
}
