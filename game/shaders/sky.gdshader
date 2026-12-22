// The sky (Atmosphere): blue overhead paling towards the horizon, the sun and the glow round it, and a faint, still
// layer of high cloud painted once. The drifting clouds are drawn over it (CloudDeck). Below the horizon it's the haze's
// colour, so the far edge of the ground goes into it, and darker straight down, for the light coming up off the ground.
// The shade's light and the reflections are taken from it once, when it's set.
shader_type sky;
render_mode use_debanding;

uniform vec3 top_color : source_color = vec3(0.2, 0.42, 0.75);
uniform vec3 horizon_color : source_color = vec3(0.75, 0.85, 0.95);
uniform vec3 haze_color : source_color = vec3(0.75, 0.82, 0.9);
uniform vec3 ground_color : source_color = vec3(0.3, 0.28, 0.24);
uniform float curve = 0.2;
uniform float energy = 1.0;
uniform vec3 sun_dir = vec3(0.0, 1.0, 0.0);
uniform vec3 sun_color : source_color = vec3(1.0, 0.95, 0.85);
uniform float sun_energy = 2.0;
// Cosine of half the disc's width.
uniform float disc = 0.9999;
uniform float glow_reach = 0.4;
uniform float glow_strength = 0.6;
uniform sampler2D high_cloud : filter_linear, repeat_enable, hint_default_transparent;
uniform float high_strength = 0.3;

void sky() {
	float up = EYEDIR.y;
	// The pale band by the horizon, by how much air is looked through.
	float t = 1.0 - pow(1.0 - clamp(up, 0.0, 1.0), 1.0 / curve);
	vec3 sky_color = mix(horizon_color, top_color, t);
	float facing = dot(EYEDIR, sun_dir);
	float angle = acos(clamp(facing, -1.0, 1.0));
	// A wide, soft brightening towards the sun and a tighter one round it.
	float wide = exp(-angle / glow_reach * 2.2);
	float tight = exp(-angle / glow_reach * 9.0);
	sky_color += sun_color * (wide * 0.35 + tight * 0.9) * glow_strength;
	float cloud = texture(high_cloud, SKY_COORDS).a * high_strength;
	sky_color = mix(sky_color, vec3(1.0) + sun_color * wide * 0.4, cloud);
	if (!AT_CUBEMAP_PASS) {
		// The sun itself, its edge a little soft.
		float rim = (1.0 - disc) * 0.35 + 1e-6;
		sky_color += sun_color * sun_energy * 3.0 * smoothstep(disc - rim, disc + rim, facing) * step(0.0, up);
	}

	float down = clamp(-up, 0.0, 1.0);
	vec3 ground = mix(haze_color, ground_color, smoothstep(0.02, 0.45, down));
	COLOR = mix(sky_color * energy, ground, smoothstep(0.0, -0.004, up));
}
