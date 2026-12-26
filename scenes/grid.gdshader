shader_type canvas_item;

uniform vec4 background_color: source_color = vec4(0.09f, 0.1f, 0.14f, 1);
uniform vec4 foreground_color: source_color = vec4(0.17f, 0.19f, 0.25f, 1);

uniform float grid_size = 12.f;
uniform float line_width = 0.5f;
uniform float scroll_x = -18.f;
uniform float scroll_y = -18.f;

void vertex() {
	// Called for every vertex the material is visible on.
}

void fragment() {
	// Called for every pixel the material is visible on.
	vec2 pixel = SCREEN_UV / SCREEN_PIXEL_SIZE;
	vec2 offset = vec2(TIME * scroll_x, TIME * scroll_y);
	vec2 grid = mod(pixel + offset, grid_size);
	vec2 dist_to_line = min(grid, grid_size - grid);
	
	float line = 1.f - step(line_width, min(dist_to_line.x, dist_to_line.y));
	COLOR = mix(background_color, foreground_color, line);
}

//void light() {
//	// Called for every pixel for every light affecting the CanvasItem.
//	// Uncomment to replace the default light processing function with this one.
//}
