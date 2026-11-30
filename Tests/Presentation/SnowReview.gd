extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
var output := ""
var failed := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_SNOW_SCREENSHOTS")
	root.size = Vector2i(900, 650)
	var game := make_game("crag-cross")
	await settle()
	var board: Control = game.get_node("%BoardRenderer")
	for id in ["snow-plain", "snow-mounds", "snow-samples", "snow-field", "snow-damage",
			"snow-mountains", "snow-dense", "snow-mixed", "snow-reflections"]:
		game.call("LoadSnowReview", id)
		await settle()
		match id:
			"snow-damage":
				for stage in range(1, 4):
					expect(board.call("ReadTerrainTexture", stage + 1, 4).ends_with("grass_damage_%d.png" % stage),
						"Snow should use the corresponding shared damage texture.")
			"snow-mountains":
				expect(board.call("ReadTerrainTexture", 1, 3).ends_with("mountain_snow_01.png"), "Snowy mountain art was missing.")
			"snow-mixed":
				var overlay := board.get_node_or_null("ForestPieceOverlay")
				var masked_pieces := {}
				for batch: MeshInstance2D in overlay.get_children():
					if batch.mesh == null:
						continue
					var arrays := batch.mesh.surface_get_arrays(0)
					for uv: Vector2 in arrays[Mesh.ARRAY_TEX_UV]:
						if uv.x > 0.5:
							var art: Texture2D = batch.material.get_shader_parameter("piece_art")
							masked_pieces[art.resource_path.get_file()] = true
					expect(is_equal_approx(RenderingServer.shader_get_parameter_default(batch.material.shader.get_rid(),
						"overlap_opacity"), 0.5),
						"Snowy tree overlap did not retain half opacity.")
				for piece in ["knight_base.png", "castle_base.png", "grave.png"]:
					expect(masked_pieces.has(piece), "No foreground snow tree over " + piece)
			"snow-reflections":
				var material: ShaderMaterial = board.get_node("WaterSurface").material
				var texture: Texture2D = material.get_shader_parameter("reflected_tiles")
				var lookup := texture.get_image()
				var snowy := lookup.get_pixel(6, 4)
				var ordinary := lookup.get_pixel(15, 4)
				expect(board.call("ReadWaterReflectionCount") == 2 and snowy.b == 126.0 and snowy.a == 128.0 and
					ordinary.b == 128.0 and ordinary.a == 126.0, "Snowy and ordinary trees need distinct reflection art.")
		await capture(id)
	game.queue_free()
	await settle()

	for id in ["crag-cross", "pale-flintmoor"]:
		var name_check := "Frostcrag Cross" if id == "crag-cross" else "Winter Flintmoor"
		root.size = Vector2i(900, 650)
		game = make_game(id)
		await settle()
		board = game.get_node("%BoardRenderer")
		expect(root.title.contains(name_check), "The winter display name was missing in gameplay.")
		await capture(id + "-draft-landscape")
		var dialog := game.get_node("ConfirmNewMatch") as ConfirmationDialog
		game.get_node("%NewMatch").pressed.emit()
		await settle()
		var preview := dialog.get_node("Content/Settings/MapSelection/Preview/Board")
		var snow_tree := Vector2i(0, 2) if id == "crag-cross" else Vector2i(5, 2)
		expect(preview.call("GetTerrainIcon", snow_tree.x, snow_tree.y) == "SnowForest",
			"The New Match preview did not draw a snow forest icon.")
		expect((preview.get_parent().get_node("Caption") as Label).text.contains(name_check),
			"The New Match preview did not show the winter display name.")
		await capture(id + "-picker-landscape")
		root.size = Vector2i(460, 820)
		await settle()
		await capture(id + "-picker-portrait")
		root.size = Vector2i(900, 650)
		await settle()
		dialog.get_cancel_button().pressed.emit()
		game.call("PlaySnowReview", 2 if id == "crag-cross" else 4)
		await settle()
		await capture(id + "-play-landscape")
		root.size = Vector2i(460, 820)
		await settle()
		await capture(id + "-play-portrait")
		if id == "pale-flintmoor":
			await check_menu(game, board)
		else:
			game.call("PlaySnowReview", 2)
			await settle()
			await capture(id + "-damage-portrait")
		game.queue_free()
		await settle()

	if not failed:
		print("Verified winter maps, snow terrain tuning, shared damage, mixed forests, foreground overlays and snow reflections.")
	quit(1 if failed else 0)

func check_menu(game: Node, board: Control) -> void:
	var shortcut := InputEventKey.new()
	shortcut.keycode = KEY_F12
	shortcut.pressed = true
	game.call("_UnhandledKeyInput", shortcut)
	var menu := game.get_node("DebugMenu") as Window
	var header := menu.find_child("SnowHeader", true, false) as Button
	header.button_pressed = true
	await settle()
	await capture("snow-debug-menu")
	var scroll := header.get_parent().get_parent() as ScrollContainer
	scroll.scroll_vertical = int(scroll.get_v_scroll_bar().max_value)
	await settle()
	await capture("snow-debug-menu-settings")
	var chance := menu.find_child("snow_accent_chance", true, false) as HSlider
	var mounds := menu.find_child("snow_mounds", true, false) as CheckButton
	var forest := menu.find_child("forest_connections", true, false) as CheckButton
	expect(chance.value == 30.0 and mounds.button_pressed, "Snow menu defaults differ from the shipped settings.")
	var initial := board.call("ReadTerrainTexture", 0, 0) as String
	forest.button_pressed = false
	mounds.button_pressed = false
	chance.value = 0.0
	await settle()
	expect((board.call("ReadTerrainTexture", 0, 0) as String).ends_with("snow_base_01.png"), "Live snow tuning did not force the plain base.")
	menu.find_child("SnowReset", true, false).pressed.emit()
	await settle()
	expect(chance.value == 30.0 and mounds.button_pressed and not forest.button_pressed and initial == board.call("ReadTerrainTexture", 0, 0),
		"Snow reset did not restore appearance independently.")
	menu.find_child("Reset", true, false).pressed.emit()
	expect(forest.button_pressed, "Global reset did not restore the forest controls.")
	menu.close_requested.emit()

func make_game(map_id: String) -> Node:
	var game := SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", map_id)
	game.call("SetTemporaryPresentation", true, true, false)
	root.add_child(game)
	return game

func settle() -> void:
	for i in range(4):
		await process_frame

func capture(name: String) -> void:
	if output.is_empty():
		return
	await RenderingServer.frame_post_draw
	expect(root.get_texture().get_image().save_png(output.path_join(name + ".png")) == OK, "Could not save " + name)

func expect(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
