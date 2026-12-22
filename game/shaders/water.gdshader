shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

// The brook (TerrainMesh.Water): dark peaty water sliding along its bed (UV: across it, about -1 to 1, and metres along it), its
// surface broken by ripples that run with it, dark looking straight down and taking the sky's colour looking along it. The
// sky's share is worked out here, not reflected, so it looks the same under both renderers and costs next to nothing.
#include "res://shaders/ground_tone.gdshaderinc"

uniform vec3 water : source_color = vec3(0.11, 0.12, 0.09);
uniform vec3 sky : source_color = vec3(0.66, 0.72, 0.76);
uniform float roughness = 0.12;
uniform float specular = 0.4;
// How steep the ripples are, and how fast the water slides along (m/s).
uniform float ripple = 0.04;
uniform float flow = 0.25;

varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// The slope of the surface at a point of the stream (m across it, m along it): four trains of small waves crossing at slight
// angles, each bent and made to come and go by a slow noise, so no two stretches look alike.
vec2 waves(vec2 p) {
	vec2 slope = vec2(0.0);
	float bend = tone_noise(p * 0.9) * 5.0, come = tone_noise(p * vec2(1.3, 0.6) + vec2(5.0, -flow * TIME));
	for (int i = 0; i < 4; i++) {
		float n = float(i);
		float a = 1.5708 + (n - 1.5) * 0.62;
		vec2 way = vec2(cos(a), sin(a));
		float tight = 5.0 + n * 4.3;
		slope += way * cos(dot(way, p) * tight - TIME * (flow * tight + 1.1 + n * 0.4) + bend * (1.0 + 0.4 * n)) / (1.0 + 0.5 * n);
	}
	return slope * mix(0.25, 1.0, come);
}

void fragment() {
	// Flat far off, where the ripples would only shimmer.
	float calm = 1.0 - smoothstep(4.0, 30.0, -VERTEX.z);
	vec2 slope = waves(UV) * ripple * calm;
	vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	float grazing = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	// Weed and silt showing here and there where you look down into it, more by the banks.
	float silt = tone_noise(at.xz * 1.4) * 0.6 + tone_noise(at.xz * 6.0) * 0.4;
	vec3 deep = water * mix(0.7, 1.5, silt) * mix(1.0, 1.5, smoothstep(0.6, 1.0, abs(UV.x)));
	ALBEDO = mix(deep, sky, clamp(0.04 + grazing * 0.8, 0.0, 0.75));
	ROUGHNESS = roughness;
	SPECULAR = specular;
}
