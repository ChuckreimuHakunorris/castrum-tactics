extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
const RED := Vector2i(4, 1)
const BLUE := Vector2i(6, 0)
var game: Control
var board: Control
var content: CanvasItem
var submit: Button
var failed := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	root.size = Vector2i(900, 650)
	await start_game(false)
	var settings_button := game.find_child("PresentationSettings", true, false) as Button
	settings_button.pressed.emit()
	var settings: AcceptDialog = game.get_node("PresentationSettingsDialog")
	var speed := settings.find_child("AnimationSpeed", true, false) as HSlider
	var enabled := settings.find_child("TurnAnimations", true, false) as CheckButton
	var label := settings.find_child("SpeedValue", true, false) as Label
	expect(settings.visible and speed.min_value == 1 and speed.max_value == 3 and is_equal_approx(speed.step, 0.1),
		"The player settings dialog does not offer the full speed range.")
	speed.value = 2.7
	enabled.button_pressed = false
	expect(not speed.editable and label.text == "2.7×", "Disabling animations lost the speed value.")
	enabled.button_pressed = true
	expect(speed.editable and is_equal_approx(speed.value, 2.7), "Re-enabling lost the selected speed.")
	speed.value = 1
	settings.hide()
	await settle()
	await draft()
	expect(not presenting() and content.get_node_or_null("PlacementStars") == null, "The draft started a placement.")
	var water := content.get_node("WaterSurface") as Node2D
	var idle := sprite_at(Vector2i(0, 0))
	var idle_material := idle.material
	choose("%PlayerOne", RED)
	submit.pressed.emit()
	choose("%PlayerTwo", BLUE)
	var thumbnails := await capture("before")
	submit.pressed.emit()
	game.set_process(false)
	var red := sprite_at(RED, 0.03)
	var blue := sprite_at(BLUE, 0.03)
	if not expect(presenting() and submit.disabled and red != null and blue != null,
			"Both retained sprites must appear elevated in the same blocked group."):
		quit(1)
		return
	var initial := red.position
	var normal := local_center(RED)
	var reflection: Vector4 = water.material.get_shader_parameter("placement_reflection_one")
	var lookup := water.material.get_shader_parameter("reflected_tiles") as Texture2D
	expect(red.modulate.a == 0 and blue.modulate.a == 0 and reflection == Vector4(4, 2, 0, 0.03),
		"A new sprite or its reflection was visible at time zero.")
	var hidden := await capture("start")
	expect(changed_piece_pixels(thumbnails, hidden, point(RED)) < 10,
		"The Compatibility shader rendered an invisible knight.")
	var stars := content.get_node("PlacementStars") as Node2D
	var shadows := content.get_node("PlacementShadows") as Node2D
	var node_count := content.get_child_count()
	advance(0.14)
	reflection = water.material.get_shader_parameter("placement_reflection_one")
	expect(red.position.y > initial.y and red.position.y < normal.y and
		red.position.x == normal.x and red.modulate.a > 0 and red.modulate.a < 1 and blue.modulate.a == red.modulate.a,
		"Concurrent placement did not fade and descend smoothly.")
	expect(is_equal_approx(reflection.z, red.modulate.a) and reflection.w > 0 and stars.visible and shadows.visible,
		"Reflection, sparkles or contact shadow did not follow the placement.")
	expect(water.material.get_shader_parameter("reflected_tiles") == lookup and content.get_child_count() == node_count,
		"Advancing a placement rebuilt a reflection texture or extended the scene tree.")
	var middle := await capture("materializing")
	expect(changed_piece_pixels(hidden, middle, point(RED)) > 25,
		"The knight fade failed to reach the Compatibility framebuffer.")
	var old_position := red.position
	speed.value = 2
	expect(red.position == old_position and presenting() and idle.material == idle_material,
		"Changing speed jumped progress or refreshed the ambient knight material.")
	advance(0.12)
	expect(presenting() and red.position.y <= normal.y, "The knight overshot or completed too early.")
	advance(0.02)
	expect(not presenting() and sprite_at(RED) == red and sprite_at(BLUE) == blue and red.position.is_equal_approx(normal) and
		red.modulate.a == 1 and not stars.visible and not shadows.visible and not game.is_processing(),
		"Completion left active=%s, retained=%s/%s, position=%s (expected %s), opacity=%s, stars=%s, shadow=%s, processing=%s." %
		[presenting(), sprite_at(RED) == red, sprite_at(BLUE) == blue, red.position, normal, red.modulate.a,
		stars.visible, shadows.visible, game.is_processing()])
	await capture("settled")
	choose("%PlayerOne", RED)
	expect(not submit.disabled, "Gameplay did not resume after placement.")
	game.queue_free()
	await settle()

	root.size = Vector2i(720, 1000)
	await start_game(true)
	await draft()
	choose("%PlayerOne", RED)
	submit.pressed.emit()
	choose("%PlayerTwo", BLUE)
	var camera_speed := game.find_child("AnimationSpeed", true, false) as HSlider
	camera_speed.value = 2
	board.call("FocusCameraForReview", 3.0, 7, 0)
	submit.pressed.emit()
	game.set_process(false)
	expect(presenting() and sprite_at(RED) == null, "The camera did not retain the pre-resolution board.")
	advance(0.174)
	expect(presenting() and content.get_node_or_null("PlacementStars") == null,
		"The primary effect started before the scaled camera transition completed.")
	advance(0.002)
	expect(sprite_at(RED, 0.03) != null, "Primary presentation did not start at the scaled camera boundary.")
	advance(0.07)
	await capture("zoomed-materializing")
	var camera_toggle := game.find_child("TurnAnimations", true, false) as CheckButton
	camera_toggle.button_pressed = false
	stars = content.get_node("PlacementStars")
	red = sprite_at(RED)
	expect(not presenting() and red != null and red.modulate.a == 1 and not stars.visible and
		camera_speed.value == 2 and not camera_speed.editable, "Disabling in flight left transient placement state.")
	game.get_node("%PlayerOne").pressed.emit()
	board.call("FocusCameraForReview", 1.0, 4, 1)
	choose("%PlayerOne", Vector2i(5, 1))
	submit.pressed.emit()
	choose("%PlayerTwo", Vector2i(5, 0))
	submit.pressed.emit()
	expect(not presenting() and sprite_at(Vector2i(5, 1)) != null and not stars.visible,
		"An already disabled placement did not publish immediately.")
	game.queue_free()
	await settle()

	await start_game(false)
	var shortcut := InputEventKey.new()
	shortcut.keycode = KEY_F12
	shortcut.pressed = true
	game.call("_UnhandledKeyInput", shortcut)
	var menu: Window = game.get_node("DebugMenu")
	menu.find_child("KnightPlacementHeader", true, false).pressed.emit()
	(menu.find_child("placement_elevation", true, false) as HSlider).value = 0
	var debug_speed := menu.find_child("AnimationSpeed", true, false) as HSlider
	speed = game.get_node("PresentationSettingsDialog").find_child("AnimationSpeed", true, false)
	debug_speed.value = 1.7
	expect(is_equal_approx(speed.value, 1.7), "F12 used a separate timing preference.")
	menu.hide()
	await settle()
	await draft()
	choose("%PlayerOne", RED)
	submit.pressed.emit()
	choose("%PlayerTwo", BLUE)
	submit.pressed.emit()
	game.set_process(false)
	red = sprite_at(RED)
	expect(presenting() and red != null and red.modulate.a == 0, "Zero elevation did not preserve the pure fade.")
	advance(0.08)
	expect(red != null and red.position.is_equal_approx(local_center(RED)), "The pure fade moved the knight.")
	root.size = Vector2i(900, 650)
	await settle()
	game.queue_free()
	await settle()
	if not failed:
		print("Verified knight placement, retained resources, scaled camera ordering, settings and interruption.")
	quit(1 if failed else 0)

func start_game(camera_enabled: bool) -> void:
	game = SCENE.instantiate()
	game.set("Mode", 1)
	game.set("Rules", 0)
	game.set("MapIdOverride", "blockhouse")
	game.call("SetTemporaryPresentation", true, false, true)
	if camera_enabled:
		game.call("EnableCameraReview")
	root.add_child(game)
	await settle()
	board = game.get_node("%BoardRenderer")
	content = board.get_node("BattlefieldClip/BattlefieldContent") if camera_enabled else board
	submit = game.get_node("%Submit")
	board.call("SetKnightIdleReviewTime", 0.0)

func draft() -> void:
	for pair in [[Vector2i(0, 0), Vector2i(7, 0)], [Vector2i(3, 1), Vector2i(4, 5)], [Vector2i(0, 6), Vector2i(7, 6)]]:
		choose("%PlayerOne", pair[0])
		submit.pressed.emit()
		choose("%PlayerTwo", pair[1])
		submit.pressed.emit()
	await settle()

func choose(player: String, cell: Vector2i) -> void:
	game.get_node(player).pressed.emit()
	if content == board:
		var click := InputEventMouseButton.new()
		click.button_index = MOUSE_BUTTON_LEFT
		click.position = point(cell)
		click.pressed = true
		root.push_input(click, true)
		click.pressed = false
		root.push_input(click, true)
	else:
		var touch := InputEventScreenTouch.new()
		touch.position = point(cell)
		touch.pressed = true
		root.push_input(touch, true)
		touch.pressed = false
		root.push_input(touch, true)
	expect(not submit.disabled, "Could not choose %s for %s." % [cell, player])

func point(cell: Vector2i) -> Vector2:
	if content != board:
		return board.call("GetCameraReviewPoint", cell.x, cell.y)
	return board.get_global_transform_with_canvas() * local_center(cell)

func local_center(cell: Vector2i, elevation := 0.0) -> Vector2:
	var grid: Rect2 = board.call("GetRenderedGridBounds")
	return grid.position + grid.size * ((Vector2(cell) + Vector2(0.5, 0.5 - elevation)) / Vector2(8, 7))

func sprite_at(cell: Vector2i, elevation := 0.0) -> Sprite2D:
	for child in content.get_children():
		if child is Sprite2D and child.position.distance_to(local_center(cell, elevation)) < 0.01:
			return child
	return null

func advance(seconds: float) -> void:
	game.call("_Process", seconds)
	game.set_process(false)

func presenting() -> bool:
	return game.call("IsPresentingTurn")

func changed_piece_pixels(a: Image, b: Image, center: Vector2) -> int:
	var changed := 0
	var pixel_center := Vector2i(center * (Vector2(a.get_size()) / root.get_visible_rect().size))
	for y in range(-16, 16):
		for x in range(-16, 16):
			var pixel := pixel_center + Vector2i(x, y)
			var first := a.get_pixelv(pixel)
			var second := b.get_pixelv(pixel)
			if absf(first.r - second.r) + absf(first.g - second.g) + absf(first.b - second.b) > 0.04:
				changed += 1
	return changed

func capture(name: String) -> Image:
	await RenderingServer.frame_post_draw
	var pixels := root.get_texture().get_image()
	var output := OS.get_environment("CASTRUM_PLACEMENT_SCREENSHOTS")
	if not output.is_empty():
		expect(pixels.save_png(output.path_join(name + ".png")) == OK, "Could not save " + name)
	return pixels

func settle() -> void:
	for frame in range(5):
		await process_frame

func expect(condition: bool, message: String) -> bool:
	if not condition:
		failed = true
		push_error(message)
	return condition
