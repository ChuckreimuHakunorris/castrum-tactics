extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
var output := ""
var failed := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_BRIDGE_SCREENSHOTS")
	root.size = Vector2i(900, 650)
	var game := SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "great-divide")
	root.add_child(game)
	await settle()
	var board := game.get_node("%BoardRenderer") as Control
	await capture("great-divide")
	var water := board.get_node("WaterSurface") as Node2D
	if water == null or not water.material is ShaderMaterial:
		expect(false, "The bridge is missing its animated water mesh.")
		quit(1)
		return

	for shape: String in ["ew", "ns"]:
		game.call("LoadBridgeReview", shape, 1, 1, "grass", 0)
		await capture(shape + "-isolated")
		for width in range(1, 5):
			var environment := "grass" if width < 3 else ("snow" if width == 3 else "mixed")
			game.call("LoadBridgeReview", shape, width, 3, environment, 0)
			await capture("%s-width-%d" % [shape, width])
			expect(board.call("ReadBridgeRailingCount") == 6, "A three-deck span must have only six exterior railings.")
			if width < 2:
				continue
			var material := water.material as ShaderMaterial
			if material == null:
				expect(false, "A wide bridge lost its water renderer.")
				continue
			var depth: Texture2D = material.get_shader_parameter("shore_distance")
			var atlas: int = board.call("ReadWaterAtlasIndex", 3, 3 if width > 2 or shape == "ns" else 2)
			game.call("SetBridgeReviewDamage", 1)
			await capture("%s-wide-damaged-%d" % [shape, width])
			expect(board.call("ReadBridgeRailingCount") == 6 and depth == material.get_shader_parameter("shore_distance") and
				atlas == board.call("ReadWaterAtlasIndex", 3, 3 if width > 2 or shape == "ns" else 2),
				"Bridge damage changed the railing count or water geometry.")
		game.call("LoadBridgeReview", shape, 3, 5, "mixed", 1)
		await capture(shape + "-long-and-wide")

	game.call("LoadBridgeReview", "damage", 0, 0, "grass", 1)
	await capture("damage-stages")
	await check_damage(board, water)
	board.call("SetWaterReviewMode", 8)
	await capture("static-fallback")
	expect(water.material == null, "The bridge fallback still uses the water shader.")
	var dry := await board_image(board)
	var opening := tile_rect(dry, Vector2(7.3, 1.3), Vector2(0.4, 0.4), Vector2(10, 8))
	var opening_color := dry.get_pixelv(opening.get_center())
	expect(opening_color.b > opening_color.r and opening_color.g > opening_color.r,
		"The destroyed deck does not expose statically rendered water.")
	board.call("SetWaterReviewMode", 0)

	game.call("LoadBridgeReview", "irregular", 0, 0, "mixed", 1)
	await capture("irregular-mixed")
	await check_menu(game, board)
	if not output.is_empty():
		root.size = Vector2i(1440, 950)
		game.call("LoadBridgeReview", "damage", 0, 0, "snow", 1)
		await capture("damage-close-up")
		game.call("LoadBridgeReview", "ns", 4, 3, "mixed", 1)
		await capture("interior-close-up")
	if not failed:
		print("Verified native bridge widths, orientations, water-filled holes, grave and reflection cleanup, fallback and F12 settings.")
	quit(1 if failed else 0)

func check_damage(board: Control, water: Node2D) -> void:
	expect(board.call("ReadGroundDamage", 7, 1) == 3 and not board.call("ReadPieceSpriteVisible", 7, 1) and
		not board.call("ReadPieceSpriteVisible", 7, 4), "A destroyed bridge still displays its grave.")
	expect(board.call("ReadPieceSpriteVisible", 5, 1) and board.call("ReadPieceSpriteVisible", 0, 6),
		"An ordinary grave or surviving bridge grave was hidden.")
	var material := water.material as ShaderMaterial
	var reflections: Texture2D = material.get_shader_parameter("reflected_tiles")
	if reflections == null:
		expect(false, "The normal bridge grave does not reflect.")
	else:
		var reflection_data := reflections.get_image()
		expect(reflection_data.get_pixel(7 * 3, 2).b == 0.0 and reflection_data.get_pixel(5 * 3, 2).b > 0.0,
			"The destroyed bridge grave leaked into reflections.")
	var first := await board_image(board)
	await create_timer(0.25).timeout
	var second := await board_image(board)
	var hole := tile_rect(first, Vector2(7.3, 1.3), Vector2(0.4, 0.4), Vector2(10, 8))
	expect(first.get_region(hole).get_data() != second.get_region(hole).get_data(), "Water stopped animating through the destroyed deck.")

func check_menu(game: Node, board: Control) -> void:
	var event := InputEventKey.new()
	event.keycode = KEY_F12
	event.pressed = true
	game.call("_UnhandledKeyInput", event)
	var menu := game.get_node("DebugMenu") as Window
	var header := menu.find_child("BridgesHeader", true, false) as Button
	var rails := menu.find_child("bridge_railings", true, false) as CheckButton
	var markers := menu.find_child("bridge_markers", true, false) as CheckButton
	var height := menu.find_child("bridge_horizontal_height", true, false) as HSlider
	var width := menu.find_child("bridge_vertical_width", true, false) as HSlider
	var reset := menu.find_child("BridgesReset", true, false) as Button
	expect(not header.button_pressed and rails.button_pressed and not markers.button_pressed and
		is_equal_approx(height.value, 20.0) and absf(width.value - 12.109375) < 0.01, "Unexpected bridge defaults.")
	header.button_pressed = true
	await settle()
	var scroll := header.get_parent().get_parent() as ScrollContainer
	scroll.ensure_control_visible(reset)
	await capture("bridges-debug-menu")
	menu.hide()
	board.call("SetWaterReviewMode", 1)
	game.call("LoadBridgeReview", "ew", 3, 3, "mixed", 0)
	var normal := await board_image(board)
	var sample_at := tile_rect(normal, Vector2(2.1, 1.82), Vector2(0.8, 0.15), Vector2(8, 8))
	rails.button_pressed = false
	var off := await board_image(board)
	expect(normal.get_region(sample_at).get_data() != off.get_region(sample_at).get_data(), "Disabling the railing left artwork over the water.")
	var deck := tile_rect(normal, Vector2(2.1, 2.1), Vector2(0.8, 0.8), Vector2(8, 8))
	expect(normal.get_region(deck).get_data() == off.get_region(deck).get_data(), "Railing pixels entered the bridge square.")
	rails.button_pressed = true
	markers.button_pressed = true
	height.value = 30
	width.value = 17
	await capture("adjusted-horizontal")
	game.call("LoadBridgeReview", "ns", 3, 3, "snow", 0)
	await capture("adjusted-vertical")
	expect(height.value == 30.0 and width.value == 17.0 and markers.button_pressed,
		"Bridge adjustments were lost when replacing the layout.")
	await capture("railing-markers")
	reset.pressed.emit()
	expect(rails.button_pressed and not markers.button_pressed and height.value == 20.0 and absf(width.value - 12.109375) < 0.01,
		"Bridge section reset failed.")
	rails.button_pressed = false
	menu.find_child("Reset", true, false).pressed.emit()
	expect(rails.button_pressed, "Global reset did not restore railings.")
	board.call("SetWaterReviewMode", 0)

func tile_rect(image: Image, position: Vector2, extent: Vector2, dimensions: Vector2) -> Rect2i:
	var pitch := Vector2(image.get_size()) / dimensions
	return Rect2i(Vector2i(position * pitch), Vector2i(extent * pitch))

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
		expect(root.get_texture().get_image().save_png(output.path_join(name + ".png")) == OK, "Could not save " + name)

func settle() -> void:
	await process_frame
	await process_frame
	await process_frame

func expect(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
