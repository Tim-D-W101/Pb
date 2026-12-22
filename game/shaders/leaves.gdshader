// Leafy boughs on the trees and hedges (Woods, Hedges): cards, each one cell of a picture of four (instance custom data: xyz =
// the crown's outward normal here, w = cell), tinted per bough (instance colour). Alpha-cut, two-sided, lit as if the crown
// were round so the boughs shade together, light coming through from behind, and swaying in a slow gusting wind.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx, world_vertex_coords;

uniform sampler2D atlas : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float cells = 4.0;
uniform float sway = 0.12;
// How much bigger each bough is drawn, where a preset draws fewer of them.
uniform float fill = 1.0;
// For the cards that only cast the crowns' shadows: the share of them left open, in holes between the leaves, for the sun to
// come through in flecks (0 for the boughs themselves).
uniform float dapple = 0.0;

varying vec3 crown_normal;
varying flat float cell;
varying vec2 across;

void vertex() {
	crown_normal = INSTANCE_CUSTOM.xyz;
	cell = INSTANCE_CUSTOM.w;
	vec3 origin = MODEL_MATRIX[3].xyz;
	VERTEX = origin + (VERTEX - origin) * fill;
	across = VERTEX.xz;
	float phase = dot(origin.xz, vec2(0.13, 0.09));
	float gust = 0.55 + 0.45 * sin(TIME * 0.45 + origin.x * 0.02 + origin.z * 0.015);
	vec3 wave = vec3(sin(TIME * 1.6 + phase), 0.35 * sin(TIME * 2.3 + phase * 1.7), cos(TIME * 1.3 + phase * 1.3));
	// The bough's tip moves more than its foot.
	VERTEX += wave * sway * gust * (0.6 + 0.4 * (1.0 - UV.y));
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
	// A shadow card is as big as the crown: it holds the bough a few times over, so its leaves stay leaves.
	vec2 card = dapple > 0.0 ? fract(UV * 2.6) : UV;
	vec2 uv = vec2((cell + clamp(card.x, 0.004, 0.996)) / cells, card.y);
	vec4 c = texture(atlas, uv);
	ALBEDO = c.rgb * COLOR.rgb;
	// Leaves fade out in the smaller mipmaps: cut looser the smaller the bough is drawn, so a far crown stays as full.
	vec2 texels = uv * vec2(textureSize(atlas, 0));
	float lod = max(0.0, 0.5 * log2(max(dot(dFdx(texels), dFdx(texels)), dot(dFdy(texels), dFdy(texels)))));
	ALPHA = clamp(c.a * (1.0 + 0.22 * lod), 0.0, 1.0);
	if (dapple > 0.0 && noise(across * 1.9) * 0.6 + noise(across * 5.3) * 0.4 < dapple) {
		ALPHA = 0.0;
	}
	ALPHA_SCISSOR_THRESHOLD = 0.45;
	// The picture's own light and dark tips the leaves this way and that a little, so a crown isn't one smooth ball.
	// Leant towards the sky all round: its light comes down through the leaves, so a crown isn't black from below.
	vec3 up = normalize(crown_normal + vec3(0.0, 0.7, 0.0));
	NORMAL = normalize((VIEW_MATRIX * vec4(up, 0.0)).xyz);
	ROUGHNESS = 0.75;
	SPECULAR = 0.12;
	BACKLIGHT = ALBEDO * vec3(0.75, 0.8, 0.35);
}
