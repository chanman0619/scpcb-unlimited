// SCP-154's bow: light with a shape. Bright where it faces the eye and gone at its edge, with something running along it.
// "power" is set while it is drawn (AnnexHeldView); depth_squash as in viewmodel.gdshader when it is in the hand.
shader_type spatial;
render_mode unshaded, blend_add, cull_back, depth_draw_never, shadows_disabled;

uniform vec4 tint : source_color = vec4(1.0, 0.74, 0.34, 1.0);
uniform float power = 1.0;
uniform float base = 1.0;
uniform float depth_squash = 0.0;
uniform float along = 0.0;   // 1: a tube along its own z, looked at nearly end on (the shaft): it keeps its bright middle
varying vec3 ax;
varying vec3 lp;

void vertex() {
	lp = VERTEX;
	ax = normalize((MODELVIEW_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz);
	POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	POSITION.z = mix(POSITION.z, POSITION.w, depth_squash);
}

void fragment() {
	vec3 a = normalize(ax);
	vec3 v = normalize(VIEW);
	vec3 w = v - a * dot(v, a);
	v = mix(v, w / max(length(w), 0.0001), along);
	float f = clamp(dot(normalize(NORMAL), v), 0.0, 1.0);
	float s = mix(abs(lp.y), lp.z, along);
	float run = 0.78 + 0.22 * sin(s * 70.0 + TIME * 11.0 * (along * 2.0 - 1.0)) + 0.08 * sin(TIME * 47.0 + s * 23.0);
	ALBEDO = tint.rgb * power * f * f * run;
}
