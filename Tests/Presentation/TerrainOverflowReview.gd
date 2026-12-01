extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
const CASES := ["overflow-snow-grass", "overflow-grass-sand", "overflow-snow-sand",
	"overflow-mixed", "overflow-irregular", "overflow-checkerboard", "overflow-corners", "overflow-water", "overflow-damage"]
var output := ""
var failed := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_OVERFLOW_SCREENSHOTS")
	root.size = Vector2i(1280, 900) if not output.is_empty() else Vector2i(900, 650)
	var game := SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "demonstration")
	root.add_child(game)
	await settle()
	var board := game.get_node("%BoardRenderer") as Control
	var event := InputEventKey.new()
	event.keycode = KEY_F12
	event.pressed = true
	game.call("_UnhandledKeyInput", event)
	var menu := game.get_node("DebugMenu") as Window
	var header := menu.find_child("TerrainOverflowHeader", true, false) as Button
	var enabled := menu.find_child("overflow_enabled", true, false) as CheckButton
	var snow := menu.find_child("overflow_snow", true, false) as CheckButton
	var grass := menu.find_child("overflow_grass", true, false) as CheckButton
	var grid := menu.find_child("overflow_grid", true, false) as CheckButton
	var diagonals := menu.find_child("overflow_diagonals", true, false) as CheckButton
	var coverage := menu.find_child("overflow_coverage", true, false) as CheckButton
	var boundaries := menu.find_child("overflow_boundaries", true, false) as CheckButton
	var depth := menu.find_child("overflow_snow_depth", true, false) as HSlider
	expect(not header.button_pressed and enabled.button_pressed and snow.button_pressed and grass.button_pressed and
		grid.button_pressed and diagonals.button_pressed and not coverage.button_pressed and
		not boundaries.button_pressed and is_equal_approx(depth.value, 20), "Unexpected terrain overflow defaults.")
	header.button_pressed = true
	await settle()
	(header.get_parent().get_parent() as ScrollContainer).ensure_control_visible(menu.find_child("TerrainOverflowReset", true, false))
	await capture("overflow-debug-menu")
	menu.hide()

	game.call("LoadOverflowReview", "overflow-grass-control")
	expect(board.call("ReadOverflowTiles") == 0, "A single-family board generated receiving geometry.")
	for scenario: String in CASES:
		game.call("LoadOverflowReview", scenario)
		expect(board.call("ReadOverflowTiles") > 0, "Missing overflow on " + scenario)
		await capture(scenario + "-grid")
		grid.button_pressed = false
		await capture(scenario + "-no-grid")
		if not output.is_empty() and scenario in ["overflow-snow-grass", "overflow-grass-sand", "overflow-snow-sand"]:
			await capture_directions(board, scenario)
		enabled.button_pressed = false
		expect(board.call("ReadOverflowTiles") == 0 and not board.get_node("TileGrid").visible,
			"Disabling overflow revealed the gameplay grid or left overflow visible.")
		await capture(scenario + "-disabled")
		enabled.button_pressed = true
		grid.button_pressed = true

	game.call("LoadOverflowReview", "overflow-snow-grass")
	grid.button_pressed = false
	coverage.button_pressed = true
	var canvas := board.get_node("TerrainOverflow") as Node2D
	expect(canvas.material is ShaderMaterial, "The overflow shader did not bind.")
	var material := canvas.material as ShaderMaterial
	var lookup := material.get_shader_parameter("source_tiles") as Texture2D
	expect(lookup != null and lookup.get_size() == Vector2(24, 10), "The donor lookup is missing or the wrong size.")
	var atlas := material.get_shader_parameter("paint_atlas") as Texture2D
	expect(atlas != null and atlas.get_size() == Vector2(1040, 264), "The painted atlas is missing or the wrong size.")
	if atlas != null:
		check_paint(atlas.get_image())
	var image := await board_image(board)
	var snow_pixel := sample(image, Vector2(0.5, 2.08))
	expect(snow_pixel.b > snow_pixel.g + .22, "The snow mask did not render inside the receiving row.")
	for x in range(1, 12):
		var left := sample(image, Vector2(x - .018, 2.075))
		var right := sample(image, Vector2(x + .018, 2.075))
		expect(left.b > left.g + .18 and right.b > right.g + .18, "The long overflow edge broke at tile seam %d." % x)
	await capture("overflow-long-coverage")
	for scenario in ["overflow-snow-grass", "overflow-snow-sand", "overflow-grass-sand"]:
		game.call("LoadOverflowReview", scenario)
		var directions := await board_image(board)
		for position in [Vector2(1.5, 9.055), Vector2(0.945, 8.5), Vector2(1.5, 7.945), Vector2(2.055, 8.5)]:
			var pixel := sample(directions, position)
			var correct := pixel.g > pixel.r + .25 if scenario == "overflow-grass-sand" else pixel.b > pixel.g + .22
			expect(correct, "Incorrect painted cardinal attachment for %s at %s." % [scenario, position])
	coverage.button_pressed = false

	game.call("LoadOverflowReview", "overflow-mixed")
	grass.button_pressed = false
	await capture("overflow-mixed-snow-only")
	snow.button_pressed = false
	grass.button_pressed = true
	await capture("overflow-mixed-grass-only")
	snow.button_pressed = true
	diagonals.button_pressed = false
	await capture("overflow-mixed-cardinal-only")
	diagonals.button_pressed = true

	game.call("LoadOverflowReview", "overflow-water")
	var water := board.get_node("WaterSurface") as Node2D
	var water_material := water.material as ShaderMaterial
	var depth_texture: Texture2D = water_material.get_shader_parameter("shore_distance")
	var bank_on: Texture2D = water_material.get_shader_parameter("shoreline_tiles")
	enabled.button_pressed = false
	expect(water_material.get_shader_parameter("shore_distance") == depth_texture and
		water_material.get_shader_parameter("shoreline_tiles") != bank_on, "Overflow must only replace the shoreline family lookup.")
	enabled.button_pressed = true
	board.call("SetWaterReviewMode", 8)
	await capture("overflow-water-static")
	expect(water.material == null and water.visible, "Ground overflow broke static water.")
	board.call("SetWaterReviewMode", 0)

	game.call("LoadOverflowReview", "overflow-damage")
	board.call("SetCastleTiling", true)
	var healthy := board.call("ReadOverflowTiles") as int
	await capture("overflow-objects-and-connected-castles")
	for stage in range(1, 4):
		game.call("SetOverflowReviewDamage", stage)
		expect(board.call("ReadGroundDamage", 3, 1) == stage and board.call("ReadOverflowTiles") < healthy,
			"Damage failed to suppress an outgoing or incoming overflow.")
		if stage == 1:
			expect(board.call("ReadOverflowUpdatedTiles") < healthy, "Damage updated the entire overflow layout.")
		await capture("overflow-damage-stage-%d" % stage)
	game.call("SetOverflowReviewDamage", 0)
	expect(board.call("ReadOverflowTiles") == healthy, "Restoring ground did not restore overflow.")
	depth.value = 34.0
	game.call("RestartMatch")
	await settle()
	expect(depth.value == 34.0 and not grid.button_pressed, "Restart cleared overflow tuning.")
	menu.find_child("TerrainOverflowReset", true, false).pressed.emit()
	expect(depth.value == 20.0 and grid.button_pressed and enabled.button_pressed, "Section reset missed overflow controls.")
	grass.button_pressed = false
	menu.find_child("Reset", true, false).pressed.emit()
	expect(grass.button_pressed, "Global reset missed the overflow section.")
	if not failed:
		print("Verified painted directional overflow, atlas seams and padding, damage locality, shoreline depth invariance and F12 lifecycle.")
	quit(1 if failed else 0)

func sample(image: Image, board_point: Vector2) -> Color:
	var pixel := Vector2i(board_point * Vector2(image.get_size()) / Vector2(12, 10))
	return image.get_pixelv(pixel)

func check_paint(image: Image) -> void:
	var seams_and_guards := true
	var opaque_attachment := true
	var soft_edge := false
	for row: int in range(4):
		var top := row * 66
		var reference_top := 0 if row < 2 else 132
		for component: int in range(8):
			var left := component * 130
			for y: int in range(top + 1, top + 65):
				var endpoint := image.get_pixel(1, reference_top + y - top)
				seams_and_guards = seams_and_guards and image.get_pixel(left, y) == endpoint and \
					image.get_pixel(left + 1, y) == endpoint and image.get_pixel(left + 128, y) == endpoint and \
					image.get_pixel(left + 129, y) == endpoint
			for x: int in range(left + 1, left + 129):
				opaque_attachment = opaque_attachment and image.get_pixel(x, top + 1).a == 1.0 and \
					image.get_pixel(x, top + 64) == Color(0, 0, 0, 0)
				seams_and_guards = seams_and_guards and image.get_pixel(x, top) == image.get_pixel(x, top + 1) and \
					image.get_pixel(x, top + 65) == image.get_pixel(x, top + 64)
			for y: int in range(top + 2, top + 64):
				var alpha := image.get_pixel(left + 60, y).a
				soft_edge = soft_edge or (alpha > 0.0 and alpha < 1.0)
	expect(seams_and_guards and opaque_attachment and soft_edge, "Paint atlas endpoints, transparent guard or alpha ramp changed on import.")

func capture_directions(board: Control, name: String) -> void:
	var image := await board_image(board)
	var pitch := Vector2(image.get_size()) / Vector2(12, 10)
	var views := {"north": Vector2(1.0, 8.5), "east": Vector2(0.5, 8.0),
		"south": Vector2(1.0, 7.5), "west": Vector2(1.5, 8.0)}
	for direction: String in views:
		var crop := image.get_region(Rect2i(Vector2i(views[direction] * pitch), Vector2i(pitch)))
		expect(crop.save_png(output.path_join(name + "-" + direction + ".png")) == OK, "Could not capture " + direction)

func board_image(board: Control) -> Image:
	await settle()
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	var grid: Rect2 = board.call("GetRenderedGridBounds")
	var transform := board.get_global_transform_with_canvas()
	var pixels := Vector2(image.get_size()) / root.get_visible_rect().size
	return image.get_region(Rect2i(Vector2i(((transform * grid.position) * pixels).ceil()),
		Vector2i((transform.basis_xform(grid.size) * pixels).floor())))

func capture(name: String) -> void:
	await settle()
	if not output.is_empty():
		await RenderingServer.frame_post_draw
		expect(root.get_texture().get_image().save_png(output.path_join(name + ".png")) == OK, "Could not capture " + name)

func settle() -> void:
	for i in range(4):
		await process_frame

func expect(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
