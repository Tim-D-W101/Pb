shader_type spatial;
render_mode cull_back, shadows_disabled;

// The country round a place, rising into low hills (Horizon): fields of different greens and straw divided by dark hedges,
// with woods over the tops. Only ever seen from a few hundred metres off.
#include "res://shaders/ground_tone.gdshaderinc"

uniform vec3 field_a : source_color = vec3(0.4, 0.46, 0.22);
uniform vec3 field_b : source_color = vec3(0.47, 0.5, 0.25);
uniform vec3 field_c : source_color = vec3(0.6, 0.56, 0.34);
uniform vec3 woods : source_color = vec3(0.2, 0.26, 0.14);
uniform float field_size = 130.0;
uniform float wood_share = 0.35;

varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// Fields: a turned grid, its lines wandering, every other row shifted.
	vec2 p = mat2(vec2(0.92, 0.39), vec2(-0.39, 0.92)) * at.xz / field_size;
	p += 0.22 * vec2(tone_noise(at.xz * 0.006), tone_noise(at.xz * 0.006 + vec2(31.0, 7.0)));
	p.x += 0.43 * mod(floor(p.y), 2.0);
	vec2 cell = floor(p), in_cell = fract(p);
	float kind = tone_hash(cell + vec2(3.0, 11.0));
	vec3 col = kind < 0.45 ? field_a : (kind < 0.78 ? field_b : field_c);
	col *= 0.86 + 0.28 * tone_hash(cell + vec2(51.0, 4.0));
	col *= 0.9 + 0.2 * tone_noise(at.xz * 0.03);
	vec2 side = min(in_cell, 1.0 - in_cell);
	vec2 soft = fwidth(p);
	float hedge = 1.0 - smoothstep(0.012, 0.03 + max(soft.x, soft.y), min(side.x, side.y));
	float wooded = smoothstep(1.0 - wood_share, 1.04 - wood_share, tone_noise(at.xz * 0.0045 + vec2(17.0, 9.0)) * 0.7 + tone_noise(at.xz * 0.02) * 0.3 + at.y * 0.002);
	col = mix(col, woods * (0.8 + 0.4 * tone_noise(at.xz * 0.12)), clamp(hedge * 0.8 + wooded, 0.0, 1.0));
	ALBEDO = col;
	ROUGHNESS = 1.0;
	SPECULAR = 0.05;
}
