shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

// Coated nylon blown up tight: the Sports Ground's bunkers (game/world/BunkerShapes.cs), its flags, banners and gazebos,
// and the training ground's props. MaterialLibrary gives it to every kit material whose surface is "inflatable".
//
// The mesh's UV is in metres along the fabric; UV2 is (height above its foot, how far it is from the nearest seam): seams
// are stitched in two rows and puckered, the panels between them lie smooth. Where a ball has just struck, the fabric
// dents in and shivers out from there for a moment (game/world/InflatableWobble.cs). The marks of earlier games and the
// dirt at its foot are painted here too, so nothing has to be stuck on a curved surface.

uniform vec4 base_color : source_color = vec4(0.8, 0.8, 0.8, 1.0);
uniform float roughness_base = 0.45;
// How dirty and marked it is (the kit material's weathering).
uniform float weathering = 0.3;

// presentation.jsonc "inflatables".
uniform float glow = 0.1;
uniform float seam_shade = 0.4;
uniform float pucker_m = 0.0025;
uniform float marks = 0.3;
uniform vec4 mark_a : source_color = vec4(0.95, 0.45, 0.1, 1.0);
uniform vec4 mark_b : source_color = vec4(0.2, 0.75, 0.9, 1.0);

// The last few hits (world position, when they landed) and the clock.
uniform vec4 wobble_hits[8];
uniform float wobble_now = 0.0;
uniform float wobble_depth_m = 0.025;
uniform float wobble_reach_m = 0.7;
uniform float wobble_fade_s = 0.6;
uniform float wobble_hz = 9.0;

varying vec3 world_pos;
varying vec3 world_normal;

// How far the fabric is pushed in at a point (a share of wobble_depth_m) by the last few hits, and how that changes
// across it (world space): the vertices dent by the one, and each pixel's light leans with the other, so the rings show
// however coarse the mesh.
float wobble_at(vec3 at, out vec3 slope) {
	float push = 0.0;
	slope = vec3(0.0);
	for (int i = 0; i < 8; i++) {
		vec4 hit = wobble_hits[i];
		float age = wobble_now - hit.w;
		vec3 out_from = at - hit.xyz;
		float d = length(out_from);
		if (age < 0.0 || age > wobble_fade_s || d > wobble_reach_m) {
			continue;
		}

		float fade = 1.0 - age / wobble_fade_s;
		float t = d / wobble_reach_m;
		float reach = 1.0 - smoothstep(0.0, 1.0, t);
		float wave = 6.2831853 * wobble_hz * age - d * 9.0;
		push += reach * fade * fade * cos(wave);
		// d(push)/dd: the falloff's slope times the wave, plus the falloff times the wave's.
		float along = (-6.0 * t * (1.0 - t) / wobble_reach_m * cos(wave) + reach * 9.0 * sin(wave)) * fade * fade;
		slope += along * out_from / max(d, 0.001);
	}

	return push;
}

void vertex() {
	vec3 slope;
	VERTEX -= NORMAL * wobble_depth_m * wobble_at((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, slope);
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

float hash12(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * 0.1031);
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.x + p3.y) * p3.z);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash12(i), hash12(i + vec2(1.0, 0.0)), f.x), mix(hash12(i + vec2(0.0, 1.0)), hash12(i + vec2(1.0, 1.0)), f.x), f.y);
}

// Bends the normal by a height field's screen-space slope (Mikkelsen).
vec3 bend(vec3 n, vec3 at, float h) {
	vec3 dx = dFdx(at);
	vec3 dy = dFdy(at);
	vec3 r1 = cross(dy, n);
	vec3 r2 = cross(n, dx);
	float det = dot(dx, r1);
	vec3 slope = sign(det) * (dFdx(h) * r1 + dFdy(h) * r2);
	return normalize(abs(det) * n - slope);
}

void fragment() {
	vec3 col = base_color.rgb;
	float up = UV2.x;
	float seam = UV2.y;
	float away = length(VERTEX);
	float close = 1.0 - smoothstep(9.0, 20.0, away);
	float rough = roughness_base;

	// The seam: the two panels' edges pulled together into a crease, two rows of stitches either side of it, and the cloth
	// gathered into puckers square to it that fade into the panel.
	float px = max(fwidth(seam), 0.0004);
	float crease = 1.0 - smoothstep(0.0, 0.007 + px, seam);
	float gather = exp(-seam * 13.0);
	col *= 1.0 - seam_shade * (0.55 * gather + 0.45 * crease);
	float height = 0.0;
	if (close > 0.0) {
		float along = UV.x + UV.y;
		float rows = 1.0 - smoothstep(0.0012, 0.0012 + px, abs(abs(seam - 0.017) - 0.004));
		float stitch = rows * step(0.35, fract(along * 95.0));
		col = mix(col, col * 0.55 + 0.12, stitch * close * 0.6 * (1.0 - smoothstep(0.002, 0.006, px)));
		float pucker = sin(along * 62.0 + noise(UV * 7.0) * 9.0) * (0.5 + noise(vec2(along * 9.0, 3.0)));
		height = pucker_m * pucker * gather * close;
	}

	// Slack here and there: long shallow folds, only seen as the light slides over them.
	height += 0.004 * (noise(UV * vec2(3.1, 1.3) + 17.0) - 0.5) * close;

	// Earlier games: a paint mark or two to a panel, wiped at but never quite off, run a little before it dried.
	vec2 cell_at = UV * vec2(2.1, 1.7);
	vec2 cell = floor(cell_at);
	float chance = hash12(cell + 7.3);
	if (chance < marks * weathering * 2.0) {
		vec2 middle = vec2(hash12(cell + 1.7), hash12(cell + 9.1)) * 0.5 + 0.25;
		vec2 off = (cell_at - cell - middle) / vec2(2.1, 1.7);
		// A run hangs below the mark (v goes up a standing panel).
		off.y *= off.y < 0.0 ? 0.62 : 1.0;
		float size = 0.022 + 0.05 * hash12(cell + 4.4);
		float ragged = 0.6 + 0.8 * noise(off * 70.0 + cell * 3.0);
		float mark = 1.0 - smoothstep(size * 0.62, size, length(off) * ragged);
		vec3 paint = chance < marks * weathering ? mark_a.rgb : mark_b.rgb;
		float worn = 0.45 + 0.4 * noise(off * 40.0 + 5.0);
		col = mix(col, paint, mark * worn);
		rough = mix(rough, 0.62, mark);
	}

	// Handled and stood on wet grass: a green-brown tide at its foot, dust on whatever faces up.
	float tide = (1.0 - smoothstep(0.02, 0.16 + 0.16 * noise(world_pos.xz * 5.0), up)) * step(0.0, up);
	col = mix(col, vec3(0.13, 0.13, 0.05), tide * (0.25 + 0.5 * weathering));
	float dust = smoothstep(0.55, 0.95, world_normal.y) * weathering;
	col = mix(col, col * 0.86 + vec3(0.05, 0.047, 0.035), dust * (0.35 + 0.4 * noise(world_pos.xz * 3.0)));
	rough = mix(rough, 0.8, max(tide * 0.7, dust * 0.5));

	NORMAL = bend(NORMAL, VERTEX, height);
	vec3 slope;
	float pushed = wobble_at(world_pos, slope);
	vec3 lean = (VIEW_MATRIX * vec4(slope, 0.0)).xyz;
	NORMAL = normalize(NORMAL + wobble_depth_m * (lean - dot(lean, NORMAL) * NORMAL));

	ALBEDO = col;
	ROUGHNESS = rough;
	SPECULAR = 0.5;
	METALLIC = 0.0;
	// Light gets through the nylon and bounces about inside, so the shaded side of a bunker keeps its colour.
	EMISSION = col * glow;
	AO = 1.0 - 0.35 * gather - 0.3 * (1.0 - smoothstep(0.0, 0.35, up));
	AO_LIGHT_AFFECT = 0.25;
}
