// SCP-123's middle: light bent round a point. A quad that always faces the camera shows what is behind it pulled round the
// centre (a thin lens), black inside, with the bright ring where the light goes right round.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform sampler2D screen_tex : hint_screen_texture, filter_linear, repeat_disable;
uniform float depth_squash = 0.0;   // 0.97 in the hand, as viewmodel.gdshader
uniform float einstein = 0.36;
uniform float core = 0.125;

void vertex() {
	vec3 c = (MODELVIEW_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	float s = length(MODEL_MATRIX[0].xyz);
	POSITION = PROJECTION_MATRIX * vec4(c + vec3(VERTEX.xy * s, 0.0), 1.0);
	POSITION.z = mix(POSITION.z, POSITION.w, depth_squash);
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	if (r > 0.99) discard;
	vec2 per = vec2(dFdx(SCREEN_UV.x) / dFdx(p.x), dFdy(SCREEN_UV.y) / dFdy(p.y));
	float k = 1.0 - smoothstep(0.5, 0.98, r);
	vec2 from = p * (1.0 - k * einstein * einstein / max(r * r, 0.01));
	vec3 col = texture(screen_tex, clamp(SCREEN_UV + (from - p) * per, vec2(0.001), vec2(0.999))).rgb;
	col *= mix(1.0, smoothstep(core, 0.5, r), k * 0.75);
	float a = atan(p.y, p.x);
	float ring = exp(-pow((r - core * 1.28) / 0.014, 2.0)) * (0.65 + 0.35 * sin(a * 2.0 - TIME * 1.7));
	ring += exp(-pow((r - core * 1.6) / 0.03, 2.0)) * 0.13 * (0.6 + 0.4 * sin(a * 3.0 + TIME * 2.3));
	col = mix(col, vec3(0.0), 1.0 - smoothstep(core, core * 1.12, r));
	col += vec3(0.86, 0.9, 1.0) * ring;
	ALBEDO = col;
	ALPHA = 1.0 - smoothstep(0.86, 0.99, r);
}
