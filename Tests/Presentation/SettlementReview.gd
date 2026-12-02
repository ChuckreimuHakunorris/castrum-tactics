extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
const PALETTES := ["terracotta", "slate", "green", "ochre", "brown", "purple"]
var output := ""
var failed := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_SETTLEMENT_SCREENSHOTS")
	root.size = Vector2i(1280, 900) if not output.is_empty() else Vector2i(900, 650)
	var game := SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "demonstration")
	root.add_child(game)
	await settle()
	var board := game.get_node("%BoardRenderer")
	var event := InputEventKey.new()
	event.keycode = KEY_F12
	event.pressed = true
	game.call("_UnhandledKeyInput", event)
	var menu := game.get_node("DebugMenu") as Window
	var section := menu.find_child("SettlementsHeader", true, false) as Button
	var bush := menu.find_child("settlement_bush", true, false) as OptionButton
	var ruin := menu.find_child("settlement_ruin", true, false) as OptionButton
	var house := menu.find_child("settlement_house", true, false) as OptionButton
	var roof := menu.find_child("settlement_roof", true, false) as OptionButton
	var paving := menu.find_child("settlement_paving", true, false) as CheckButton
	var grid := menu.find_child("overflow_grid", true, false) as CheckButton
	expect(not section.button_pressed and bush.selected == 0 and ruin.selected == 0 and house.selected == 0 and
		roof.selected == 0 and paving.button_pressed, "Unexpected Settlement Debug Menu defaults.")
	menu.hide()
	game.call("LoadSettlementReview", "settlement-palettes")
	for i in range(6):
		expect(texture_at(board, i + 2, 1) == "settlement-timber-" + PALETTES[i] + ".png", "Timber palette changed.")
		expect(texture_at(board, i + 2, 3) == "settlement-stone-" + PALETTES[i] + ".png", "Stone palette changed.")
	expect(texture_at(board, 2, 5) == "settlement-thatched.png", "Thatched cottage gained a palette.")
	expect(texture_at(board, 4, 5) == "settlement-bush.png" and texture_at(board, 5, 5) == "settlement-berries.png",
		"Authored bush looks were swapped.")
	await capture("settlement-palettes")
	grid.button_pressed = false
	await capture("settlement-palettes-no-grid")

	roof.select(3)
	roof.item_selected.emit(3)
	expect(texture_at(board, 2, 1).ends_with("-green.png") and texture_at(board, 2, 5) == "settlement-thatched.png",
		"Roof override missed tiled roofs or altered thatch.")
	bush.select(1)
	bush.item_selected.emit(1)
	expect(texture_at(board, 5, 5) == "settlement-bush.png", "Bush forcing did not render plain art.")
	game.call("LoadSettlementReview", "settlement-village")
	expect(texture_at(board, 2, 1).ends_with("-green.png"), "Map change reset the roof override.")
	game.call("RestartMatch")
	await settle()
	expect(roof.selected == 3 and bush.selected == 1, "Restart cleared settlement tuning.")
	menu.find_child("SettlementsReset", true, false).pressed.emit()
	expect(roof.selected == 0 and bush.selected == 0 and paving.button_pressed, "Section reset missed settlements.")

	game.call("LoadSettlementReview", "settlement-paving")
	grid.button_pressed = true
	await capture("settlement-paving-grid")
	grid.button_pressed = false
	await capture("settlement-paving-no-grid")
	game.call("LoadSettlementReview", "settlement-village")
	expect(board.call("ReadPavingVisible", 3, 1), "Healthy paving is hidden.")
	await capture("settlement-village")
	for stage in range(1, 4):
		game.call("SetSettlementReviewDamage", stage)
		expect(not board.call("ReadPavingVisible", 3, 1), "Damaged ground retained healthy paving.")
		await capture("settlement-village-damage-%d" % stage)
	game.call("SetSettlementReviewDamage", 0)
	expect(board.call("ReadPavingVisible", 3, 1), "Restoration did not recover paving.")
	var preview := game.call("ShowSettlementReviewPreview") as Control
	preview.size = root.get_visible_rect().size * Vector2(.76, .71)
	preview.position = root.get_visible_rect().size * Vector2(.04, .22)
	expect(preview.call("IsTilePlayable", 3, 1) and not preview.call("IsTilePlayable", 2, 1),
		"Schematic streets and buildings changed accessibility.")
	await capture_preview(preview)
	preview.queue_free()

	game.call("LoadSettlementReview", "settlement-mixed")
	var water := board.get_node("WaterSurface") as Node2D
	var depth: Texture2D = water.material.get_shader_parameter("shore_distance")
	expect(board.call("ReadOverflowTiles") > 0 and board.call("ReadPavingVisible", 3, 1), "Mixed paving or overflow is missing.")
	await capture("settlement-mixed")
	paving.button_pressed = false
	await capture("settlement-mixed-paving-off")
	expect(not board.call("ReadPavingVisible", 3, 1)
		and water.material.get_shader_parameter("shore_distance") == depth, "Paving tuning changed water depth.")
	menu.find_child("Reset", true, false).pressed.emit()
	expect(paving.button_pressed and grid.button_pressed, "Global reset missed paving or grid controls.")
	if not failed:
		print("Verified settlement palettes, paving damage, mixed terrain, schematic preview and F12 lifecycle.")
	quit(1 if failed else 0)

func texture_at(board: Node, x: int, y: int) -> String:
	var path: String = board.call("ReadSettlementTexture", x, y)
	return path.get_file()

func settle() -> void:
	for i in range(4):
		await process_frame

func capture(name: String) -> void:
	await settle()
	if not output.is_empty():
		await RenderingServer.frame_post_draw
		expect(root.get_texture().get_image().save_png(output.path_join(name + ".png")) == OK, "Could not capture " + name)

func capture_preview(preview: Control) -> void:
	await settle()
	if output.is_empty():
		return
	await RenderingServer.frame_post_draw
	var frame := root.get_texture().get_image()
	var grid: Rect2 = preview.call("GetGridBounds")
	var transform := preview.get_global_transform_with_canvas()
	var pixels := Vector2(frame.get_size()) / root.get_visible_rect().size
	var bounds := Rect2i(Vector2i(((transform * grid.position) * pixels).ceil()),
		Vector2i((transform.basis_xform(grid.size) * pixels).floor()))
	expect(frame.get_region(bounds).save_png(output.path_join("settlement-preview.png")) == OK,
		"Could not capture the complete schematic village.")

func expect(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
