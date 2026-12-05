extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
const COUNTS := {
	"isolated": 1, "horizontal": 4, "vertical": 4, "diagonal": 2,
	"line": 7, "l": 6, "small": 9, "nine": 21,
}
var game: Node
var board: Control
var menu: Window
var output := ""

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_FOREST_SCREENSHOTS")
	root.size = Vector2i(900, 650)
	game = SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "open-meadow")
	root.add_child(game)
	await settle()
	board = game.get_node("%BoardRenderer")
	if not await verify():
		quit(1)
		return
	game.queue_free()
	await process_frame
	for id in ["demonstration", "great-divide"]:
		game = SCENE.instantiate()
		game.set("Mode", 1)
		game.set("MapIdOverride", id)
		root.add_child(game)
		await settle()
		board = game.get_node("%BoardRenderer")
		if not require(count() > 0, "Shipped forest sidecar did not render on " + id):
			quit(1)
			return
		await capture(id + "-landscape")
		game.queue_free()
		await process_frame
	print("Verified connected forests, all placement fixtures, mirrored tree reflections and the Debug Menu lifecycle.")
	quit()

func verify() -> bool:
	var phase: String = game.get_node("%Phase").text
	await open_debug()
	menu = game.get_node_or_null("DebugMenu") as Window
	if not require(menu != null and menu.visible and menu.title == "Debug Menu" and count() == 0,
		"F12 must open the general menu on a dry map."):
		return false
	for group in ["WaterSurface", "Reflections", "Foam", "Forests", "Castles"]:
		if not require(not menu.find_child(group + "Controls", true, false).visible, "A section began expanded."):
			return false
	await capture("menu-collapsed")
	var forest_header := menu.find_child("ForestsHeader", true, false) as Button
	var water_header := menu.find_child("WaterSurfaceHeader", true, false) as Button
	forest_header.button_pressed = true
	await settle()
	await capture("menu-forest")
	water_header.button_pressed = true
	if not require(menu.find_child("ForestsControls", true, false).visible and menu.find_child("WaterSurfaceControls", true, false).visible,
		"Sections must expand independently."):
		return false
	await settle()
	await capture("menu-multiple")
	water_header.button_pressed = false
	slider("shore_foam_strength").value = 0.50
	checkbox("forest_connections").button_pressed = false
	forest_header.button_pressed = false
	menu.close_requested.emit()
	await settle()
	await open_debug()
	if not require(menu == game.get_node("DebugMenu") and not forest_header.button_pressed and
		not checkbox("forest_connections").button_pressed and game.get_node("%Phase").text == phase,
		"Closing or collapsing the menu changed its values, expansion, or the match."):
		return false
	forest_header.button_pressed = true
	menu.close_requested.emit()
	await fixture("water")
	if not require(count() == 7, "Tuning from a dry board did not carry to the wet board."):
		return false
	var water: ShaderMaterial = board.get_node("WaterSurface").material
	if not require(is_equal_approx(water.get_shader_parameter("shore_foam_strength"), 0.50),
		"Water adjustment from a dry board did not bind to the current material."):
		return false
	menu.find_child("ForestsReset", true, false).pressed.emit()
	if not require(count() == 12 and is_equal_approx(water.get_shader_parameter("shore_foam_strength"), 0.50),
		"The forest reset must restore the five eligible connectors by the water."):
		return false
	menu.find_child("FoamReset", true, false).pressed.emit()
	menu.find_child("Reset", true, false).pressed.emit()
	if not require(is_equal_approx(water.get_shader_parameter("shore_foam_strength"), 0.75) and
		is_equal_approx(slider("object_reflection_strength").value, 0.80) and
		is_equal_approx(slider("min_opacity").value, 0.57), "Global defaults no longer match the approved water build."):
		return false
	await settle()
	await capture("water-landscape")
	if not require(board.call("ReadWaterReflectionCount") == 4,
		"Only primary trees immediately north of water should reflect."):
		return false
	var metadata: Texture2D = water.get_shader_parameter("reflected_tiles")
	var lookup := metadata.get_image()
	if not require(lookup.get_pixel(12, 3).b == 128.0 and lookup.get_pixel(12, 3).a == 126.0,
		"The water lookup did not reuse the isolated tree texture."):
		return false
	checkbox("forest_mirror").button_pressed = true
	await settle()
	lookup = metadata.get_image()
	var mirrored := false
	for x in range(4, 8):
		mirrored = mirrored or lookup.get_pixel(x * 3 + 2, 3).a == 2.0
	if not require(mirrored, "Mirrored trees did not pass their orientation to the reflection shader."):
		return false
	slider("forest_primary_size").value = 125.0
	await settle()
	lookup = metadata.get_image()
	if not require(is_equal_approx(lookup.get_pixel(13, 3).a, 1.25 * 126.0 / 128.0), "Reflection footprint did not follow the tree size."):
		return false
	menu.find_child("Reset", true, false).pressed.emit()
	root.size = Vector2i(460, 820)
	await settle()
	await capture("water-portrait")
	root.size = Vector2i(900, 650)
	await settle()

	for pattern: String in COUNTS:
		await fixture(pattern)
		if not require(count() == COUNTS[pattern], "Unexpected placement count for " + pattern):
			return false
		await capture(pattern, true)
		if pattern in ["horizontal", "vertical"]:
			checkbox("forest_markers").button_pressed = true
			checkbox("forest_boundaries").button_pressed = true
			await settle()
			await capture(pattern + "-markers", true)
			menu.find_child("ForestsReset", true, false).pressed.emit()
	await fixture("dense")
	await capture("dense", true)
	await fixture("rim")
	await capture("rim", true)
	await fixture("small")
	checkbox("forest_connections").button_pressed = false
	await settle()
	await capture("primary-only", true)
	menu.find_child("ForestsReset", true, false).pressed.emit()
	for size in [60, 80, 95, 110]:
		slider("forest_connecting_size").value = size
		await settle()
		await capture("size-%03d" % size, true)
	menu.find_child("ForestsReset", true, false).pressed.emit()
	checkbox("forest_markers").button_pressed = true
	for offset in [0.25, 0.375, 0.50]:
		slider("forest_offset").value = offset
		await settle()
		await capture("offset-%03d" % roundi(offset * 1000), true)
	menu.find_child("ForestsReset", true, false).pressed.emit()
	checkbox("forest_enabled").button_pressed = false
	await settle()
	if not require(count() == 0, "Legacy forest mode still drew the tree mesh."):
		return false
	await capture("legacy", true)
	menu.find_child("ForestsReset", true, false).pressed.emit()
	if not require(count() == 9, "Reset did not restore the forest mesh."):
		return false
	return await verify_piece_overlap()

func verify_piece_overlap() -> bool:
	await fixture("piece-overlap")
	var overlay := board.get_node_or_null("ForestPieceOverlay") as Node2D
	if not require(overlay != null and overlay.get_child_count() >= 3, "All three piece shapes need foreground connectors."):
		return false
	# Keep animated indicators out of the pixel comparison.
	var legal := board.get_node("LegalTargets") as Node2D
	await capture("piece-overlap")
	legal.hide()
	overlay.hide()
	board.call("SetKnightIdleReviewTime", 0.6)
	var baseline := await read_view()
	overlay.show()
	var half := await read_view()
	for mesh: MeshInstance2D in overlay.get_children():
		(mesh.material as ShaderMaterial).set_shader_parameter("overlap_opacity", 1.0)
	var full := await read_view()
	for mesh: MeshInstance2D in overlay.get_children():
		(mesh.material as ShaderMaterial).set_shader_parameter("overlap_opacity", 0.5)
	legal.show()
	board.call("SetKnightIdleReviewTime", -1.0)

	var grid: Rect2 = board.call("GetRenderedGridBounds")
	var transform := board.get_global_transform_with_canvas()
	var scale := Vector2(half.get_size()) / root.get_visible_rect().size
	var bounds := Rect2((transform * grid.position) * scale, (transform * grid.end - transform * grid.position) * scale)
	var pitch := bounds.size / Vector2(10, 8)
	var hits := {1: 0, 4: 0, 7: 0}
	for y in range(ceili(bounds.position.y), floori(bounds.end.y)):
		for x in range(ceili(bounds.position.x), floori(bounds.end.x)):
			var before := baseline.get_pixel(x, y)
			var after := half.get_pixel(x, y)
			var solid := full.get_pixel(x, y)
			if color_distance(before, solid) < 0.04:
				continue
			var tile := Vector2i(((Vector2(x + 0.5, y + 0.5) - bounds.position) / pitch).floor())
			if not require(tile.y == 2 and hits.has(tile.x), "A connector affected a rear piece or terrain."):
				return false
			if not require(color_distance(after, before.lerp(solid, 0.5)) < 0.025,
				"The foreground tree did not blend at half opacity."):
				return false
			hits[tile.x] += 1
	return require(hits[1] > 10 and hits[4] > 10 and hits[7] > 10,
		"The knight, castle and grave must each contain visible foreground overlap.")

func read_view() -> Image:
	await settle()
	await RenderingServer.frame_post_draw
	return root.get_texture().get_image()

func color_distance(a: Color, b: Color) -> float:
	return maxf(absf(a.r - b.r), maxf(absf(a.g - b.g), absf(a.b - b.b)))

func fixture(pattern: String) -> void:
	game.call("LoadForestReview", "forest-" + pattern)
	await settle()

func open_debug() -> void:
	root.grab_focus()
	var event := InputEventKey.new()
	event.keycode = KEY_F12
	event.pressed = true
	Input.parse_input_event(event)
	await settle()
	event.pressed = false
	Input.parse_input_event(event)
	await settle()

func slider(field: String) -> HSlider:
	return menu.find_child(field, true, false) as HSlider

func checkbox(field: String) -> CheckButton:
	return menu.find_child(field, true, false) as CheckButton

func count() -> int:
	return board.call("ReadForestTreeCount")

func settle() -> void:
	for frame in range(3):
		await process_frame

func capture(label: String, crop := false) -> void:
	if output.is_empty():
		return
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	if crop:
		var grid: Rect2 = board.call("GetRenderedGridBounds")
		var origin := board.get_global_transform_with_canvas() * grid.position
		var scale := Vector2(image.get_size()) / root.get_visible_rect().size
		image = image.get_region(Rect2i(Vector2i(origin * scale), Vector2i(grid.size * scale)))
	if image.save_png(output.path_join(label + ".png")) != OK:
		push_error("Could not save " + label)
		quit(1)

func require(condition: bool, message: String) -> bool:
	if not condition:
		push_error(message)
	return condition
