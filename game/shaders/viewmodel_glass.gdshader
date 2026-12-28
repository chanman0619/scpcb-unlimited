// Clear glass on a held item (the "see_thru" meta: SCP-158's jars): viewmodel.gdshader's depth, but what's inside shows.
shader_type spatial;
render_mode cull_back, depth_draw_never, shadows_disabled;

uniform vec4 tint : source_color = vec4(0.6, 0.75, 0.8, 0.2);
uniform float depth_squash = 0.97;

void vertex() {
	POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	POSITION.z = mix(POSITION.z, POSITION.w, depth_squash);
}

void fragment() {
	float edge = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), 2.5);
	ALBEDO = tint.rgb;
	ALPHA = clamp(tint.a + edge * 0.35, 0.0, 0.8);
	ROUGHNESS = 0.12;
	SPECULAR = 0.5;
}
