shader_type spatial;
// The vehicles built by script (tools/art/vehicles): one picture for the whole of each, painted near white wherever its own
// paint goes (masks' red), so each buggy or wagon has a colour of its own (paint). The vertex colour picks out its lamps
// (red the headlamps, green the tail lamps) and, where it has no blue, the discs that show its number: a row of numbers
// runs along the picture's top, and number says how many places along. (Colours and numbers are uniforms, a material each:
// Compatibility has too few instance uniforms to spend on them.)

uniform vec3 paint : source_color = vec3(1.0);
uniform float number = 0.0;
// How brightly the lamps glow (1 is white paper in the sun).
uniform float head_lamps = 0.0;
uniform float tail_lamps = 0.0;
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap, repeat_disable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap, repeat_disable;
uniform sampler2D masks_tex : hint_default_white, filter_linear_mipmap, repeat_disable;
#else
uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D masks_tex : hint_default_white, filter_linear_mipmap_anisotropic, repeat_disable;
#endif

const float PLACES = 16.0; // numbers along the picture's top row (kit.py, TILES)

varying flat vec2 lamps;

void vertex() {
	lamps = COLOR.rg;
	if (COLOR.b < 0.5) {
		UV.x += number / PLACES;
	}
}

void fragment() {
	vec3 look = texture(albedo_tex, UV).rgb;
	vec3 masks = texture(masks_tex, UV).rgb;
	// Red is 1 - the root of what covers its own paint (paint.py says why).
	float covered = (1.0 - masks.r) * (1.0 - masks.r);
	ALBEDO = look * mix(paint, vec3(1.0), covered);
	ROUGHNESS = masks.g;
	METALLIC = masks.b;
	NORMAL_MAP = texture(normal_tex, UV).rgb;
	EMISSION = look * (lamps.x * head_lamps + lamps.y * tail_lamps);
}
