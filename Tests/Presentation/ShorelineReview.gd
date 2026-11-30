extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
const CASES := ["straight", "bend", "lake", "outer", "inner", "junction", "snow-boundary", "mixed-bridge", "snow-bridges"]
var output := ""
var failed := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_SHORELINE_SCREENSHOTS")
	root.size = Vector2i(900, 650)
	var game := SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "great-divide")
	root.add_child(game)
	await settle()
	var board: Control = game.get_node("%BoardRenderer")
	var surface := board.get_node_or_null("WaterSurface") as Node2D
	if surface == null or not surface.material is ShaderMaterial:
		push_error("The native Compatibility shader did not load.")
		quit(1)
		return
	var material := surface.material as ShaderMaterial
	if OS.get_environment("CASTRUM_SHORELINE_MISSING_MASK") == "1":
		expect(not material.get_shader_parameter("modular_shoreline"), "Missing mask did not select original artwork.")
		board.call("SetWaterReviewMode", 8)
		await settle()
		expect(surface.material == null and surface.is_visible_in_tree(), "Missing mask did not select the static fallback.")
		quit(1 if failed else 0)
		return

	var mask: Texture2D = material.get_shader_parameter("ground_weight")
	var lookup: Texture2D = material.get_shader_parameter("shoreline_tiles")
	if mask == null or lookup == null:
		push_error("The shoreline textures are missing.")
		quit(1)
		return
	var data := mask.get_image()
	expect(RenderingServer.texture_get_format(mask.get_rid()) == Image.FORMAT_R8 and data.get_data_size() == 836352 and
		mask.get_size() == Vector2(1056, 792) and not data.has_mipmaps(), "The runtime shoreline mask is not R8 without mipmaps.")
	var lookup_data := lookup.get_image()
	print("Shoreline mask: %d bytes, format %d; Great Divide lookup: %d bytes, format %d; adapter: %s" % [
		data.get_data_size(), RenderingServer.texture_get_format(mask.get_rid()), lookup_data.get_data_size(),
		RenderingServer.texture_get_format(lookup.get_rid()), RenderingServer.get_video_adapter_name()])
	await check_catalog(game, board, surface, material, lookup)
	var menu := open_menu(game)
	var toggle := menu.find_child("shoreline_enabled", true, false) as CheckButton
	var family := menu.find_child("shoreline_family", true, false) as OptionButton
	var view := menu.find_child("shoreline_view", true, false) as OptionButton
	var width := menu.find_child("shoreline_transition_width", true, false) as HSlider
	var header := menu.find_child("ShorelineHeader", true, false) as Button
	expect(not header.button_pressed and toggle.button_pressed and family.selected == 0 and view.selected == 0 and
		is_equal_approx(width.value, 23), "Shoreline Debug Menu defaults are incorrect.")
	header.button_pressed = true
	await capture("shoreline-debug-menu")
	var scroll := header.get_parent().get_parent() as ScrollContainer
	scroll.scroll_vertical = int(scroll.get_v_scroll_bar().max_value)
	await capture("shoreline-debug-settings")
	menu.hide()

	for id: String in ["great-divide", "blockhouse", "river-bend", "island-keep"]:
		if id != "great-divide":
			await select_map(game, id)
		board.call("SetWaterReviewMode", 1)
		toggle.button_pressed = false
		await capture(id + "-original")
		toggle.button_pressed = true
		await capture(id + "-modular")
		if id == "blockhouse":
			board.call("SetWaterReviewMode", 7)
			toggle.button_pressed = false
			var legacy := await board_image(board)
			toggle.button_pressed = true
			var modular := await board_image(board)
			expect(sample(legacy, Vector2(4.5, 3.5), Vector2(8, 7)).is_equal_approx(sample(modular, Vector2(4.5, 3.5), Vector2(8, 7))),
				"The dry bed changed where replacement weight is zero.")
			board.call("SetWaterReviewMode", 8)
			await capture("grass-static-fallback")

	for fixture: String in CASES:
		game.call("LoadShorelineReview", fixture, -1)
		board.call("SetWaterReviewMode", 0)
		await capture(fixture + "-automatic")
		if fixture in ["straight", "snow-boundary", "mixed-bridge", "snow-bridges"]:
			board.call("SetWaterReviewMode", 8)
			await capture(fixture + "-static-fallback")
			expect(surface.material == null, "The fallback still used the shader.")
			if fixture == "straight":
				check_banks(await board_image(board))
			board.call("SetWaterReviewMode", 0)
		if fixture == "straight":
			await check_motion(board, material)
		if fixture == "lake":
			expect(board.call("ReadWaterReflectionCount") > 0, "The lake fixture lost its reflection source.")
		if fixture == "outer":
			game.call("LoadShorelineReview", fixture, 1)
			await capture("outer-authored-snow")

	game.call("LoadShorelineReview", "mixed-bridge", -1)
	for mode in range(1, 4):
		choose(view, mode)
		await capture("shoreline-diagnostic-%d" % mode)
		expect(material.get_shader_parameter("shoreline_view") == mode, "The selected diagnostic did not reach the shader.")
	choose(view, 0)
	choose(family, 2)
	width.value = 29
	await capture("mixed-bridge-forced-snow")
	expect(material.get_shader_parameter("shoreline_override") == 255 and
		is_equal_approx(material.get_shader_parameter("shoreline_transition"), 0.29), "Live family or transition tuning failed.")
	await select_map(game, "twin-basins")
	expect(material.get_shader_parameter("shoreline_override") == 255 and family.selected == 2,
		"The forced family did not survive a map replacement.")
	expect(open_menu(game) == menu and family.selected == 2, "Reopening the Debug Menu lost the current choices.")
	menu.find_child("ShorelineReset", true, false).pressed.emit()
	expect(family.selected == 0 and is_equal_approx(width.value, 23) and material.get_shader_parameter("shoreline_override") == -1,
		"Section reset did not restore automatic shoreline settings.")
	toggle.button_pressed = false
	menu.find_child("Reset", true, false).pressed.emit()
	expect(toggle.button_pressed and material.get_shader_parameter("modular_shoreline"), "Global reset did not restore the new ground.")
	menu.hide()
	if not output.is_empty():
		root.size = Vector2i(1440, 950)
		game.call("LoadShorelineReview", "snow-boundary", -1)
		await capture("snow-boundary-large")
	game.queue_free()
	await settle()
	await check_grass_bridges()
	if not failed:
		print("Verified native modular shorelines, R8 data, mixed banks and bridges, diagnostic resets, water effects and cached map switching.")
	quit(1 if failed else 0)

func check_grass_bridges() -> void:
	# Ironwood Vale has existing blocked squares on each side of both playable crossings.
	root.size = Vector2i(900, 650)
	var game := SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "ironwood-vale")
	var descriptor := {
		"version": 2, "width": 11, "height": 11, "displayName": "Grass bridge review",
		"tiles": [
			{"x": 5, "y": 6, "terrain": "river"}, {"x": 5, "y": 7, "terrain": "bridge", "variant": "ew"},
			{"x": 5, "y": 8, "terrain": "river"}, {"x": 6, "y": 8, "terrain": "bridge", "variant": "ns"},
			{"x": 7, "y": 8, "terrain": "river"},
		],
	}
	game.call("SetVisualDescriptor", "ironwood-vale", JSON.stringify(descriptor))
	root.add_child(game)
	await settle()
	var board := game.get_node("%BoardRenderer") as Control
	var water := board.get_node_or_null("WaterSurface") as Node2D
	if water == null or not water.material is ShaderMaterial:
		expect(false, "The grass crossings did not retain their water.")
		return
	var material := water.material as ShaderMaterial
	var lookup: Texture2D = material.get_shader_parameter("shoreline_tiles")
	expect(board.call("ReadWaterAtlasIndex", 5, 7) >= 0 and board.call("ReadWaterAtlasIndex", 6, 8) >= 0 and
		lookup.get_image().get_pixel(10, 7).is_equal_approx(Color(0, 0, 0, 0)) and
		lookup.get_image().get_pixel(12, 8).is_equal_approx(Color(0, 0, 0, 0)), "Both bridge axes must resolve grass underneath.")
	await capture("grass-bridges")

func check_catalog(game: Node, board: Control, surface: Node2D, material: ShaderMaterial, original_lookup: Texture2D) -> void:
	await select_map(game, "open-meadow")
	expect(not surface.visible, "A dry battlefield retained the old water mesh.")
	await select_map(game, "twin-basins")
	expect(surface.visible and root.title.contains("Frostwater Basins"), "The winter map or water mesh was missing.")
	var winter: Texture2D = material.get_shader_parameter("shoreline_tiles")
	expect(winter.get_image().get_pixel(8, 0).is_equal_approx(Color.WHITE), "The flooded north boundary did not resolve to snow.")
	var index: int = board.call("ReadWaterAtlasIndex", 4, 0)
	var origin := Vector2i(index % 8 * 132 + 2, floori(index / 8.0) * 132 + 2)
	var weight: Texture2D = material.get_shader_parameter("ground_weight")
	var pixels := weight.get_image()
	expect(pixels.get_pixelv(origin + Vector2i(64, 0)).r == 0.0 and
		pixels.get_pixelv(origin + Vector2i(0, 64)).r == 1.0, "The river needs an open map edge and a retained snow bank beside land.")
	await capture("frostwater-draft-landscape")
	game.get_node("%NewMatch").pressed.emit()
	await settle()
	var dialog := game.get_node("ConfirmNewMatch") as ConfirmationDialog
	var preview := dialog.get_node("Content/Settings/MapSelection/Preview/Board")
	expect(preview.call("GetTerrainIcon", 4, 0) == "Water" and preview.call("GetTerrainIcon", 8, 4) == "SnowForest" and
		preview.get_child_count() == 0, "New Match did not use the original schematic path for the winter map.")
	await capture("frostwater-picker")
	dialog.get_cancel_button().pressed.emit()
	game.call("PlaySnowReview", 4)
	await capture("frostwater-play-landscape")
	root.size = Vector2i(460, 820)
	await capture("frostwater-play-portrait")
	root.size = Vector2i(900, 650)
	await select_map(game, "great-divide")
	expect(surface.visible and material.get_shader_parameter("shoreline_tiles") == original_lookup and
		board.call("ReadWaterAtlasIndex", 5, 4) >= 0, "Returning to Great Divide lost its cached lookup or visibility.")

func check_motion(board: Control, material: ShaderMaterial) -> void:
	var first := await board_image(board)
	check_banks(first)
	await create_timer(0.25).timeout
	var second := await board_image(board)
	var bank := Vector2(3.035, 2.5)
	var dims := Vector2(8, 6)
	expect(sample(first, bank, dims).is_equal_approx(sample(second, bank, dims)), "Fully replaced bank pixels animated.")
	expect(first.get_data() != second.get_data() and material.get_shader_parameter("animation_enabled"), "The adjacent water stopped animating.")
	board.call("SetWaterReviewMode", 1)
	await capture("straight-reduced-motion")
	var still := await board_image(board)
	await create_timer(0.15).timeout
	var comparison := await board_image(board)
	expect(sample(still, Vector2(3.5, 2.5), dims).is_equal_approx(sample(comparison, Vector2(3.5, 2.5), dims)),
		"The still water center moved or lost the ground selection.")
	board.call("SetWaterReviewMode", 0)

func check_banks(image: Image) -> void:
	var grass := sample(image, Vector2(3.035, 2.5), Vector2(8, 6))
	var snow := sample(image, Vector2(3.965, 2.5), Vector2(8, 6))
	expect(grass.g > grass.b + 0.15 and snow.b > 0.65 and snow.r > 0.5,
		"The straight river did not preserve distinct grass and snow banks.")

func select_map(game: Node, id: String) -> void:
	game.get_node("%NewMatch").pressed.emit()
	await settle()
	var dialog := game.get_node("ConfirmNewMatch") as ConfirmationDialog
	dialog.get_node("Content/Settings/MapSelection/Picker/Scroll/Entries/" + id).pressed.emit()
	dialog.get_ok_button().pressed.emit()
	await settle()

func open_menu(game: Node) -> Window:
	var event := InputEventKey.new()
	event.keycode = KEY_F12
	event.pressed = true
	game.call("_UnhandledKeyInput", event)
	return game.get_node("DebugMenu") as Window

func choose(picker: OptionButton, id: int) -> void:
	picker.select(id)
	picker.item_selected.emit(id)

func capture(name: String) -> void:
	await settle()
	if not output.is_empty():
		await RenderingServer.frame_post_draw
		expect(root.get_texture().get_image().save_png(output.path_join(name + ".png")) == OK, "Could not save " + name)

func board_image(board: Control) -> Image:
	await settle()
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	var grid: Rect2 = board.call("GetRenderedGridBounds")
	var transform := board.get_global_transform_with_canvas()
	var pixels := Vector2(image.get_size()) / root.get_visible_rect().size
	return image.get_region(Rect2i(Vector2i(((transform * grid.position) * pixels).ceil()),
		Vector2i((transform.basis_xform(grid.size) * pixels).floor())))

func sample(image: Image, tile: Vector2, dimensions: Vector2) -> Color:
	return image.get_pixelv(Vector2i(tile / dimensions * Vector2(image.get_size())))

func settle() -> void:
	await process_frame
	await process_frame
	await process_frame

func expect(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
