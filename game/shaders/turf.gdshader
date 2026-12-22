shader_type spatial;
render_mode cull_disabled, world_vertex_coords;

// Blades of grass underfoot (Turf.cs): tufts laid out in squares that follow the camera. A plan of the place says how thick,
// how tall and how dry the turf is at each tuft's root; the rolling ground's heights stand it on the ground; its colour is the
// ground's own there (ground_tone.gdshaderinc). Tufts thin out with distance, each by its place in the deal, and those left
// widen to make up for them. Lit like the ground under them, a little light coming through from behind.
#include "res://shaders/ground_tone.gdshaderinc"

uniform sampler2D plan : filter_linear, repeat_disable;
uniform vec2 plan_from;
uniform vec2 plan_size = vec2(1.0);
uniform sampler2D heights : filter_linear, repeat_disable, hint_default_black;
uniform vec2 heights_from;
uniform vec2 heights_size = vec2(1.0);
// The shortest and tallest a tuft stands (m) on ground of the usual height, and a blade's width near the eye (m).
uniform vec2 height = vec2(0.07, 0.2);
uniform float blade_width = 0.006;
// The turf's colour where it's lush and where it's dry; how dark a blade is at its root and how light at its tip.
uniform vec3 lush : source_color = vec3(0.37, 0.42, 0.18);
uniform vec3 straw : source_color = vec3(0.6, 0.55, 0.36);
uniform float root_shade = 0.55;
uniform float tip_light = 1.3;
// The turf is taller and thicker in clumps about this big (m).
uniform float clump_size = 1.6;
// Drawn this far; as thick as it gets to here, thinning beyond.
uniform float draw_distance = 35.0;
uniform float thick_to = 9.0;
uniform float sway = 0.03;
uniform float wind_speed = 1.4;
uniform float gust_size = 12.0;
uniform vec2 wind_dir = vec2(0.82, 0.57);
// People pushing through, as the weeds have them (WeedField.Follow).
uniform vec4 pushers[32];
uniform int pusher_count = 0;
uniform float push_reach = 0.7;

varying vec3 v_color;
varying float v_up;

void vertex() {
	vec3 root = MODEL_MATRIX[3].xyz;
	vec3 blade = VERTEX - root;
	vec3 face = NORMAL;
	vec3 there = textureLod(plan, (root.xz - plan_from) / plan_size, 0.0).rgb;
	vec2 at = (root.xz - heights_from) / heights_size;
	bool on_ground = all(greaterThan(at, vec2(0.0))) && all(lessThan(at, vec2(1.0)));
	root.y = (on_ground ? textureLod(heights, at, 0.0).r : 0.0) - 0.012;
	float d = distance(root, CAMERA_POSITION_WORLD);

	// Its turn to go with distance, or for want of cover: the last of each grows in or sinks away over a little way.
	float share = d <= thick_to ? 1.0 : pow(thick_to / d, 1.35);
	float clump = tone_noise(root.xz / clump_size) * 0.65 + tone_noise(root.xz * 2.7 / clump_size + vec2(13.0, 7.0)) * 0.35;
	float cover = there.r * mix(0.62, 1.25, clump);
	float stand = smoothstep(0.0, 0.12, share - INSTANCE_CUSTOM.x + 0.02) * smoothstep(0.0, 0.12, cover - INSTANCE_CUSTOM.y * 0.98) *
		(1.0 - smoothstep(draw_distance * 0.78, draw_distance, d));
	if (stand <= 0.0) {
		VERTEX = vec3(root.x, root.y - 0.05, root.z);
	} else {
		float up = clamp(UV.y, 0.0, 1.0);
		float tall = mix(height.x, height.y, clamp(clump * 1.3 - 0.15, 0.0, 1.0) * mix(0.55, 1.0, INSTANCE_CUSTOM.z)) * there.g * 2.0 * stand;
		// Every blade's own reach: a tuft spreads about as wide as it's tall.
		vec3 offset = vec3(blade.x * tall * 0.85, blade.y * tall, blade.z * tall * 0.85);
		// A blade is never thinner than a pixel or so, and makes up for the tufts that have gone.
		float wide = blade_width * max(1.0, d / 3.2) * mix(0.8, 1.25, INSTANCE_CUSTOM.w) * (1.0 - 0.35 * up);
		offset += face * (UV.x * wide * 0.5);
		float phase = dot(root.xz, vec2(0.37, 0.23)) + INSTANCE_CUSTOM.w * 2.0;
		float gust = 0.55 + 0.45 * sin(TIME * 0.31 + dot(root.xz, wind_dir) / gust_size);
		float s = (sin(TIME * wind_speed * 1.3 + phase) * 0.6 + sin(TIME * wind_speed * 2.9 + phase * 1.9) * 0.25 + 0.4) * gust;
		float bend = up * up;
		offset.xz += wind_dir * (s * sway * bend * clamp(tall / height.y, 0.3, 1.5));
		vec2 shove = vec2(0.0);
		float flatten = 0.0;
		for (int i = 0; i < pusher_count; i++) {
			vec4 p = pushers[i];
			vec2 away = root.xz - p.xz;
			float r = length(away);
			if (r < push_reach && abs(root.y - p.y) < 0.8) {
				float k = 1.0 - r / push_reach;
				k *= k * p.w;
				shove += (r > 0.001 ? away / r : vec2(0.7071)) * k;
				flatten = max(flatten, k);
			}
		}
		offset.xz += shove * tall * 0.9 * bend;
		offset.y *= 1.0 - 0.7 * flatten;
		VERTEX = root + offset;
	}

	// The ground's colour here: its own mix of lush and dry, wandering as the ground's does.
	vec3 turf = mix(lush, straw, there.b) * turf_tone(root.xz);
	// Blades differ: some yellower, some darker. Further off they settle to the ground's own colour.
	float near = 1.0 - smoothstep(4.0, draw_distance * 0.8, d);
	vec3 own = mix(vec3(0.74, 0.84, 0.74), vec3(1.32, 1.18, 0.9), COLOR.r) * mix(0.86, 1.16, COLOR.g);
	turf *= mix(vec3(1.0), own, 0.35 + 0.65 * near);
	v_color = turf * mix(mix(0.86, root_shade, near), mix(1.12, tip_light, near), clamp(UV.y, 0.0, 1.0));
	v_up = clamp(UV.y, 0.0, 1.0);
	NORMAL = normalize(vec3(0.0, 1.0, 0.0) + face.zyx * vec3(-1.0, 0.0, 1.0) * 0.22);
}

void fragment() {
	ALBEDO = v_color;
	ROUGHNESS = 0.8;
	SPECULAR = 0.25 * v_up;
	BACKLIGHT = v_color * (0.45 * v_up);
	// Both sides of a blade are lit as the ground is.
	NORMAL = normalize(FRONT_FACING ? NORMAL : -NORMAL);
}
