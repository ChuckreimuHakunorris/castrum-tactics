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
	# Isolate railing changes in pixel comparisons while retaining the idle shader.
	board.call("SetKnightIdleReviewTime", 0.6)
	await capture("great-divide")
	var water := board.get_node("WaterSurface") as Node2D
	if water == null or not water.material is ShaderMaterial:
		expect(false, "The bridge is missing its animated water mesh.")
		quit(1)
		return

	if not output.is_empty():
		root.size = Vector2i(1440, 950)
		var material := water.material as ShaderMaterial
		board.call("SetWaterReviewMode", 1)
		await capture("great-divide-railing-reflection")
		await capture_board_region(board, "great-divide-railing-detail", Rect2(4, 4, 4, 4), Vector2(12, 12))
		material.set_shader_parameter("has_railing_reflections", false)
		await capture("great-divide-railing-reflection-off")
		await capture_board_region(board, "great-divide-railing-detail-off", Rect2(4, 4, 4, 4), Vector2(12, 12))
		material.set_shader_parameter("has_railing_reflections", true)
		board.call("SetWaterReviewMode", 0)
		root.size = Vector2i(900, 650)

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
	await check_lower_rail_overlap(game, board)
	await check_railing_reflection(game, board, water)
	if not output.is_empty():
		root.size = Vector2i(1440, 950)
		game.call("LoadBridgeReview", "damage", 0, 0, "snow", 1)
		await capture("damage-close-up")
		game.call("LoadBridgeReview", "ns", 4, 3, "mixed", 1)
		await capture("interior-close-up")
	if not failed:
		print("Verified native bridge orientations, water-filled holes, lower-railing overlap and reflection layering, fallback and F12 settings.")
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
		var grave_art := (load("res://Assets/Sprites/Board/grave.png") as Texture2D).get_image()
		var grave := reflection_data.get_pixel(5 * 3 + 1, 2)
		var visible_bottom := float(grave_art.get_used_rect().end.y) / grave_art.get_height()
		expect(is_equal_approx(grave.g + (1.0 - visible_bottom) * grave.a, 0.0) and
			is_equal_approx(reflection_data.get_pixel(1 * 3 + 1, 2).g, 0.03) and
			is_equal_approx(reflection_data.get_pixel(3 * 3 + 1, 2).g, 0.01),
			"Only the bridge grave reflection should trim the gap at the waterline.")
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
	var water := board.get_node("WaterSurface") as Node2D
	var material := water.material as ShaderMaterial
	var reflection_mask: Texture2D = material.get_shader_parameter("railing_reflection_tiles")
	material.set_shader_parameter("object_reflections_enabled", false)
	var normal := await board_image(board)
	var sample_at := tile_rect(normal, Vector2(2.1, 1.82), Vector2(0.8, 0.15), Vector2(8, 8))
	rails.button_pressed = false
	var off := await board_image(board)
	expect(not material.get_shader_parameter("has_railing_reflections"), "Disabling railings left their reflections enabled.")
	expect(normal.get_region(sample_at).get_data() != off.get_region(sample_at).get_data(), "Disabling the railing left artwork over the water.")
	var deck := tile_rect(normal, Vector2(2.1, 2.1), Vector2(0.8, 0.8), Vector2(8, 8))
	expect(normal.get_region(deck).get_data() == off.get_region(deck).get_data(), "The upper railing entered the bridge square.")
	var lower_inside := tile_rect(normal, Vector2(2.1, 4.82), Vector2(0.8, 0.16), Vector2(8, 8))
	var lower_outside := tile_rect(normal, Vector2(2.1, 5.04), Vector2(0.8, 0.13), Vector2(8, 8))
	expect(normal.get_region(lower_inside).get_data() != off.get_region(lower_inside).get_data() and
		normal.get_region(lower_outside).get_data() == off.get_region(lower_outside).get_data(),
		"The lower railing must stay inside the bottom edge of the deck.")
	rails.button_pressed = true
	material.set_shader_parameter("object_reflections_enabled", true)
	markers.button_pressed = true
	height.value = 30
	width.value = 17
	expect(material.get_shader_parameter("has_railing_reflections") and
		is_equal_approx(material.get_shader_parameter("railing_reflection_height"), 0.30) and
		reflection_mask == material.get_shader_parameter("railing_reflection_tiles"),
		"Live thickness tuning lost or rebuilt the railing reflection mask.")
	await capture("adjusted-horizontal")
	game.call("LoadBridgeReview", "ns", 3, 3, "snow", 0)
	await capture("adjusted-vertical")
	var lower_rails := board.get_node("LowerBridgeRailings") as Node2D
	expect(not lower_rails.visible, "A vertical crossing left the previous lower rails visible.")
	expect(not material.get_shader_parameter("has_railing_reflections"), "A vertical crossing kept the lower rail reflections.")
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

func check_lower_rail_overlap(game: Node, board: Control) -> void:
	game.call("LoadBridgeReview", "damage", 0, 0, "grass", 1)
	board.call("SetWaterReviewMode", 1)
	await capture("lower-railing-overlap")
	var normal := await board_image(board)
	var overlay := board.get_node("LowerBridgeRailings") as Node2D
	var materials: Array[ShaderMaterial] = []
	for child in overlay.get_children():
		if child.visible:
			materials.append(child.material as ShaderMaterial)
	expect(materials.size() == 3, "The lower rails must mask the knight, castle and surviving grave.")
	for material in materials:
		material.set_shader_parameter("overlap_opacity", 1.0)
	var opaque := await board_image(board)
	for material in materials:
		material.set_shader_parameter("overlap_opacity", 0.0)
	var clear := await board_image(board)
	for material in materials:
		material.set_shader_parameter("overlap_opacity", 0.5)
	for x in [1, 3, 5]:
		var strip := tile_rect(normal, Vector2(x + 0.02, 1.81), Vector2(0.96, 0.18), Vector2(10, 8))
		var overlap := 0
		var unchanged := 0
		var halfway := 0
		for px in range(strip.position.x, strip.end.x):
			for py in range(strip.position.y, strip.end.y):
				var filled := opaque.get_pixel(px, py)
				var open := clear.get_pixel(px, py)
				if rgb_difference(filled, open) > 0.08:
					overlap += 1
					if rgb_difference(normal.get_pixel(px, py), filled.lerp(open, 0.5)) < 0.025:
						halfway += 1
				elif filled == open and normal.get_pixel(px, py) == filled:
					unchanged += 1
		expect(overlap > 12 and unchanged > 12 and halfway >= overlap * 0.9,
			"Lower rail on tile %d did not preserve the silhouette at half opacity (%d/%d)." % [x, halfway, overlap])
	var destroyed := tile_rect(normal, Vector2(7.02, 1.81), Vector2(0.96, 0.18), Vector2(10, 8))
	expect(normal.get_region(destroyed).get_data() == clear.get_region(destroyed).get_data(),
		"A suppressed bridge grave attenuated the lower rail.")
	board.call("SetWaterReviewMode", 0)

func check_railing_reflection(game: Node, board: Control, water: Node2D) -> void:
	if not output.is_empty():
		root.size = Vector2i(1440, 950)
	game.call("LoadBridgeReview", "damage", 0, 0, "grass", 1)
	board.call("SetWaterReviewMode", 1)
	var material := water.material as ShaderMaterial
	var mask: Texture2D = material.get_shader_parameter("railing_reflection_tiles")
	if mask == null or not material.get_shader_parameter("has_railing_reflections"):
		expect(false, "The lower rail did not register a reflection.")
		return
	var targets := mask.get_image()
	for y in range(targets.get_height()):
		for x in range(targets.get_width()):
			expect((targets.get_pixel(x, y).r > 0.0) == (y == 2 and x in [1, 3, 5, 7]),
				"Unexpected railing reflection target at (%d, %d)." % [x, y])

	await capture("railing-reflection-over-pieces")
	await capture_board_region(board, "railing-over-pieces-detail", Rect2(0.65, 0.86, 5.85, 2.12), Vector2(10, 8))
	material.set_shader_parameter("has_railing_reflections", false)
	await capture("railing-reflection-over-pieces-off")
	await capture_board_region(board, "railing-over-pieces-detail-off", Rect2(0.65, 0.86, 5.85, 2.12), Vector2(10, 8))
	material.set_shader_parameter("has_railing_reflections", true)

	var strength: float = material.get_shader_parameter("object_reflection_strength")
	var fade: float = material.get_shader_parameter("object_reflection_fade")
	material.set_shader_parameter("object_reflection_strength", 1.0)
	material.set_shader_parameter("object_reflection_fade", 0.0)
	var combined := await board_image(board)
	material.set_shader_parameter("has_railing_reflections", false)
	var pieces := await board_image(board)
	material.set_shader_parameter("has_reflection_sources", false)
	var water_only := await board_image(board)
	material.set_shader_parameter("has_railing_reflections", true)
	var rail := await board_image(board)
	material.set_shader_parameter("object_reflection_fade", fade)
	var rail_with_object_fade := await board_image(board)
	var strip := tile_rect(combined, Vector2(3.08, 2.035), Vector2(0.84, 0.15), Vector2(10, 8))
	expect(rail.get_region(strip).get_data() == rail_with_object_fade.get_region(strip).get_data(),
		"The object reflection fade changed the railing reflection.")
	var far_edge := tile_rect(rail, Vector2(3.08, 2.15), Vector2(0.84, 0.045), Vector2(10, 8))
	expect(rail.get_region(far_edge).get_data() != water_only.get_region(far_edge).get_data(),
		"The far edge of the mirrored railing did not render.")
	var front_pixels := 0
	var gaps := 0
	for x in range(strip.position.x, strip.end.x):
		for y in range(strip.position.y, strip.end.y):
			var behind := pieces.get_pixel(x, y)
			var empty := water_only.get_pixel(x, y)
			if rgb_difference(behind, empty) < 0.08:
				continue
			var in_front := combined.get_pixel(x, y)
			var alone := rail.get_pixel(x, y)
			if rgb_difference(alone, empty) > 0.08 and rgb_difference(in_front, alone) < 0.02:
				front_pixels += 1
			elif alone == empty and in_front == behind:
				gaps += 1
	expect(front_pixels > 10 and gaps > 10, "The railing must cover the reflected castle at opaque texels and reveal it through gaps.")
	var farther := tile_rect(combined, Vector2(3.1, 2.25), Vector2(0.8, 0.45), Vector2(10, 8))
	expect(combined.get_region(farther).get_data() == pieces.get_region(farther).get_data(),
		"The railing reflection exceeded its mirrored height.")
	material.set_shader_parameter("has_railing_reflections", false)
	material.set_shader_parameter("has_reflection_sources", true)
	var faded_pieces := await board_image(board)
	expect(faded_pieces.get_region(farther).get_data() != pieces.get_region(farther).get_data(),
		"The Reflection fade setting stopped affecting reflected pieces.")
	material.set_shader_parameter("has_railing_reflections", true)
	material.set_shader_parameter("object_reflection_strength", strength)
	board.call("SetWaterReviewMode", 0)

func rgb_difference(a: Color, b: Color) -> float:
	return maxf(absf(a.r - b.r), maxf(absf(a.g - b.g), absf(a.b - b.b)))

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

func capture_board_region(board: Control, name: String, area: Rect2, dimensions: Vector2) -> void:
	if not output.is_empty():
		var image := await board_image(board)
		var crop := image.get_region(tile_rect(image, area.position, area.size, dimensions))
		expect(crop.save_png(output.path_join(name + ".png")) == OK, "Could not save " + name)

func settle() -> void:
	await process_frame
	await process_frame
	await process_frame

func expect(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
