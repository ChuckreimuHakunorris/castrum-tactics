extends SceneTree

const MATCH_SCENE := preload("res://Scenes/main.tscn")
const MAPS := ["great-divide", "blockhouse", "island-keep", "twin-basins", "river-bend", "crownfall-basin"]
var output := ""
var baseline := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_WATER_SCREENSHOTS")
	baseline = OS.get_environment("CASTRUM_WATER_BASELINE") == "1"
	root.size = Vector2i(900, 650)
	for id: String in MAPS:
		var game := MATCH_SCENE.instantiate()
		game.set("Mode", 1)
		game.set("MapIdOverride", id)
		root.add_child(game)
		await settle()
		var board: Control = game.get_node("%BoardRenderer")
		await save_frame(id + "-landscape")
		if not baseline and id in ["great-divide", "blockhouse", "twin-basins"]:
			root.size = Vector2i(460, 820)
			await settle()
			await save_frame(id + "-portrait")
			root.size = Vector2i(900, 650)
			await settle()
		if not baseline and id == "great-divide":
			if not await check_surface(game, board):
				quit(1)
				return
			if not OS.has_feature("mobile") and OS.is_debug_build() and not await check_tuning(game, board):
				quit(1)
				return
		game.queue_free()
		await process_frame
	print("Water review renders completed on the native viewport.")
	quit()

func check_surface(game: Node, board: Control) -> bool:
	var layer: Node2D = board.get_node_or_null("WaterSurface")
	if not require(layer != null and layer.material is ShaderMaterial, "Compatibility water shader fell back during normal rendering."):
		return false
	var water_index: int = board.call("ReadWaterAtlasIndex", 5, 4)
	if not require(water_index >= 0 and board.call("ReadWaterAtlasIndex", 5, 5) >= 0 and
		board.call("ReadWaterAtlasIndex", 6, 4) == -1, "Bridge or adjacent dry forest was classified incorrectly."):
		return false
	game.get_node("%NewMatch").pressed.emit()
	await settle()
	var dialog: ConfirmationDialog = game.get_node("ConfirmNewMatch")
	var preview := dialog.get_node("Content/Settings/MapSelection/Preview/Board")
	if not require(preview.call("GetWaterAtlasIndex", 5, 4) == water_index, "Picker and board disagree on shoreline geometry."):
		return false
	await save_frame("great-divide-picker")
	if not await check_cached_map_switch(game, board, dialog, preview):
		return false
	board.call("SetWaterReviewMode", 1)
	await settle()
	var static_a := await board_image(board)
	await create_timer(0.16).timeout
	var static_b := await board_image(board)
	if not require(static_a.get_data() == static_b.get_data() and not layer.material.get_shader_parameter("animation_enabled"),
		"Static water moved between frames."):
		return false
	await save_frame("great-divide-static")
	board.call("SetWaterReviewMode", 7)
	await settle()
	var dry := await board_image(board)
	if not require(dry.get_data() != static_a.get_data(), "The water shader did not tint the dry bed."):
		return false
	await save_frame("great-divide-dry-bed")
	board.call("SetWaterReviewMode", 8)
	await settle()
	if not require(layer.material == null and (await board_image(board)).get_data() != dry.get_data(), "Static fallback failed to draw water."):
		return false
	await save_frame("great-divide-fallback")
	for mode in [3, 4, 5, 6]:
		board.call("SetWaterReviewMode", mode)
		await settle()
		if not require((layer.material.get_shader_parameter("refraction_intensity") > 0) == (mode in [4, 6]) and
			(layer.material.get_shader_parameter("caustic_intensity") > 0) == (mode in [5, 6]), "Optional effects are coupled."):
			return false
		await save_frame("water-effects-%d" % mode)
		for i in (32 if mode in [3, 6] else 0):
			if i > 0:
				await create_timer(0.085).timeout
			var image := await board_image(board)
			if not output.is_empty() and image.save_png(output.path_join("motion-%d-%02d.png" % [mode, i])) != OK:
				return false
	return true

func check_cached_map_switch(game: Node, board: Control, dialog: ConfirmationDialog, preview: Control) -> bool:
	var entries := dialog.get_node("Content/Settings/MapSelection/Picker/Scroll/Entries")
	var preview_water := preview.get_node("WaterSurface") as Node2D
	var board_water := board.get_node("WaterSurface") as Node2D
	var preview_depth: Texture2D = preview_water.material.get_shader_parameter("shore_distance")
	var board_depth: Texture2D = board_water.material.get_shader_parameter("shore_distance")
	entries.get_node("open-meadow").pressed.emit()
	await settle()
	if not require(not preview_water.visible and preview.call("GetWaterAtlasIndex", 5, 4) == -1,
		"Open Meadow preview did not hide the water layer."):
		return false
	entries.get_node("great-divide").pressed.emit()
	await settle()
	var preview_restored := require(preview_water.is_visible_in_tree() and
		preview_water.material.get_shader_parameter("shore_distance") == preview_depth,
		"Returning to Great Divide in the picker did not restore its cached water layer.")

	entries.get_node("open-meadow").pressed.emit()
	dialog.get_ok_button().pressed.emit()
	await settle()
	if not require(not board_water.visible and board.call("ReadWaterAtlasIndex", 5, 4) == -1,
		"Starting Open Meadow did not hide the gameplay water layer."):
		return false
	game.get_node("%NewMatch").pressed.emit()
	await settle()
	entries.get_node("great-divide").pressed.emit()
	dialog.get_ok_button().pressed.emit()
	await settle()
	var board_restored := require(board_water.is_visible_in_tree() and
		board_water.material.get_shader_parameter("shore_distance") == board_depth,
		"Returning to Great Divide in gameplay did not restore its cached water layer.")
	return preview_restored and board_restored

func check_tuning(game: Node, board: Control) -> bool:
	board.call("SetWaterReviewMode", 0)
	var shortcut := InputEventKey.new()
	shortcut.keycode = KEY_F12
	shortcut.pressed = true
	Input.parse_input_event(shortcut)
	await settle()
	var window := game.get_node_or_null("DebugMenu") as Window
	if not require(window != null and window.visible, "F12 did not open the water tuning panel."):
		return false
	var opacity := window.find_child("min_opacity", true, false) as HSlider
	var strength := window.find_child("ripple_amplitude", true, false) as HSlider
	var color := window.find_child("shallow_color", true, false) as ColorPickerButton
	var layer := board.get_node("WaterSurface") as Node2D
	var material := layer.material as ShaderMaterial
	await save_frame("live-water-tuning")
	var deep := window.find_child("deep_color", true, false) as ColorPickerButton
	var refraction := window.find_child("refraction_intensity", true, false) as HSlider
	var caustics := window.find_child("caustic_intensity", true, false) as HSlider
	if not require(is_equal_approx(opacity.value, 0.57) and is_equal_approx(strength.value, 0.019) and
		color.color.is_equal_approx(Color(0.07, 0.76, 0.94)) and deep.color.is_equal_approx(Color("#0e3f76")) and
		is_equal_approx(material.get_shader_parameter("refraction_intensity"), 0.014) and
		is_equal_approx(material.get_shader_parameter("caustic_intensity"), 0.2),
		"Tuning controls and the board did not load the current defaults."):
		return false
	opacity.value = 0.75
	strength.value = 0.065
	refraction.value = 0.0
	caustics.value = 0.0
	color.color = Color.RED
	color.color_changed.emit(color.color)
	if not require(is_equal_approx(material.get_shader_parameter("min_opacity"), 0.75) and
		is_equal_approx(material.get_shader_parameter("ripple_amplitude"), 0.065) and
		material.get_shader_parameter("shallow_color").is_equal_approx(Color.RED),
		"Tuning did not update the live board material."):
		return false
	board.call("SetWaterReviewMode", 1)
	if not require(is_zero_approx(material.get_shader_parameter("ripple_amplitude")) and
		is_equal_approx(material.get_shader_parameter("min_opacity"), 0.75),
		"Still water did not preserve appearance and suppress motion."):
		return false
	board.call("SetWaterReviewMode", 0)
	window.find_child("Reset", true, false).pressed.emit()
	window.close_requested.emit()
	return require(not window.visible and is_equal_approx(opacity.value, 0.57) and
		is_equal_approx(material.get_shader_parameter("min_opacity"), 0.57) and
		is_equal_approx(material.get_shader_parameter("ripple_amplitude"), 0.019) and
		is_equal_approx(refraction.value, 0.014) and is_equal_approx(caustics.value, 0.2) and
		is_equal_approx(material.get_shader_parameter("refraction_intensity"), 0.014) and
		is_equal_approx(material.get_shader_parameter("caustic_intensity"), 0.2),
		"Tuning reset did not restore the original material and controls.")

func settle() -> void:
	await process_frame
	await process_frame
	await process_frame

func save_frame(name: String) -> void:
	if output.is_empty():
		return
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(output.path_join(name + ".png")) != OK:
		push_error("Could not save " + name)
		quit(1)

func board_image(board: Control) -> Image:
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	var grid: Rect2 = board.call("GetRenderedGridBounds")
	var origin := board.get_global_transform_with_canvas() * grid.position
	var end := board.get_global_transform_with_canvas() * grid.end
	var pixels := Vector2(image.get_size()) / root.get_visible_rect().size
	return image.get_region(Rect2i(Vector2i((origin * pixels).ceil()), Vector2i(((end - origin) * pixels).floor())))

func require(condition: bool, message: String) -> bool:
	if not condition:
		push_error(message)
	return condition
