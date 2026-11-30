extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
var output := ""
var game: Node
var board: Control
var material: ShaderMaterial

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_REFLECTION_SCREENSHOTS")
	root.size = Vector2i(900, 650)
	game = SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "great-divide")
	root.add_child(game)
	await settle()
	board = game.get_node("%BoardRenderer")
	await capture("reflection-river")
	if not await verify():
		quit(1)
		return
	game.queue_free()
	await process_frame
	if not await verify_opening():
		quit(1)
		return
	print("Verified native reflections, adjacent artwork, masks, update stages and still water.")
	quit()

func verify() -> bool:
	game.call("LoadReflectionReview", "reflections-empty", 0, true)
	await settle()
	material = board.get_node("WaterSurface").material as ShaderMaterial
	if not require(material != null and count() == 0, "Empty land produced a reflection or the shader failed."):
		return false
	await capture("reflection-empty")
	game.call("LoadReflectionReview", "reflections-mixed", 0, true)
	await settle()
	if not require(count() == 10, "Expected six reflected pieces and four foreground rocks."):
		return false
	if not require(lookup(4, 4, 0) == lookup(5, 4, 0), "Adjacent castles should reflect the default singleton artwork."):
		return false
	board.call("SetCastleTiling", true)
	await settle()
	var red := lookup(1, 4, 2)
	var blue := lookup(2, 4, 2)
	if not require(red.r > red.b and blue.b > blue.r and red.a == 1.0 and blue.a == 1.0,
		"Reflected faction mask and colors do not match their source knights."):
		return false
	if not require(lookup(3, 4, 2).a == 0.0 and lookup(4, 4, 0) != lookup(5, 4, 0),
		"Grave masking or resolved castle artwork differs."):
		return false
	if not require(lookup(3, 4, 1) == Color(0.0, 0.0, 1.0, 1.0),
		"The grave on land must retain its original reflection placement."):
		return false
	var slots := {}
	for x in range(7, 11):
		slots[lookup(x, 4, 0)] = true
		if not require(lookup(x, 4, 0).b == 128.0 and lookup(x, 4, 0).a < 128.0 and lookup(x, 4, 2).a == 0.0,
			"The rock source includes a square grass backdrop or a faction mask."):
			return false
	if not require(slots.size() == 4, "Expected four different rock foreground textures."):
		return false

	board.call("SetWaterReviewMode", 1)
	material.set_shader_parameter("object_reflections_enabled", false)
	await settle()
	var disabled := await capture("reflection-disabled")
	material.set_shader_parameter("object_reflections_enabled", true)
	material.set_shader_parameter("object_reflection_displacement", 0.0)
	material.set_shader_parameter("object_reflection_fade", 0.0)
	await settle()
	var mirrored := await capture("reflection-undistorted")
	if not require(wet_region(disabled) != wet_region(mirrored), "The reflection did not render into the water."):
		return false
	material.set_shader_parameter("object_reflections_enabled", false)
	await settle()
	var again := await capture("")
	if not require(wet_region(disabled) == wet_region(again), "Disabling reflections changed the underlying water."):
		return false
	material.set_shader_parameter("object_reflections_enabled", true)
	material.set_shader_parameter("object_reflection_displacement", 0.029)
	await settle()
	await capture("reflection-distortion")
	material.set_shader_parameter("object_reflection_fade", 1.8)
	await settle()
	var still := await capture("reflection-fade")
	await create_timer(0.12).timeout
	var repeated := await capture("")
	if not require(wet_region(still) == wet_region(repeated) and wet_region(still) != wet_region(disabled),
		"Reduced motion did not retain stationary reflections."):
		return false
	for strength in [0.25, 0.35, 0.45]:
		material.set_shader_parameter("object_reflection_strength", strength)
		await settle()
		await capture("reflection-opacity-%02d" % roundi(strength * 100))
	material.set_shader_parameter("object_reflection_strength", 0.80)
	for height in [1.0, 0.85, 0.78]:
		material.set_shader_parameter("object_reflection_scale", height)
		await settle()
		await capture("reflection-height-%03d" % roundi(height * 100))
	material.set_shader_parameter("object_reflection_scale", 1.0)
	board.call("SetWaterReviewMode", 0)
	await settle()
	await capture("reflection-final-landscape")
	root.size = Vector2i(460, 820)
	await settle()
	await capture("reflection-final-portrait")
	root.size = Vector2i(900, 650)
	await settle()
	if not output.is_empty():
		for i in range(32):
			await capture("reflection-motion-%02d" % i, true)
			await create_timer(0.075).timeout
	game.call("LoadReflectionReview", "reflections-heavy", 0, true)
	await settle()
	await capture("reflection-heavy")

	game.call("LoadReflectionReview", "reflections-updates", 0, true)
	await settle()
	for stage in range(1, 5):
		game.call("LoadReflectionReview", "reflections-updates", stage, false)
		await settle()
		var tint := lookup(4, 4, 2)
		if not require(count() == (2 if stage == 3 else 1), "Stale reflection after published board change."):
			return false
		if not require((stage != 1 or tint.r > tint.b) and (stage != 2 or tint.b > tint.r) and
			(stage != 3 or lookup(4, 4, 0).b == 128.0) and (stage != 4 or tint.a == 0.0),
			"The reflection retained stale faction, castle or grave artwork."):
			return false
		await capture("reflection-update-%d" % stage)
	game.call("LoadReflectionReview", "reflections-updates", 0, false)
	return require(count() == 0, "Restart left a stale reflection.")

func verify_opening() -> bool:
	game = SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "blockhouse")
	root.add_child(game)
	await settle()
	board = game.get_node("%BoardRenderer")
	if not require(count() == 0, "Unoccupied Blockhouse shore produced a reflection."):
		return false
	if not await choose_start(Vector2(3, 1)):
		return false
	game.get_node("%PlayerTwo").pressed.emit()
	if not await choose_start(Vector2(0, 0)):
		return false
	if not require(count() == 1, "An actual opening placement did not reflect in the lake."):
		return false
	await capture("reflection-opening")
	if not await verify_controls():
		return false
	game.get_node("%NewMatch").pressed.emit()
	await settle()
	var dialog := game.get_node("ConfirmNewMatch") as ConfirmationDialog
	dialog.get_ok_button().pressed.emit()
	await settle()
	return require(count() == 0, "Starting the same battlefield again left a reflection in the lake.")

func verify_controls() -> bool:
	var shortcut := InputEventKey.new()
	shortcut.keycode = KEY_F12
	shortcut.pressed = true
	Input.parse_input_event(shortcut)
	await settle()
	var window := game.get_node_or_null("DebugMenu") as Window
	if not require(window != null and window.visible, "F12 did not open the water tuning panel."):
		return false
	var toggle := window.find_child("object_reflections_enabled", true, false) as CheckButton
	var opacity := window.find_child("object_reflection_strength", true, false) as HSlider
	var shader := board.get_node("WaterSurface").material as ShaderMaterial
	var expected := {
		"object_reflection_strength": 0.80,
		"object_reflection_scale": 1.0,
		"object_reflection_fade": 1.8,
		"object_reflection_displacement": 0.029,
		"object_reflection_speed": 1.05,
		"object_reflection_tint": 0.31,
	}
	for field: String in expected:
		var slider := window.find_child(field, true, false) as HSlider
		if not require(is_equal_approx(slider.value, expected[field]), "Unexpected tuning default for " + field):
			return false
	toggle.button_pressed = false
	opacity.value = 1.0
	if not require(not shader.get_shader_parameter("object_reflections_enabled") and
		is_equal_approx(shader.get_shader_parameter("object_reflection_strength"), 1.0),
		"The reflection controls did not apply to the live shader at maximum opacity."):
		return false
	window.find_child("Reset", true, false).pressed.emit()
	window.close_requested.emit()
	for field: String in expected:
		if not require(is_equal_approx(shader.get_shader_parameter(field), expected[field]), "Reset did not restore " + field):
			return false
	return require(shader.get_shader_parameter("object_reflections_enabled"), "Reset did not enable reflections.")

func choose_start(cell: Vector2) -> bool:
	var grid: Rect2 = board.call("GetRenderedGridBounds")
	var point := board.get_global_transform_with_canvas() * (grid.position + (cell + Vector2(0.5, 0.5)) * grid.size / Vector2(8, 7))
	var event := InputEventMouseButton.new()
	event.position = point
	event.button_index = MOUSE_BUTTON_LEFT
	event.pressed = true
	root.push_input(event, true)
	event.pressed = false
	root.push_input(event, true)
	var submit := game.get_node("%Submit") as Button
	if not require(not submit.disabled, "Could not select the Blockhouse opening for reflection review."):
		return false
	submit.pressed.emit()
	await settle()
	return true

func lookup(x: int, y: int, field: int) -> Color:
	var texture: Texture2D = material.get_shader_parameter("reflected_tiles")
	return texture.get_image().get_pixel(x * 3 + field, y)

func count() -> int:
	return board.call("ReadWaterReflectionCount")

func wet_region(image: Image) -> PackedByteArray:
	var grid: Rect2 = board.call("GetRenderedGridBounds")
	var origin := board.get_global_transform_with_canvas() * grid.position
	var scale := Vector2(image.get_size()) / root.get_visible_rect().size
	var pitch := grid.size / 12
	var corner := origin + Vector2(2.15, 4.23) * pitch
	return image.get_region(Rect2i(Vector2i(corner * scale), Vector2i(Vector2(7.7, 0.66) * pitch * scale))).get_data()

func settle() -> void:
	for frame in range(3):
		await process_frame

func capture(label: String, crop := false) -> Image:
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	if crop:
		var grid: Rect2 = board.call("GetRenderedGridBounds")
		var origin := board.get_global_transform_with_canvas() * grid.position
		var scale := Vector2(image.get_size()) / root.get_visible_rect().size
		image = image.get_region(Rect2i(Vector2i(origin * scale), Vector2i(grid.size * scale)))
	if not output.is_empty() and not label.is_empty() and image.save_png(output.path_join(label + ".png")) != OK:
		push_error("Could not save " + label)
		quit(1)
	return image

func require(condition: bool, message: String) -> bool:
	if not condition:
		push_error(message)
	return condition
