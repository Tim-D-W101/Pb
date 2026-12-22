// The marker in a player's hands (game/player/MarkerModel.cs): the model's own pictures, its loader's shell in the side's
// colour (your own, in free-for-all). In first person yours only has a band of it (viewmodel.gdshader).
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, hint_default_white;
// Green is the roughness, blue the metal.
uniform sampler2D orm_tex : filter_linear_mipmap_anisotropic, hint_default_white;
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic;
// How far a point of the mesh is above the loader's bottom (m): its place along xyz, and w added.
uniform vec4 loader_from = vec4(0.0, 0.0, 0.0, -1.0);
// The side's colour, and in alpha how much of it the loader takes.
uniform vec4 loader_color : source_color = vec4(0.0);
uniform float team_glow : hint_range(0.0, 1.0) = 0.0;
varying float loader_up;

void vertex() {
	loader_up = dot(VERTEX, loader_from.xyz) + loader_from.w;
}

void fragment() {
	vec3 color = texture(albedo_tex, UV).rgb;
	vec3 orm = texture(orm_tex, UV).rgb;
	float on = smoothstep(0.0, 0.0015, loader_up) * loader_color.a;
	// The shell's own light and dark (a dark smoke, as made) shades the colour.
	vec3 shell = loader_color.rgb * mix(0.5, 1.05, smoothstep(0.0, 0.16, dot(color, vec3(0.3333))));
	ALBEDO = mix(color, shell, on);
	ROUGHNESS = mix(orm.g, 0.34, on);
	METALLIC = mix(orm.b, 0.0, on);
	NORMAL_MAP = texture(normal_tex, UV).rgb;
	EMISSION = shell * on * team_glow;
}
