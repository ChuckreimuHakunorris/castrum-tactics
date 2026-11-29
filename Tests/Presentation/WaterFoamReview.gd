extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
const MAPS := ["blockhouse", "island-keep", "twin-basins", "great-divide", "river-bend", "crownfall-basin"]
var output := ""
var game: Node
var board: Control
var layer: Node2D
var material: ShaderMaterial

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_FOAM_SCREENSHOTS")
	root.size = Vector2i(900, 650)
	for id: String in MAPS:
		game = SCENE.instantiate()
		game.set("Mode", 1)
		game.set("MapIdOverride", id)
		root.add_child(game)
		await settle()
		board = game.get_node("%BoardRenderer")
		layer = board.get_node("WaterSurface")
		material = layer.material as ShaderMaterial
		if not require(material != null, "Compatibility shader failed on " + id):
			quit(1)
			return
		await capture(id + "-landscape")
		if id == "blockhouse":
			if not await verify():
				quit(1)
				return
		if id in ["island-keep", "great-divide"] and not await verify_geometry(id):
			quit(1)
			return
		if id in ["blockhouse", "great-divide"]:
			root.size = Vector2i(460, 820)
			await settle()
			await capture(id + "-portrait")
			root.size = Vector2i(900, 650)
			await settle()
		if not output.is_empty() and id in ["island-keep", "great-divide"]:
			for i in range(32):
				await capture(id + "-motion-%02d" % i, true)
				await create_timer(0.08).timeout
		if id == "crownfall-basin":
			game.call("LoadReflectionReview", "reflections-mixed", 0, true)
			await settle()
			if not require(board.call("ReadWaterReflectionCount") == 10, "Reflection comparison lost its sources."):
				quit(1)
				return
			await capture("foam-over-reflections")
		game.queue_free()
		await process_frame
	print("Verified shoreline foam, separated water and land regions, reduced motion, fallback, and F12 reset.")
	quit()

func verify() -> bool:
	board.call("SetWaterReviewMode", 1)
	material.set_shader_parameter("shore_foam_enabled", false)
	await settle()
	var off := await capture("foam-off", true)
	var reference_path := OS.get_environment("CASTRUM_FOAM_REFERENCE_SHADER")
	if not reference_path.is_empty() and not await compare_reference(reference_path, off):
		return false
	material.set_shader_parameter("shore_foam_enabled", true)
	material.set_shader_parameter("shore_foam_brightness_variation", 0.0)
	material.set_shader_parameter("shore_foam_thickness_variation", 0.0)
	material.set_shader_parameter("shore_foam_fringe_opacity", 0.0)
	await settle()
	await capture("foam-uniform", true)
	material.set_shader_parameter("shore_foam_brightness_variation", 1.0)
	material.set_shader_parameter("shore_foam_thickness_variation", 0.33)
	await settle()
	await capture("foam-varied", true)
	material.set_shader_parameter("shore_foam_fringe_opacity", 0.16)
	await settle()
	var on := await capture("foam-final", true)
	await create_timer(0.18).timeout
	var still := await capture("", true)
	if not require(on.get_data() == still.get_data(), "Reduced-motion foam changed between frames."):
		return false
	if not require(region(on, Rect2(2.6, 2, 2.8, 0.34)) != region(off, Rect2(2.6, 2, 2.8, 0.34)),
		"Foam was absent from the north shore."):
		return false
	for x in [2.86, 3.04, 3.86, 4.04, 4.86, 5.04]:
		var seam := Rect2(x, 2.03, 0.10, 0.27)
		if not require(region(on, seam) != region(off, seam), "Foam disappeared at a connected shore tile edge."):
			return false
	if not require(region(on, Rect2(3.45, 2.75, 1.1, 1.5)) == region(off, Rect2(3.45, 2.75, 1.1, 1.5)),
		"Foam reached the open lake or an interior grid edge."):
		return false
	if not require(region(on, Rect2(0.15, 2.15, 1.6, 2.65)) == region(off, Rect2(0.15, 2.15, 1.6, 2.65)),
		"Foam appeared on dry grass."):
		return false
	material.set_shader_parameter("shore_foam_strength", 0.0)
	await settle()
	var zero := await capture("", true)
	if not require(zero.get_data() == off.get_data(), "Zero-strength foam changed the accepted water."):
		return false
	material.set_shader_parameter("shore_foam_strength", 0.75)
	for width in [1, 2, 3]:
		material.set_shader_parameter("shore_foam_width", float(width))
		await settle()
		await capture("foam-width-%d" % width, true)
	material.set_shader_parameter("shore_foam_width", 2.0)
	for strength in [0.50, 0.75, 1.0]:
		material.set_shader_parameter("shore_foam_strength", strength)
		await settle()
		await capture("foam-strength-%03d" % roundi(strength * 100), true)
	material.set_shader_parameter("shore_foam_strength", 0.75)
	board.call("SetWaterReviewMode", 8)
	await settle()
	if not require(layer.material == null, "Baked fallback retained a shader effect."):
		return false
	await capture("foam-fallback", true)
	board.call("SetWaterReviewMode", 0)
	return await verify_controls()

func verify_geometry(id: String) -> bool:
	board.call("SetWaterReviewMode", 1)
	material.set_shader_parameter("shore_foam_enabled", false)
	await settle()
	var off := await capture("", true)
	material.set_shader_parameter("shore_foam_enabled", true)
	await settle()
	var on := await capture("", true)
	board.call("SetWaterReviewMode", 0)
	if id == "island-keep":
		var outer := Rect2(3.02, 2.03, 0.33, 0.30)
		var inner := Rect2(3.68, 2.68, 0.31, 0.31)
		var size := Vector2(10, 9)
		return require(region(off, outer, size) != region(on, outer, size) and
			region(off, inner, size) != region(on, inner, size), "Foam missed an inner or outer corner.")
	var bridge := Rect2(5.24, 5.37, 0.51, 0.23)
	var bank := Rect2(5.05, 3.25, 0.27, 0.54)
	var size := Vector2(12, 12)
	return require(region(off, bridge, size) == region(on, bridge, size) and
		region(off, bank, size) != region(on, bank, size), "Foam missed the river bank or covered the bridge deck.")

func verify_controls() -> bool:
	var event := InputEventKey.new()
	event.keycode = KEY_F12
	event.pressed = true
	Input.parse_input_event(event)
	await settle()
	var window := game.get_node_or_null("WaterTuning") as Window
	if not require(window != null and window.visible, "F12 did not open on wet terrain."):
		return false
	var toggle := window.find_child("shore_foam_enabled", true, false) as CheckButton
	var width := window.find_child("shore_foam_width", true, false) as HSlider
	var strength := window.find_child("shore_foam_strength", true, false) as HSlider
	if not require(width.min_value == 0.5 and width.max_value == 6.0 and width.step == 0.5 and
		strength.min_value == 0.0 and strength.max_value == 1.0 and is_equal_approx(strength.step, 0.05),
		"Foam controls have incorrect ranges."):
		return false
	toggle.button_pressed = false
	width.value = 3.0
	strength.value = 0.50
	if not require(not material.get_shader_parameter("shore_foam_enabled") and
		is_equal_approx(material.get_shader_parameter("shore_foam_width"), 3.0) and
		is_equal_approx(material.get_shader_parameter("shore_foam_strength"), 0.50), "Foam controls did not apply live."):
		return false
	window.find_child("Reset", true, false).pressed.emit()
	window.close_requested.emit()
	return require(material.get_shader_parameter("shore_foam_enabled") and
		is_equal_approx(material.get_shader_parameter("shore_foam_width"), 2.0) and
		is_equal_approx(material.get_shader_parameter("shore_foam_strength"), 0.75), "F12 reset did not restore foam.")

func compare_reference(path: String, off: Image) -> bool:
	var reference_shader := Shader.new()
	reference_shader.code = FileAccess.get_file_as_string(path)
	var reference := ShaderMaterial.new()
	reference.shader = reference_shader
	for field: Dictionary in reference_shader.get_shader_uniform_list():
		var value: Variant = material.get_shader_parameter(field.name)
		if value != null:
			reference.set_shader_parameter(field.name, value)
	layer.material = reference
	await settle()
	var reference_image := await capture("", true)
	layer.material = material
	return require(reference_image.get_data() == off.get_data(), "Foam-off differs from the accepted shader.")

func region(image: Image, cells: Rect2, dimensions := Vector2(8, 7)) -> PackedByteArray:
	var pitch := Vector2(image.get_size()) / dimensions
	return image.get_region(Rect2i(Vector2i(cells.position * pitch), Vector2i(cells.size * pitch))).get_data()

func settle() -> void:
	for frame in range(3):
		await process_frame

func capture(name: String, crop := false) -> Image:
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	if crop:
		var grid: Rect2 = board.call("GetRenderedGridBounds")
		var origin := board.get_global_transform_with_canvas() * grid.position
		var scale := Vector2(image.get_size()) / root.get_visible_rect().size
		image = image.get_region(Rect2i(Vector2i(origin * scale), Vector2i(grid.size * scale)))
	if not output.is_empty() and not name.is_empty() and image.save_png(output.path_join(name + ".png")) != OK:
		push_error("Could not save " + name)
		quit(1)
	return image

func require(condition: bool, message: String) -> bool:
	if not condition:
		push_error(message)
	return condition
