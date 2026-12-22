// A player (game/player/CharacterModel.cs): clothes and kit from the model's own pictures, with the side's colour put in
// where the red of the second picture says. tools/art/players/paint.py paints them: there, the colour picture holds a grey
// instead, 0.6 of full for the side's colour as it is, less where it's shaded, worn or a darker patch, more where lighter.
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform sampler2D color_tex : source_color, filter_linear_mipmap_anisotropic, hint_default_white;
uniform sampler2D orm_tex : filter_linear_mipmap_anisotropic, hint_default_black;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic;
// The side's colour (your own, in free-for-all).
uniform vec4 team : source_color = vec4(1.0);
// Over everything else, so copies of one model differ.
uniform vec4 tint : source_color = vec4(1.0);
// How much of the side's colour is given off as light as well, so a side can be told in deep shade.
uniform float team_glow : hint_range(0.0, 1.0) = 0.0;

const float NEUTRAL = 0.6;

void fragment() {
	vec3 orm = texture(orm_tex, UV).rgb;
	vec3 color = texture(color_tex, UV).rgb * mix(tint.rgb, vec3(1.0), orm.r);
	// Off the edges the pictures' compression leaves a little of each in the other: none of it shows.
	float on = smoothstep(0.06, 0.94, orm.r);
	// The grey there, taken out and the side's colour put in, so an edge between the two (where the pictures' own
	// filtering mixes the grey with whatever's beside it) has no pale line along it.
	float shade = min(dot(color, vec3(0.3333)) / (NEUTRAL * max(on, 0.01)), 1.6) * on;
	vec3 side = team.rgb * shade;
	ALBEDO = clamp(color - NEUTRAL * shade, 0.0, 1.0) + side;
	ROUGHNESS = orm.g;
	METALLIC = orm.b;
	NORMAL_MAP = texture(normal_tex, UV).rgb;
	EMISSION = side * team_glow;
}
