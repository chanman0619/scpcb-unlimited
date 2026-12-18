// Reproduces SCP:CB's fixed-function room rendering (LoadRMesh, EntityFX 3 = fullbright + vertex colour).
// Texture stages in the original:
//   stage 0: ambient texture, blend 5 (multiply x2) over the vertex colour
//   stage 1: lightmap (*_lm*), blend 3 (add), UV set 1
//   stage 2: diffuse, blend 5 (multiply x2) when its flag is 1, UV set 0
// so  colour = (vertex * ambient * 2 + lightmap) * diffuse * diffuse_mul
//
// DirectX 7 blends in gamma space, so textures are sampled raw (no source_color) and the result
// is converted to linear once at the end. Doing the maths in linear space makes CB's dark
// lightmaps far darker than the original.
shader_type spatial;
render_mode unshaded, cull_back, depth_draw_opaque;

uniform sampler2D diffuse_tex : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D lightmap_tex : filter_linear, repeat_enable;
uniform bool has_lightmap = true;
uniform float diffuse_mul = 2.0;
uniform vec3 ambient = vec3(0.0); // AmbientLightRooms(value) / 255; normally 0
uniform bool diffuse_uv2 = false;  // a lone texture in slot 0 samples UV set 1
instance uniform float light_mul = 1.0; // a room's lights switched off (SCP-012's switch)
global uniform int debug_view;     // 0 lit, 1 diffuse only, 2 lightmap only (F2 in dev tools)

vec3 srgb_to_linear(vec3 c) {
	return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c));
}

void fragment() {
	vec4 d = texture(diffuse_tex, diffuse_uv2 ? UV2 : UV);
	vec3 vc = COLOR.rgb; // raw bytes / 255, passed through unconverted
	vec3 light = has_lightmap ? vc * ambient * 2.0 + texture(lightmap_tex, UV2).rgb : vc;
	vec3 c = light * light_mul * d.rgb * diffuse_mul;
	if (debug_view == 1) c = d.rgb;
	else if (debug_view == 2) c = light;
	ALBEDO = srgb_to_linear(clamp(c, 0.0, 1.0));
}
