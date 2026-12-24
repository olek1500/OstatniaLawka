// Kłęby dymu: billboardy z MultiMesh, bez świateł silnika (słońce liczone tutaj).
// INSTANCE_CUSTOM: x = obrót, y = wariant atlasu 0..3, z = krycie, w = 0..1 ile słońca przeszło przez chmurę
// (w >= 2 oznacza świetlny opar przy ustniku, w - 2 = jego jasność).
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

uniform sampler2D puff_tex : filter_linear_mipmap, repeat_disable; // rg = normalna, a = gęstość
uniform sampler2D depth_tex : hint_depth_texture, filter_nearest, repeat_disable;

uniform vec3 col_lit : source_color = vec3(0.925, 0.905, 0.86);
uniform vec3 col_shade : source_color = vec3(0.56, 0.61, 0.70);
uniform vec3 col_sun : source_color = vec3(1.0, 0.90, 0.72);
uniform vec3 col_glow : source_color = vec3(0.50, 0.88, 1.0);
uniform vec3 sun_dir = vec3(-0.82, 0.42, 0.28); // OD punktu DO słońca
uniform float sun_power = 0.55;

uniform float window_x = -4.0;
uniform vec4 window_z = vec4(-3.2, -0.6, 2.0, 4.0);
uniform vec4 window_half = vec4(0.85, 0.85, 0.85, 0.65);
uniform vec2 window_y = vec2(0.95, 2.75);

varying flat vec4 v_data; // xy = cos/sin obrotu, z = krycie, w = światło
varying flat float v_size;

// 1, gdy z punktu p w stronę słońca wychodzi się przez któreś okno.
float window_beam(vec3 p, vec3 s) {
	float sx = min(s.x, -0.05);
	float k = max((window_x - p.x) / sx, 0.0);
	float hy = p.y + s.y * k;
	float hz = p.z + s.z * k;
	float in_y = smoothstep(window_y.x - 0.12, window_y.x + 0.12, hy) * (1.0 - smoothstep(window_y.y - 0.12, window_y.y + 0.12, hy));
	vec4 d = abs(vec4(hz) - window_z) - window_half;
	vec4 w = vec4(1.0) - smoothstep(vec4(-0.1), vec4(0.1), d);
	return in_y * clamp(w.x + w.y + w.z + w.w, 0.0, 1.0);
}

void vertex() {
	float cs = cos(INSTANCE_CUSTOM.x);
	float sn = sin(INSTANCE_CUSTOM.x);
	float variant = floor(INSTANCE_CUSTOM.y + 0.5);
	vec2 cell = vec2(mod(variant, 2.0), floor(variant * 0.5));
	vec2 t = vec2(VERTEX.x, -VERTEX.y) * 0.49 + 0.5;
	UV = (cell + t) * 0.5;

	v_size = length(MODEL_MATRIX[0].xyz);
	v_data = vec4(cs, sn, INSTANCE_CUSTOM.z, INSTANCE_CUSTOM.w);

	VERTEX = vec3(cs * VERTEX.x - sn * VERTEX.y, sn * VERTEX.x + cs * VERTEX.y, 0.0);
	vec4 center = VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0);
	MODELVIEW_MATRIX = mat4(vec4(v_size, 0.0, 0.0, 0.0), vec4(0.0, v_size, 0.0, 0.0), vec4(0.0, 0.0, v_size, 0.0), vec4(center.xyz, 1.0));
}

void fragment() {
	vec4 t = texture(puff_tex, UV);

	// Miękkie przenikanie z geometrią.
	float raw = textureLod(depth_tex, SCREEN_UV, 0.0).r;
	vec4 scene = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, raw, 1.0);
	float gap = VERTEX.z - scene.z / scene.w;
	float prox = smoothstep(0.0, max(v_size * 0.6, 0.01), gap);

	if (v_data.w >= 2.0) {
		ALBEDO = mix(col_lit, col_glow, 0.55) * (0.6 + 1.1 * (v_data.w - 2.0));
	} else {
		vec2 b = t.rg * 2.0 - 1.0;
		vec2 nxy = vec2(v_data.x * b.x - v_data.y * b.y, v_data.y * b.x + v_data.x * b.y);
		vec3 nv = normalize(vec3(nxy, sqrt(max(1.0 - dot(nxy, nxy), 0.05))));
		vec3 n = mat3(INV_VIEW_MATRIX) * nv;
		vec3 wp = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
		vec3 s = normalize(sun_dir);
		float wrap = clamp(dot(n, s) * 0.5 + 0.5, 0.0, 1.0);
		float through = v_data.w;
		float beam = window_beam(wp, s) * (0.15 + 0.85 * wrap) * (0.25 + 0.75 * through) * sun_power;
		float warm = 0.16 * exp(-max(wp.x - window_x, 0.0) * 0.45) * wrap;
		vec3 base = mix(col_shade, col_lit, clamp(wrap * (0.35 + 0.65 * through) + 0.12, 0.0, 1.0));
		ALBEDO = base + col_sun * (beam + warm);
	}
	ALPHA = clamp(t.a * v_data.z * prox, 0.0, 1.0);
}
