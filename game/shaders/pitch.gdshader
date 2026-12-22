shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://shaders/pitch.gdshaderinc"

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	grass_mean = max(textureLod(grass_tex, vec2(0.5), 20.0).rgb, vec3(0.01));
	worn_mean = max(textureLod(worn_tex, vec2(0.5), 20.0).rgb, vec3(0.01));
}

void fragment() {
	float bare;
	float line;
	ALBEDO = pitch_color(world_pos.xz, normalize(CAMERA_POSITION_WORLD - world_pos), bare, line);
	ROUGHNESS = roughness_base;
	SPECULAR = 0.25;
	if (has_grass_normal) {
		NORMAL_MAP = texture(grass_normal, world_pos.xz / grass_tile_m).rgb;
		NORMAL_MAP_DEPTH = mix(1.0, 0.45, bare) * (1.0 - 0.6 * line);
	}
}
