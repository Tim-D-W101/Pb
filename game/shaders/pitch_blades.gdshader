shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

// The pitch's blades of grass near the camera (game/world/PitchGround.cs): the pitch drawn again in a few sheets, one
// just over another, each showing only the blades that reach that high, so close to it has depth and edges that a photo
// on flat ground hasn't. One draw call; away from the camera the blades thin out and the ground is on its own.
#include "res://shaders/pitch.gdshaderinc"

uniform float sheets = 6.0;
uniform float blade_m = 0.03;
uniform float cell_m = 0.011;
uniform float reach_m = 9.0;

varying vec3 world_pos;
varying flat float level;

void vertex() {
	level = (float(INSTANCE_ID) + 1.0) / sheets;
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	grass_mean = max(textureLod(grass_tex, vec2(0.5), 20.0).rgb, vec3(0.01));
	worn_mean = max(textureLod(worn_tex, vec2(0.5), 20.0).rgb, vec3(0.01));
}

void fragment() {
	float away = distance(CAMERA_POSITION_WORLD, world_pos);
	float near = 1.0 - smoothstep(reach_m * 0.45, reach_m, away);
	if (near <= 0.0) {
		discard;
	}

	vec2 at = world_pos.xz;
	// Each blade leans the way its stripe was mown, more towards its tip.
	at.x -= level * level * blade_m * 0.5 * stripe_at(at);
	vec2 cell = floor(at / cell_m);
	vec2 middle = vec2(hash12(cell + 3.1), hash12(cell + 8.7)) * 0.6 + 0.2;
	float tall = (0.45 + 0.55 * hash12(cell)) * near;
	float off = distance(at / cell_m - cell, middle);
	if (off > 0.44 * (1.0 - level / max(tall, 0.001))) {
		discard; // most of a sheet is gaps: let those go before looking up the pitch's colour
	}

	float bare;
	float line;
	vec3 col = pitch_color(at, normalize(CAMERA_POSITION_WORLD - world_pos), bare, line);
	tall *= 1.0 - bare;
	if (off > 0.44 * (1.0 - level / max(tall, 0.001))) {
		discard;
	}

	// Dark down among them, bright at the tips.
	ALBEDO = col * mix(0.62, 1.28, level) * (0.86 + 0.28 * hash12(cell + 21.0));
	ROUGHNESS = roughness_base;
	SPECULAR = 0.3;
}
