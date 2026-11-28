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
	dialog.get_cancel_button().pressed.emit()
	await settle()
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
