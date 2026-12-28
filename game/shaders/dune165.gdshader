// SCP-165: the dune as something that flows. The mesh is a still dune; everything it does is done here: waves rolling through
// it toward its front (-z), the crest leaning ahead, a tail drawn out behind, sand heaped round whatever it's eating, and its
// outline pushed in where a wall or a door frame is and out where there's room (Scp165.View measures that).
shader_type spatial;
render_mode cull_disabled;

uniform float spread[24];              // per direction: how much further than its own edge it reaches (-1..1.4)
uniform float speed = 0.0;             // 0 still, 1 on the move
uniform float phase = 0.0;             // how far the waves have rolled
uniform float now = 0.0;
uniform float swell = 0.0;             // what has been squeezed out of its width goes into its height
uniform vec3 bite = vec3(0.0);         // where (x, z) it's feeding, and how hard
uniform vec4 gap = vec4(0.0);          // a shut door across it: normal x, z, distance, strength
varying vec3 v_p;
const float EDGE = 1.42;

float side(float a) {
	float f = fract(a / TAU) * 24.0;
	int i = int(f) % 24;
	return mix(spread[i], spread[(i + 1) % 24], smoothstep(0.0, 1.0, fract(f)));
}

vec3 flow(vec3 p) {
	float body = smoothstep(0.01, 0.3, p.y);
	float s = speed;
	// waves: three long ones that lift it, short ones over the top, all running to the front
	float lift = 0.085 * sin(p.z * 4.2 + phase * 1.9 + 0.6 * sin(p.x * 1.9)) + 0.028 * sin(p.z * 11.0 + phase * 4.0 + p.x * 1.4);
	p.y += s * body * lift;
	// it winds a little from side to side, the back following the front
	p.x += s * 0.13 * sin(p.z * 2.1 + phase * 1.25) * smoothstep(-1.4, 1.0, p.z);
	// the crest runs ahead and tumbles; the front lunges, and the tail catches up
	float pulse = sin(phase * 1.25);
	p.z -= s * p.y * (0.42 + 0.22 * pulse);
	p.z *= 1.0 + s * (p.z < 0.0 ? 0.10 + 0.12 * pulse : 0.34 - 0.14 * pulse);
	p.x *= 1.0 - s * 0.16 * smoothstep(0.0, 1.5, p.z);
	// at rest it breathes
	p.y *= 1.0 + (1.0 - s) * 0.035 * sin(now * 1.1 + p.x * 1.5);
	// feeding: it heaps up round them, and works
	if (bite.z > 0.0) {
		vec2 d = bite.xy - p.xz; float g = exp(-dot(d, d) * 5.0) * bite.z;
		p.xz += d * 0.28 * g;
		p.y += g * (0.3 + 0.035 * sin(now * 13.0 + length(d) * 16.0) + 0.02 * sin(now * 21.0 + p.x * 30.0));
	}
	// what stands in its way shapes it
	float r = length(p.xz);
	if (r > 0.001) {
		float k = side(atan(p.z, p.x)); float q = clamp(r / EDGE, 0.0, 1.3);
		p.xz *= 1.0 + k * (k > 0.0 ? q : 1.0);
		if (k < 0.0) p.y += -k * 0.36 * smoothstep(0.35, 0.85, q) * (0.85 + 0.15 * sin(p.x * 5.0 + p.z * 4.0 + phase * 2.0));   // heaped against it
		else p.y *= 1.0 - 0.28 * min(k, 1.0) * q;
	}
	p.y *= 1.0 + swell;
	// under a door: a finger's width of sand, and up again on the other side
	if (gap.w > 0.0) { float d = abs(dot(p.xz, gap.xy) - gap.z); p.y = mix(p.y, min(p.y, 0.028 + 1.5 * max(0.0, d - 0.09)), gap.w); }
	return p;
}

void vertex() {
	v_p = VERTEX;
	vec3 n = NORMAL, u = normalize(cross(n, abs(n.z) < 0.9 ? vec3(0.0, 0.0, 1.0) : vec3(1.0, 0.0, 0.0))), w = cross(n, u);
	vec3 a = flow(VERTEX), b = flow(VERTEX + u * 0.025), c = flow(VERTEX + w * 0.025);
	VERTEX = a; NORMAL = normalize(cross(b - a, c - a));
}

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

void fragment() {
	vec3 c = pow(max(COLOR.rgb, vec3(0.0)), vec3(2.2));
	// the grains are what's moving: they stream to the front, faster over the crest
	vec2 g = v_p.xz * 95.0 + vec2(0.0, phase * (3.0 + 5.0 * v_p.y));
	c *= 0.87 + 0.26 * hash(floor(g));
	c *= 1.0 - 0.13 * speed * smoothstep(0.2, 1.0, sin(v_p.z * 26.0 + phase * 5.0 + 1.6 * sin(v_p.x * 2.3)));
	ALBEDO = c; ROUGHNESS = 1.0; SPECULAR = 0.1;
	if (!FRONT_FACING) NORMAL = -NORMAL;
}
