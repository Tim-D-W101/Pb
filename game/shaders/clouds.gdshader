// The drifting clouds (CloudDeck): drawn on a dome round the camera, out near the far clip. Each view ray is cast up
// through a layer of cloud `tall` metres thick at `height`, and the cloud in it is worked out from two tiling noises
// moved by the wind: a broad one that says where the clouds are, a puffy one that eats into their edges. Flat underneath
// and rounded on top, bright on the side towards the sun, grey-blue in their own shade, their rims glowing near the sun;
// low down they thin into the pale sky at the horizon. With `steps` at 0 (phones, Low) a ray reads the layer once and the
// height is only shaded in. Unshaded and unfogged (the haze is done here), over the sky and under everything else.
shader_type spatial;
render_mode unshaded, fog_disabled, depth_draw_never, cull_disabled, blend_mix, shadows_disabled;

uniform sampler2D base_noise : filter_linear_mipmap, repeat_enable;
uniform sampler2D puff_noise : filter_linear_mipmap, repeat_enable;
uniform float height = 1500.0;
uniform float tall = 500.0;
uniform float tile = 3200.0;
uniform vec2 wind = vec2(5.0, -2.0);
uniform float cover = 0.4;
uniform float opacity = 0.92;
uniform float puff = 0.5;
// How bright the sky is, and how much brighter than white the sunlit cloud is.
uniform float energy = 1.0;
uniform float brightness = 1.3;
uniform int steps = 0;
uniform vec3 sun_dir = vec3(0.0, 0.4, -0.9);
uniform vec3 lit_color : source_color = vec3(1.0, 0.98, 0.95);
uniform vec3 shade_color : source_color = vec3(0.62, 0.68, 0.76);
uniform vec3 haze_color : source_color = vec3(0.8, 0.88, 0.95);

// How much cloud there is at a point of the layer: at metres across it, h of the way up it (0-1).
float cloud(vec2 at, float h, float lod) {
	vec2 drift = wind * TIME;
	vec2 uv = (at + drift) / tile;
	// Only its broad shapes where the clouds have height: its finer ones, the same all the way up, would streak their sides.
	float where = textureLod(base_noise, uv, steps > 0 ? max(lod, 2.6) : lod).r;
	// The bites out of the edges, about as deep as they're wide: the noise is read further along the higher up the point
	// is, one way and another, so a cloud's side is lumps and not a curtain (much further, and it changes too much between
	// two steps of a ray, which show as ribs); and further along as time goes by, so they slowly boil.
	float bites = textureLod(puff_noise, uv * 3.7 + vec2(0.31, 0.185) * h + drift / tile * 0.35, lod).r;
	if (steps > 0) {
		bites = mix(bites, textureLod(puff_noise, uv * 5.3 + vec2(-0.275, 0.355) * h - drift / tile * 0.2, lod).r, 0.5);
	}

	float most = mix(0.68, 0.28, cover);
	// Rounded on top, nearly flat underneath.
	float round_off = h * 0.13 + h * h * 0.1 + pow(max(1.0 - h * 8.0, 0.0), 2.0) * 0.03;
	return smoothstep(0.0, 0.16, where - most - round_off - bites * puff * 0.24);
}

void fragment() {
	vec3 cam = INV_VIEW_MATRIX[3].xyz;
	vec3 dir = normalize((INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz - cam);
	if (dir.y < 0.015) {
		discard;
	}

	vec3 sun = normalize(sun_dir);
	float facing = max(dot(dir, sun), 0.0);
	// How far the sunlight leans over the layer on its way up through it.
	vec2 lean = sun.xz / max(sun.y, 0.3) * tall;
	// Further off, the noise's finer levels only shimmer.
	float lod = clamp(log2(0.2 / dir.y), 0.0, 4.0);
	vec2 enter = cam.xz + dir.xz * ((height - cam.y) / dir.y);
	vec3 bright = lit_color * brightness;
	vec3 col = vec3(0.0);
	float seen = 0.0;
	if (steps > 0) {
		vec2 through = dir.xz * (tall / dir.y);
		// A ray along the horizon would cross kilometres of cloud between two steps: hold it to a few clouds' width.
		through *= min(1.0, tile * 0.35 / max(length(through), 1.0));
		float share = 1.0 / float(steps);
		// Every other pixel starts half a step on, both ways, which hides the steps without a pattern of its own showing.
		vec2 cell = mod(FRAGCOORD.xy, 2.0);
		float jitter = (cell.x < 1.0 ? (cell.y < 1.0 ? 0.125 : 0.875) : (cell.y < 1.0 ? 0.625 : 0.375));
		float clear = 1.0;
		float before = 0.0;
		for (int i = 0; i < steps; i++) {
			float h = (float(i) + jitter) * share;
			vec2 at = enter + through * h;
			float d = cloud(at, h, lod);
			// What was crossed since the last step, by the cloud at both its ends.
			float between = (d + before) * 0.5;
			before = d;
			if (between > 0.002) {
				// The cloud between here and the sun, near by and further up, and the open sky the nearer the top.
				float shade = cloud(at + lean * 0.12, min(h + 0.12, 1.0), lod) + cloud(at + lean * 0.4, min(h + 0.4, 1.0), lod + 1.0) * 1.2;
				float light = exp(-shade * 1.5) * 0.8 + 0.35 * h * h + 0.1;
				float a = 1.0 - exp(-between * 12.0 * share);
				col += clear * a * mix(shade_color, bright, clamp(light, 0.0, 1.0));
				clear *= 1.0 - a;
				if (clear < 0.02) {
					break;
				}
			}
		}

		seen = 1.0 - clear;
		col /= max(seen, 1e-3);
	} else {
		// Read once, a little way up, and once more towards the sun: thick where both are cloud, bright where the sun's side
		// is thinner.
		float d = cloud(enter, 0.12, lod);
		float over = cloud(enter + lean * 0.35, 0.45, lod + 1.0);
		seen = smoothstep(0.0, 0.8, d);
		col = mix(bright, shade_color, smoothstep(0.1, 1.3, over * 0.9 + d * 0.35) * 0.85);
	}

	// Thin cloud in front of the sun lights up.
	float glow = pow(facing, 24.0) * 0.9 + pow(facing, 5.0) * 0.12;
	col += bright * glow * (1.0 - seen * 0.75);
	// Into the pale sky low down, and gone at the horizon.
	col = mix(haze_color, col, smoothstep(0.02, 0.35, dir.y));
	ALBEDO = col * energy;
	ALPHA = seen * opacity * smoothstep(0.015, 0.12, dir.y);
}
