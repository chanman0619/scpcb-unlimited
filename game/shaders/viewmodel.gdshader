// First-person weapon: drawn into the nearest sliver of the depth range, so a wall the player stands
// against never cuts through the gun in their hands (it keeps its own depth order inside that sliver).
shader_type spatial;
render_mode cull_disabled, depth_draw_opaque;

uniform sampler2D albedo_tex : source_color, hint_default_white, filter_linear_mipmap_anisotropic;
uniform vec4 tint : source_color = vec4(1.0);
uniform float depth_squash = 0.97;
// CB's rooms are dim and the gun sits below the lights: a little of its own colour as fill light
uniform float fill = 0.35;
uniform float metal = 0.25;
uniform float rough = 0.55;
// optional surface detail (the hands' skin: pores and creases), tiled by uv_scale
uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic;
uniform bool use_normal = false;
uniform float normal_depth = 1.0;
uniform vec2 uv_scale = vec2(1.0);
uniform float spec = 0.4;
// skin: sample by position in the model's own space (triplanar) so fingers, palm and wrist share one texture scale
uniform bool triplanar = false;
uniform float tri_scale = 12.0;
// the mesh's own painted colours (sRGB), instead of a texture
uniform bool vcol = false;
varying vec3 v_lp;
varying vec3 v_ln;

void vertex() {
	v_lp = VERTEX; v_ln = NORMAL;
	POSITION = PROJECTION_MATRIX * MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	// reversed Z (Godot 4.3+): z/w = 1 at the near plane
	POSITION.z = mix(POSITION.z, POSITION.w, depth_squash);
}

void fragment() {
	vec2 uv = UV * uv_scale;
	vec4 c;
	if (triplanar) {
		vec3 w = pow(abs(normalize(v_ln)), vec3(4.0)); w /= (w.x + w.y + w.z);
		vec3 p = v_lp * tri_scale;
		c = (texture(albedo_tex, p.zy) * w.x + texture(albedo_tex, p.xz) * w.y + texture(albedo_tex, p.xy) * w.z) * tint;
		if (use_normal) {
			// a blended bump: good enough for fine pores at this size
			vec3 n = texture(normal_tex, p.zy).rgb * w.x + texture(normal_tex, p.xz).rgb * w.y + texture(normal_tex, p.xy).rgb * w.z;
			NORMAL_MAP = n; NORMAL_MAP_DEPTH = normal_depth;
		}
	} else {
		c = texture(albedo_tex, uv) * tint;
		if (use_normal) { NORMAL_MAP = texture(normal_tex, uv).rgb; NORMAL_MAP_DEPTH = normal_depth; }
	}
	if (vcol) c.rgb *= pow(max(COLOR.rgb, vec3(0.0)), vec3(2.2));
	ALBEDO = c.rgb;
	ROUGHNESS = rough;
	METALLIC = metal;
	SPECULAR = spec;
	EMISSION = c.rgb * fill;
}
