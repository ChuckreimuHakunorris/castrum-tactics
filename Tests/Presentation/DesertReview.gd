extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
const WET := ["desert-river", "desert-lake", "desert-oasis", "desert-junction", "desert-pyramids"]
var output := ""
var failed := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_DESERT_SCREENSHOTS")
	root.size = Vector2i(1280, 900) if not output.is_empty() else Vector2i(900, 650)
	var game := SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "demonstration")
	root.add_child(game)
	await capture("desert-demonstration")
	var board := game.get_node("%BoardRenderer") as Control
	game.call("LoadShorelineReview", "desert-dry", -1)
	await capture("desert-mixed-sand-field")
	expect(str(board.call("ReadTerrainTexture", 0, 0)).ends_with("sand_base_01.png") and
		str(board.call("ReadTerrainTexture", 2, 0)).ends_with("sand_base_02.png"), "Authored sand bases were lost.")
	game.call("LoadShorelineReview", "desert-accents", -1)
	await capture("desert-accents-and-health")
	for x in range(1, 4):
		expect(str(board.call("ReadTerrainTexture", x, 4)).ends_with("grass_damage_%d.png" % x),
			"Desert damage did not use the shared texture.")

	var press := InputEventKey.new()
	press.keycode = KEY_F12
	press.pressed = true
	game.call("_UnhandledKeyInput", press)
	var menu := game.get_node("DebugMenu") as Window
	var sand_header := menu.find_child("SandHeader", true, false) as Button
	var base := menu.find_child("sand_base", true, false) as OptionButton
	var accent := menu.find_child("sand_accents", true, false) as CheckButton
	var density := menu.find_child("sand_density", true, false) as HSlider
	expect(not sand_header.button_pressed and base.selected == 0 and accent.button_pressed and density.value == 25,
		"Sand tuning defaults are incorrect.")
	sand_header.button_pressed = true
	await settle()
	var scroll := sand_header.get_parent().get_parent() as ScrollContainer
	scroll.ensure_control_visible(menu.find_child("SandReset", true, false))
	await capture("desert-debug-menu")
	menu.hide()
	choose(base, 2)
	accent.button_pressed = false
	density.value = 60
	game.call("LoadShorelineReview", "desert-dry", -1)
	expect(str(board.call("ReadTerrainTexture", 0, 0)).ends_with("sand_base_02.png") and
		base.selected == 2 and not accent.button_pressed, "Sand tuning was lost on map change.")
	menu.find_child("SandReset", true, false).pressed.emit()
	expect(base.selected == 0 and accent.button_pressed and density.value == 25 and
		str(board.call("ReadTerrainTexture", 0, 0)).ends_with("sand_base_01.png"), "Sand reset did not restore the authored base.")

	for scenario: String in WET:
		game.call("LoadShorelineReview", scenario, -1)
		await capture(scenario)
		var water := board.get_node_or_null("WaterSurface") as Node2D
		if water == null or not water.material is ShaderMaterial:
			expect(false, "Missing water shader for " + scenario)
			continue
		var material := water.material as ShaderMaterial
		var lookup: Texture2D = material.get_shader_parameter("shoreline_tiles")
		var sand: Texture2D = material.get_shader_parameter("shoreline_sand")
		expect(material.get_shader_parameter("shoreline_has_sand") and lookup.get_size() == Vector2(20, 16) and
			sand.resource_path.ends_with("sand_base_01.png"), "Sand lookup or palette missing in " + scenario)
		if scenario == "desert-river":
			expect(board.call("ReadGroundDamage", 6, 2) == 3 and not board.call("ReadPieceSpriteVisible", 6, 2) and
				board.call("ReadBridgeRailingCount") == 8, "Sandy bridges lost the exterior rails or exposed their destroyed grave.")
		if scenario == "desert-pyramids":
			expect(str(board.call("ReadTerrainTexture", 2, 1)).ends_with("pyramid_base_01.png") and
				board.call("ReadWaterAtlasIndex", 5, 4) == -1, "The pyramid lost its texture or became wet.")
		if scenario == "desert-junction":
			var family := menu.find_child("shoreline_family", true, false) as OptionButton
			var view := menu.find_child("shoreline_view", true, false) as OptionButton
			choose(family, 3)
			expect(material.get_shader_parameter("shoreline_override") == 2, "Sand override was not selected.")
			choose(family, 0)
			choose(view, 3)
			await capture("desert-three-family-diagnostic")
			choose(view, 0)
			var shore_header := menu.find_child("ShorelineHeader", true, false) as Button
			sand_header.button_pressed = false
			shore_header.button_pressed = true
			menu.show()
			await settle()
			scroll.ensure_control_visible(menu.find_child("ShorelineReset", true, false))
			await capture("desert-shoreline-menu")
			menu.hide()
		board.call("SetWaterReviewMode", 8)
		await capture(scenario + "-fallback")
		expect(water.material == null and water.visible, "The static fallback missed " + scenario)
		board.call("SetWaterReviewMode", 0)
	choose(base, 2)
	accent.button_pressed = false
	game.call("RestartMatch")
	await settle()
	expect(base.selected == 2 and not accent.button_pressed, "Restart cleared the session's sand settings.")
	menu.find_child("Reset", true, false).pressed.emit()
	expect(base.selected == 0 and accent.button_pressed and density.value == 25, "Global reset missed the sand section.")
	if not failed:
		print("Verified desert bases, damage, pyramids, shoreline palette, bridge compatibility, fallbacks and debug tuning.")
	quit(1 if failed else 0)

func choose(option: OptionButton, value: int) -> void:
	option.select(value)
	option.item_selected.emit(value)

func settle() -> void:
	for frame in range(4):
		await process_frame

func capture(name: String) -> void:
	await settle()
	if not output.is_empty():
		await RenderingServer.frame_post_draw
		expect(root.get_texture().get_image().save_png(output.path_join(name + ".png")) == OK, "Could not save " + name)

func expect(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
