extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
var game: Node
var board: Control
var failed := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	root.size = Vector2i(900, 650)
	await start_fixture()
	await update(0, true)
	await update(1)
	var red := sprite_at(Vector2(4, 3))
	if not expect(red != null, "The first knight was not drawn."):
		quit(1)
		return
	var red_id := red.get_instance_id()
	var red_material := red.material
	await update(1)
	var retained := sprite_at(Vector2(4, 3))
	if not expect(retained != null and retained.get_instance_id() == red_id and retained.material == red_material,
		"An equivalent board publication replaced an unchanged piece or material."):
		quit(1)
		return
	await update(2)
	var blue := sprite_at(Vector2(4, 3))
	if not expect(blue != null and blue.material != red_material,
		"An ownership change kept the old knight material."):
		quit(1)
		return
	var blue_art := blue.texture
	await update(3)
	var left := sprite_at(Vector2(4, 3))
	var right := sprite_at(Vector2(5, 3))
	if not expect(left != null and right != null and left.texture != right.texture and left.texture != blue_art,
		"The upgrade and its castle neighbour did not select the two endpoint artworks."):
		quit(1)
		return
	var left_id := left.get_instance_id()
	root.size = Vector2i(720, 880)
	await settle()
	left = sprite_at(Vector2(4, 3))
	expect(left != null and left.get_instance_id() == left_id, "Resizing did not reposition the retained sprite.")
	root.size = Vector2i(900, 650)
	await settle()
	var incremental := await board_pixels()
	await update(4)
	var grave := sprite_at(Vector2(4, 3))
	expect(grave != null and grave.material == null and sprite_at(Vector2(5, 3)) == null,
		"The previous castles survived their removal or the neutral grave was missing.")
	await update(0)
	expect(sprite_at(Vector2(4, 3)) == null and board.call("ReadWaterReflectionCount") == 0,
		"The cleared board retained the removed piece or its reflection.")
	game.queue_free()
	await settle()
	await start_fixture()
	await update(3, true)
	var full := await board_pixels()
	expect(incremental == full, "Incremental rendering differed from direct construction of the final board.")
	if not failed:
		print("Verified stable piece identity, faction changes, castle artwork, resize, grave removal and full-render equivalence.")
	quit(1 if failed else 0)

func start_fixture() -> void:
	game = SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "great-divide")
	game.call("SetTemporaryPresentation", true, true, false)
	root.add_child(game)
	board = game.get_node("%BoardRenderer")
	board.call("SetCastleTiling", true)
	board.call("SetWaterReviewMode", 1)
	await settle()

func update(stage: int, refresh_visuals := false) -> void:
	game.call("LoadReflectionReview", "reflections-updates", stage, refresh_visuals)
	await settle()

func sprite_at(cell: Vector2) -> Sprite2D:
	var grid: Rect2 = board.call("GetRenderedGridBounds")
	var center := grid.position + (cell + Vector2(0.5, 0.5)) * grid.size / 12
	for child in board.get_children():
		if child is Sprite2D and child.position.distance_to(center) < 0.01:
			return child
	return null

func board_pixels() -> PackedByteArray:
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	var grid: Rect2 = board.call("GetRenderedGridBounds")
	var scale := Vector2(image.get_size()) / root.get_visible_rect().size
	var origin := board.get_global_transform_with_canvas() * grid.position
	# Keep the sample within the opaque board and exclude its rounded frame and shadow.
	return image.get_region(Rect2i(Vector2i(origin * scale) + Vector2i(2, 2), Vector2i(grid.size * scale) - Vector2i(4, 4))).get_data()

func settle() -> void:
	for frame in range(3):
		await process_frame

func expect(condition: bool, message: String) -> bool:
	if not condition:
		failed = true
		push_error(message)
	return condition
