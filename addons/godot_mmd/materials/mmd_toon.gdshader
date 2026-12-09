shader_type spatial;
render_mode cull_disabled, depth_prepass_alpha, diffuse_burley, specular_disabled;

uniform sampler2D albedo_texture : source_color, filter_linear_mipmap_anisotropic;
uniform vec4 albedo_color : source_color = vec4(1.0);
uniform float shadow_softness : hint_range(0.001, 0.25) = 0.06;
uniform float shadow_level : hint_range(0.0, 1.0) = 0.55;

void fragment() {
	vec4 tex = texture(albedo_texture, UV);
	ALBEDO = tex.rgb * albedo_color.rgb;
	ALPHA = tex.a * albedo_color.a;
}

void light() {
	float ndl = dot(NORMAL, LIGHT);
	float band = smoothstep(0.12 - shadow_softness, 0.12 + shadow_softness, ndl);
	float shade = mix(shadow_level, 1.0, band) * ATTENUATION;
	DIFFUSE_LIGHT += vec3(shade) * LIGHT_COLOR / PI;
}
