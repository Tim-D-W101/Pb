shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// The brook (TerrainMesh.Water): dark peaty water sliding along its bed (UV: across it, -1 to 1, and metres along it), its
// surface broken by ripples that run with it, dark looking straight down and taking the sky's colour looking along it. The
// sky's share is worked out here, not reflected, so it looks the same under both renderers and costs next to nothing.
#include "res://shaders/ground_tone.gdshaderinc"

uniform vec3 water : source_color = vec3(0.11, 0.12, 0.09);
uniform vec3 sky : source_color = vec3(0.66, 0.72, 0.76);
uniform float roughness = 0.12;
uniform float specular = 0.4;
// How steep the ripples are, and how fast the water slides along (m/s).
uniform float ripple = 0.3;
uniform float flow = 0.25;

varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float swell(vec2 p) {
	return tone_noise(p * vec2(3.0, 1.5) + vec2(0.0, -flow * TIME * 1.5)) * 0.6 + tone_noise(p * vec2(8.0, 5.0) + vec2(1.7, -flow * TIME * 6.0)) * 0.4;
}

void fragment() {
	// Slower and smoother by the banks than down the middle.
	vec2 p = vec2(UV.x * 1.2, UV.y);
	float calm = 1.0 - smoothstep(6.0, 40.0, -VERTEX.z);
	const float STEP = 0.06;
	float h = swell(p);
	vec2 slope = vec2(swell(p + vec2(STEP, 0.0)) - h, swell(p + vec2(0.0, STEP)) - h) / STEP;
	vec3 n = normalize(vec3(-slope.x * ripple * 0.12 * calm, 1.0, -slope.y * ripple * 0.12 * calm));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	float grazing = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	// Weed and silt showing here and there where you look down into it, more by the banks.
	float silt = tone_noise(at.xz * 1.4) * 0.6 + tone_noise(at.xz * 6.0) * 0.4;
	vec3 deep = water * mix(0.7, 1.5, silt) * mix(1.0, 1.5, smoothstep(0.6, 1.0, abs(UV.x)));
	ALBEDO = mix(deep, sky, clamp(0.04 + grazing * 0.85, 0.0, 0.85));
	ROUGHNESS = roughness;
	SPECULAR = specular;
}
