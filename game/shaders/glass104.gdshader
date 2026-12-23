// SCP-104's skin of clear glass over the pattern: nearly nothing face on, a pale rim, and the room's lamps in it.
shader_type spatial;
render_mode cull_back, depth_draw_never;
uniform float depth_squash = 0.0;   // 0.97 in the hand, as viewmodel.gdshader

void vertex() {
	POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	POSITION.z = mix(POSITION.z, POSITION.w, depth_squash);
}

void fragment() {
	float f = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.0);
	ALBEDO = vec3(0.78, 0.86, 0.86);
	ROUGHNESS = 0.06; SPECULAR = 0.9; METALLIC = 0.0;
	ALPHA = 0.02 + f * 0.26;
}
