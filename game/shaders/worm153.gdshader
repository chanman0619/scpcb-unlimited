// One of SCP-153, swimming: a straight tube (z 0 its head, z 3.4 its tail) laid along its spine, which is where its head has
// been (Scp153.cs fills "spine" in, in the room's own space). What has gone into the pipe is past "clip" and isn't drawn.
shader_type spatial;
render_mode cull_back;

const int N = 24;
uniform vec3 spine[24];
uniform float len = 3.4;
uniform float clip = 100.0;
varying vec3 at;

vec3 cat(vec3 a, vec3 b, vec3 c, vec3 d, float u) {
	return 0.5 * (2.0 * b + (c - a) * u + (2.0 * a - 5.0 * b + 4.0 * c - d) * u * u + (3.0 * b - a - 3.0 * c + d) * u * u * u);
}
vec3 dcat(vec3 a, vec3 b, vec3 c, vec3 d, float u) {
	return 0.5 * ((c - a) + 2.0 * (2.0 * a - 5.0 * b + 4.0 * c - d) * u + 3.0 * (3.0 * b - a - 3.0 * c + d) * u * u);
}

void vertex() {
	float f = clamp(VERTEX.z / len, 0.0, 1.0) * float(N - 1);
	int i = min(int(f), N - 2);
	float u = f - float(i);
	vec3 a = spine[max(i - 1, 0)];
	vec3 b = spine[i];
	vec3 c = spine[i + 1];
	vec3 d = spine[min(i + 2, N - 1)];
	vec3 t = normalize(dcat(a, b, c, d, u) + vec3(0.00001, 0.0, 0.0));
	vec3 s = normalize(cross(vec3(0.0, 1.0, 0.0), t));
	vec3 w = cross(t, s);
	vec3 p = cat(a, b, c, d, u) + t * min(VERTEX.z, 0.0);
	VERTEX = p + s * VERTEX.x + w * VERTEX.y;
	NORMAL = normalize(s * NORMAL.x + w * NORMAL.y + t * NORMAL.z);
	at = VERTEX;
}

void fragment() {
	if (at.x > clip) {
		discard;
	}
	ALBEDO = COLOR.rgb;
	ROUGHNESS = 0.38;
}
