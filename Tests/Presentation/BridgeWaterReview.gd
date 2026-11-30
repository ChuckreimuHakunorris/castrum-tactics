extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
var output := ""
var baseline := false
var failed := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	output = OS.get_environment("CASTRUM_BRIDGE_WATER_SCREENSHOTS")
	baseline = OS.get_environment("CASTRUM_BRIDGE_WATER_BASELINE") == "1"
	root.size = Vector2i(1100, 760)
	var game := SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "great-divide")
	root.add_child(game)
	await settle()
	var board := game.get_node("%BoardRenderer") as Control
	var water := board.get_node_or_null("WaterSurface") as Node2D
	if water == null or not water.material is ShaderMaterial:
		push_error("The bridge water review needs the Compatibility shader.")
		quit(1)
		return
	board.call("SetWaterReviewMode", 1)
	await capture("great-divide")
	for entry in [["wide-ew", "ew", 4, 5, "mixed"], ["wide-ns", "ns", 4, 5, "snow"],
			["lake", "lake", 0, 0, "mixed"], ["irregular", "irregular", 0, 0, "grass"]]:
		var name: String = entry[0]
		game.call("LoadBridgeReview", entry[1], entry[2], entry[3], entry[4], 0)
		board.call("SetWaterReviewMode", 1)
		var intact := depth_field(water)
		var railings: int = board.call("ReadBridgeRailingCount")
		game.call("SetBridgeReviewDamage", 1)
		var damaged := depth_field(water)
		expect(intact.get_data() == damaged.get_data(), "Bridge health changed the depth field for " + name)
		expect(railings > 0 and board.call("ReadBridgeRailingCount") == railings, "Bridge damage changed the external rails for " + name)
		await capture(name + "-phase-zero")
		board.call("SetWaterReviewMode", 0)
		await capture(name + "-animated")
		board.call("SetWaterReviewMode", 8)
		await capture(name + "-fallback")
		expect(water.material == null, "The static fallback retained a shader for " + name)
		board.call("SetWaterReviewMode", 1)
		game.call("LoadBridgeWaterReference", entry[1], entry[2], entry[3], entry[4])
		var reference := depth_field(water)
		var equal := damaged.get_data() == reference.get_data()
		expect(equal != baseline, "Unexpected bridge/reference depth equality for " + name)
		if name == "lake" and not baseline:
			var center := damaged.get_pixel(4 * 24 + 12, 5 * 24 + 12).r
			var near_bank := damaged.get_pixel(24 + 1, 5 * 24 + 12).r
			expect(center > near_bank, "The real lake shore no longer has a depth gradient.")
		if not output.is_empty():
			expect(damaged.save_png(output.path_join(name + "-depth.png")) == OK, "Could not save bridge depth image.")
			expect(reference.save_png(output.path_join(name + "-reference.png")) == OK, "Could not save open water reference.")
		print("%s %dx%d depth SHA-256 %s (all water %s)" % [name, damaged.get_width(), damaged.get_height(),
			sha256(damaged.get_data()), sha256(reference.get_data())])
	if not failed:
		print("Verified bridge depth diagnostics and animated, phase-zero, and fallback renderer captures.")
	quit(1 if failed else 0)

func sha256(pixels: PackedByteArray) -> String:
	var context := HashingContext.new()
	context.start(HashingContext.HASH_SHA256)
	context.update(pixels)
	return context.finish().hex_encode()

func depth_field(water: Node2D) -> Image:
	var material := water.material as ShaderMaterial
	var distance: Texture2D = material.get_shader_parameter("shore_distance")
	var field := distance.get_image()
	return Image.create_from_data(field.get_width(), field.get_height(), false, Image.FORMAT_L8, field.get_data())

func capture(name: String) -> void:
	await settle()
	if not output.is_empty():
		await RenderingServer.frame_post_draw
		expect(root.get_texture().get_image().save_png(output.path_join(name + ".png")) == OK, "Could not save " + name)

func settle() -> void:
	await process_frame
	await process_frame
	await process_frame

func expect(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
