extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
const RED := Vector2i(1, 3)
const BLUE := Vector2i(2, 3)
const PHASE_A := 0.21
const PHASE_B := 1.16
var game: Node
var board: Control
var failed := false
var output := ""

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_KNIGHT_SCREENSHOTS")
	root.size = Vector2i(900, 650)
	game = SCENE.instantiate()
	game.set("Mode", 1)
	game.set("Rules", 0)
	game.set("MapIdOverride", "great-divide")
	game.call("SetTemporaryPresentation", true, false, false)
	game.call("EnableCameraReview")
	root.add_child(game)
	board = game.get_node("%BoardRenderer")
	game.get_node("AnimatedBackground").set("MotionEnabled", false)
	await settle()
	await verify_live_draft()
	game.call("LoadReflectionReview", "reflections-mixed", 0, true)
	board.call("SetWaterReviewMode", 1)
	board.find_child("LegalTargets", true, false).hide()
	board.call("SetKnightIdleReviewTime", PHASE_A)
	await settle()

	var red := knight_at(RED)
	var blue := knight_at(BLUE)
	if not expect(red != null and blue != null, "Both factions must appear in the controlled fixture."):
		quit(1)
		return
	var animated := red.material as ShaderMaterial
	var blue_material := blue.material as ShaderMaterial
	var red_phase := red.self_modulate.r
	var blue_phase := blue.self_modulate.r
	expect(animated.shader.resource_path.ends_with("knight_idle.gdshader") and
		blue_material.shader == animated.shader and blue_material != animated and red_phase != blue_phase,
		"The knights did not share the idle shader with distinct colors and phases.")
	expect(animated.get_shader_parameter("idle_weights") == blue_material.get_shader_parameter("idle_weights"),
		"The factions did not share weight data.")
	var reflections: int = board.call("ReadWaterReflectionCount")
	var water := board.find_child("WaterSurface", true, false) as Node2D
	var reflection_data: Texture2D = water.material.get_shader_parameter("reflected_tiles")
	var count := red.get_parent().get_child_count()
	expect(reflections > 0 and reflection_data != null, "The fixture lacked water reflections.")

	await check_menu()
	var controls := game.find_child("KnightIdleControls", true, false)
	var enabled := controls.find_child("idle_enabled", true, false) as CheckButton
	var variation := controls.find_child("idle_phase", true, false) as CheckButton
	var intensity := controls.find_child("idle_intensity", true, false) as HSlider
	game.get_node("DebugMenu").hide()
	enabled.button_pressed = false
	await settle()
	var static_art := red.material as ShaderMaterial
	var red_before := await capture_knight(red)
	var blue_before := await capture_knight(blue)
	expect(static_art.shader.resource_path.ends_with("faction_recolor.gdshader") and red.self_modulate == Color.WHITE,
		"The master toggle did not restore the original material.")
	enabled.button_pressed = true
	intensity.value = 1.5
	expect(red.material == animated and blue.material == blue_material, "Tuning recreated a faction material.")
	variation.button_pressed = false
	expect(animated.get_shader_parameter("phase_variation") == 0.0, "The phase control did not synchronize the oscillators.")
	controls.find_child("KnightIdleReset", true, false).pressed.emit()
	expect(intensity.value == 1.0 and enabled.button_pressed and variation.button_pressed,
		"Reset did not restore the section's defaults.")
	game.get_node("DebugMenu").hide()

	game.call("SetTemporaryPresentation", true, true, true)
	await settle()
	expect(red.material == static_art and (await capture_knight(red)).get_data() == red_before.get_data() and
		(await capture_knight(blue)).get_data() == blue_before.get_data(),
		"Reduced motion did not restore exact static pixels for both factions.")
	game.call("SetTemporaryPresentation", true, false, false)
	game.get_node("AnimatedBackground").set("MotionEnabled", false)
	await save_frame("knight-idle-fitted")
	board.call("FocusCameraForReview", 2.8, RED.x, RED.y)
	await settle()
	var red_a := await capture_knight(red)
	var blue_a := await capture_knight(blue)
	board.call("SetKnightIdleReviewTime", PHASE_B)
	var red_b := await capture_knight(red)
	var blue_b := await capture_knight(blue)
	expect(red_a.get_data() != red_b.get_data() and blue_a.get_data() != blue_b.get_data(),
		"Changing shader time did not move both visible knights.")
	expect_anchored(red_a, red_b)
	expect_anchored(blue_a, blue_b)
	expect_faction(red_b, true)
	expect_faction(blue_b, false)
	expect(water.material.get_shader_parameter("reflected_tiles") == reflection_data and
		board.call("ReadWaterReflectionCount") == reflections and red.get_parent().get_child_count() == count,
		"Time or a tuning change recreated pieces or reflection resources.")
	await save_frame("knight-idle-water-zoom")
	await verify_individual_components(controls, red)
	board.call("SetKnightIdleReviewTime", PHASE_B)
	await save_motion(red, blue)

	root.size = Vector2i(520, 890)
	await settle()
	expect(knight_at(RED) == red and red.self_modulate.r == red_phase and blue.self_modulate.r == blue_phase,
		"Zooming or portrait resize changed retained sprite phases.")
	game.call("LoadReflectionReview", "reflections-mixed", 0, false)
	await settle()
	expect(knight_at(RED) == red and red.self_modulate.r == red_phase and red.material == animated,
		"Republishing the same cells lost an unchanged phase or material.")
	game.call("LoadReflectionReview", "reflections-updates", 1, true)
	await settle()
	var former := knight_at(Vector2i(4, 3))
	game.call("LoadReflectionReview", "reflections-updates", 3, false)
	await settle()
	var castle := sprite_at(Vector2i(4, 3))
	expect(not is_instance_valid(former) and castle != null and castle.material.shader != animated.shader
		and castle.self_modulate == Color.WHITE, "A converted castle inherited knight animation.")
	game.queue_free()
	await settle()
	if not failed:
		print("Verified live submission, fixed-time motion, factions, static fallback, retained materials, camera and piece replacement.")
	quit(1 if failed else 0)

func verify_live_draft() -> void:
	var submit: Button = game.get_node("%Submit")
	for move in [Vector2i(1, 0), Vector2i(10, 11)]:
		var point: Vector2 = board.call("GetCameraReviewPoint", move.x, move.y)
		for down in [true, false]:
			var event := InputEventScreenTouch.new()
			event.index = 3
			event.position = point
			event.pressed = down
			root.push_input(event, true)
		expect(not submit.disabled, "Idle animation interfered with selecting a draft position.")
		submit.pressed.emit()
		await settle()
		if move.x == 1:
			game.get_node("%PlayerTwo").pressed.emit()
	expect(game.get_node("%Phase").text == "Draft · Round 2" and not game.call("IsPresentingTurn"),
		"Idle animation blocked publication or changed the draft result.")
	expect(knight_at(Vector2i(1, 0)) != null and knight_at(Vector2i(10, 11)) != null,
		"Expected both legally placed knights.")
	game.get_node("%NewMatch").pressed.emit()
	await settle()
	game.get_node("ConfirmNewMatch").get_ok_button().pressed.emit()
	await settle()
	expect(game.get_node("%Phase").text == "Draft · Round 1" and knight_at(Vector2i(1, 0)) == null,
		"Restart retained a previously presented knight.")

func check_menu() -> void:
	var shortcut := InputEventKey.new()
	shortcut.keycode = KEY_F12
	shortcut.pressed = true
	game.call("_UnhandledKeyInput", shortcut)
	await settle()
	var header := game.find_child("KnightIdleHeader", true, false) as Button
	var controls := game.find_child("KnightIdleControls", true, false) as VBoxContainer
	expect(header != null and controls != null and not controls.visible, "F12 did not expose a collapsed knight section.")
	header.button_pressed = true
	await settle()
	expect(controls.visible, "The knight section did not expand independently.")

func knight_at(cell: Vector2i) -> Sprite2D:
	var sprite := sprite_at(cell)
	return sprite if sprite != null and sprite.texture.resource_path.ends_with("knight_base.png") else null

func sprite_at(cell: Vector2i) -> Sprite2D:
	var point: Vector2 = board.call("GetCameraReviewPoint", cell.x, cell.y)
	for node in board.get_node("BattlefieldClip/BattlefieldContent").get_children():
		if node is Sprite2D and node.get_global_transform_with_canvas().origin.distance_to(point) < 0.05:
			return node
	return null

func capture_knight(sprite: Sprite2D) -> Image:
	await RenderingServer.frame_post_draw
	var frame := root.get_texture().get_image()
	var bounds: Rect2 = root.get_stretch_transform() * sprite.get_global_transform_with_canvas() * sprite.get_rect()
	var position := Vector2i(bounds.position.ceil())
	return frame.get_region(Rect2i(position, Vector2i(bounds.end.floor()) - position))

func expect_anchored(a: Image, b: Image) -> void:
	var y := floori(a.get_height() * .94)
	var feet := Rect2i(0, y, a.get_width(), a.get_height() - y)
	expect(a.get_region(feet).get_data() == b.get_region(feet).get_data(), "Ground-contact pixels moved.")

func expect_faction(image: Image, red: bool) -> void:
	var shield := image.get_pixel(int(image.get_width() * .82), int(image.get_height() * .66))
	var helmet := image.get_pixel(int(image.get_width() * .46), int(image.get_height() * .38))
	expect(shield.r > shield.b if red else shield.b > shield.r, "The displaced shield lost its faction tint.")
	expect(absf(helmet.r - helmet.b) < .15, "Faction tint bled into silver armor.")

func verify_individual_components(controls: Node, red: Sprite2D) -> void:
	var all := ["breath", "plume", "cape"]
	for active: String in all:
		for component: String in all:
			controls.find_child(component + "_enabled", true, false).button_pressed = component == active
		board.call("SetKnightIdleReviewTime", PHASE_A)
		var a := await capture_knight(red)
		board.call("SetKnightIdleReviewTime", PHASE_B)
		var b := await capture_knight(red)
		expect(a.get_data() != b.get_data(), "%s did not move in isolation." % active)
		expect_anchored(a, b)
	controls.find_child("KnightIdleReset", true, false).pressed.emit()

func save_frame(name: String) -> void:
	if not output.is_empty():
		await RenderingServer.frame_post_draw
		expect(root.get_texture().get_image().save_png(output.path_join(name + ".png")) == OK, "Could not capture " + name)

func save_motion(red: Sprite2D, blue: Sprite2D) -> void:
	if output.is_empty():
		return
	for tick in range(60):
		board.call("SetKnightIdleReviewTime", tick / 20.0)
		await settle()
		var a := await capture_knight(red)
		var b := await capture_knight(blue)
		var strip := Image.create_empty(a.get_width() + b.get_width(), maxi(a.get_height(), b.get_height()), false, a.get_format())
		strip.blit_rect(a, Rect2i(Vector2i.ZERO, a.get_size()), Vector2i.ZERO)
		strip.blit_rect(b, Rect2i(Vector2i.ZERO, b.get_size()), Vector2i(a.get_width(), 0))
		expect(strip.save_png(output.path_join("motion-%03d.png" % tick)) == OK, "Could not capture motion.")

func settle() -> void:
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw

func expect(condition: bool, message: String) -> bool:
	if not condition:
		failed = true
		push_error(message)
	return condition
