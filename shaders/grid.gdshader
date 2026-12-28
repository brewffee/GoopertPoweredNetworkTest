shader_type canvas_item;

uniform vec4 background_color: source_color = vec4(0.06f, 0.07f, 0.10f, 1);
uniform vec4 foreground_color: source_color = vec4(0.15f, 0.17f, 0.23f, 1);

uniform float grid_size = 20.f;
uniform float line_width = 1.f;
uniform float scroll_x = -18.f;
uniform float scroll_y = -18.f;

void fragment() {
	// Called for every pixel the material is visible on.
	vec2 pixel = SCREEN_UV / SCREEN_PIXEL_SIZE;
	vec2 offset = vec2(TIME * scroll_x, TIME * scroll_y);
	vec2 grid = mod(pixel + offset, grid_size);
	vec2 dist_to_line = min(grid, grid_size - grid);
	
	float line = 1.f - step(line_width, min(dist_to_line.x, dist_to_line.y));
	COLOR = mix(background_color, foreground_color, line);
}
