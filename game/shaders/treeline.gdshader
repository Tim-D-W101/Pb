shader_type spatial;
render_mode cull_disabled, shadows_disabled;

// The distant woods and hedgerows round a place (Horizon): a picture of a wood's edge bent round it, lit like the ground
// (its normals point up) so it doesn't flash where the sun faces it, each stretch a little lighter or darker than the next.
uniform sampler2D picture : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

void fragment() {
	vec4 c = texture(picture, UV);
	ALBEDO = c.rgb * COLOR.rgb;
	vec2 texels = UV * vec2(textureSize(picture, 0));
	float lod = max(0.0, 0.5 * log2(max(dot(dFdx(texels), dFdx(texels)), dot(dFdy(texels), dFdy(texels)))));
	// Nothing over the tallest crown, where the picture's foot would come round again.
	ALPHA = UV.y < 0.012 ? 0.0 : clamp(c.a * (1.0 + 0.25 * lod), 0.0, 1.0);
	ALPHA_SCISSOR_THRESHOLD = 0.5;
	ROUGHNESS = 0.95;
	SPECULAR = 0.1;
	NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz);
}
