shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

// The trees' trunks, roots and branches (Woods): photographed bark laid round them in metres, its colour wandering from tree
// to tree, with moss creeping up from the ground on the side away from the sun and along the tops of the roots.
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float tile = 1.4;
uniform vec3 tint : source_color = vec3(1.0);
uniform vec3 moss : source_color = vec3(0.3, 0.36, 0.14);
uniform float moss_share = 0.5;

varying vec3 at;
varying vec3 facing;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

float hash(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

void fragment() {
	vec2 uv = UV / tile;
	vec3 col = texture(albedo_tex, uv).rgb * tint;
	// One tree greyer, its neighbour browner.
	float tree = noise(at.xz * 0.31);
	col *= mix(vec3(0.82, 0.86, 0.9), vec3(1.22, 1.12, 1.0), tree);
	float rough_patch = noise(vec2(UV.x * 3.1, UV.y * 1.3) + at.xz * 0.5);
	float north = 0.5 + 0.5 * dot(facing, normalize(vec3(-0.35, 0.55, -0.75)));
	float growth = north * 0.8 + 0.5 * rough_patch - clamp(at.y * 0.09, 0.0, 0.5);
	float mossy = smoothstep(0.92 - 0.5 * moss_share, 1.12 - 0.35 * moss_share, growth) * moss_share;
	col = mix(col, moss * (0.65 + 0.9 * dot(col, vec3(1.2))), clamp(mossy, 0.0, 0.85));
	ALBEDO = col;
	NORMAL_MAP = texture(normal_tex, uv).xyz;
	NORMAL_MAP_DEPTH = 1.3;
	ROUGHNESS = 0.92;
	SPECULAR = 0.25;
}
