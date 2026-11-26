// Alpha-blended rmesh surfaces (texture flag 3): glass, decals. Drawn double-sided with no
// collision, like LoadRMesh's Alpha mesh (it adds a flipped copy). Gamma-space maths, as in
// rmesh_lightmapped.gdshader.
shader_type spatial;
render_mode unshaded, cull_disabled, blend_mix, depth_draw_never;

uniform sampler2D diffuse_tex : filter_linear_mipmap, repeat_enable;

vec3 srgb_to_linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c));
}

void fragment() {
	vec4 d = texture(diffuse_tex, UV);
	ALBEDO = srgb_to_linear(d.rgb * COLOR.rgb);
	ALPHA = d.a;
}
