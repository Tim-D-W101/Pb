// How the ground's colour wanders over a place, shared by the ground itself (weathered.gdshaderinc) and the grass that grows
// on it (turf.gdshader), so a blade is always the colour of the turf under it. Plan metres in (world x, z); a colour to
// multiply the ground's own by out. Cheap enough for a vertex shader: three or four looks at a value noise.

float tone_hash(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float tone_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(tone_hash(i), tone_hash(i + vec2(1.0, 0.0)), u.x),
		mix(tone_hash(i + vec2(0.0, 1.0)), tone_hash(i + vec2(1.0, 1.0)), u.x), u.y);
}

// How dried-out the turf is, 0 lush to 1 straw: broad swathes with ragged patches in them.
float turf_dryness(vec2 p) {
	float broad = tone_noise(p * 0.021 + vec2(3.1, 8.7));
	float patches = tone_noise(p * 0.13 + vec2(41.0, 17.0));
	return smoothstep(0.42, 0.86, broad * 0.58 + patches * 0.42);
}

// Turf: lush and dark in some places, paler and strawier in others.
vec3 turf_tone(vec2 p) {
	float dry = turf_dryness(p);
	float lush = smoothstep(0.5, 0.85, tone_noise(p * 0.055 + vec2(23.0, 5.0)));
	float mottle = tone_noise(p * 0.55 + vec2(9.0, 63.0));
	vec3 tone = mix(vec3(1.0), vec3(1.3, 1.12, 0.94), dry);
	tone *= mix(vec3(1.0), vec3(0.72, 0.84, 0.74), lush * (1.0 - dry));
	return tone * (0.9 + 0.2 * mottle);
}

// Bare ground (soil, leaves, stones, tarmac): damper and darker here, drier and paler there.
vec3 soil_tone(vec2 p) {
	float broad = tone_noise(p * 0.032 + vec2(11.0, 2.0));
	float patches = tone_noise(p * 0.21 + vec2(5.0, 29.0));
	float damp = smoothstep(0.55, 0.85, broad * 0.6 + patches * 0.4);
	float pale = smoothstep(0.55, 0.9, tone_noise(p * 0.09 + vec2(71.0, 13.0)));
	return mix(mix(vec3(1.0), vec3(1.2, 1.17, 1.12), pale), vec3(0.72, 0.70, 0.68), damp * 0.75);
}
