extends SceneTree

const SCENE := preload("res://Scenes/main.tscn")
const FIRST := Vector2i(1, 0)
const OPPOSITE := Vector2i(10, 11)
const NEARBY := Vector2i(1, 5)
var game: Node
var board: Control
var fit: Button
var submit: Button
var failed := false

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	root.size = Vector2i(900, 650)
	await start_game(false)
	expect(board.get_node_or_null("BattlefieldClip") == null and fit == null,
		"Ordinary desktop play created mobile camera controls.")
	game.queue_free()
	await settle()
	await start_game(true)
	var clip: Control = board.get_node("BattlefieldClip")
	var content: Node2D = clip.get_node("BattlefieldContent")
	var score: Control = board.get_node("TerritoryScoreBanner")
	var banner_rect := score.get_global_rect()
	var water: int = board.call("ReadWaterAtlasIndex", 5, 5)
	var center := view().get_center()
	touch(0, center - Vector2(30, 0), true)
	touch(1, center + Vector2(30, 0), true)
	drag(1, center + Vector2(90, 0))
	touch(1, center + Vector2(90, 0), false)
	touch(0, center - Vector2(30, 0), false)
	expect(is_equal_approx(zoom(), 2.0) and submit.disabled and not fit.disabled,
		"Pinching did not zoom or produced a provisional selection.")
	var moved_from := point(FIRST)
	touch(0, center, true)
	drag(0, center + Vector2(32, 29))
	touch(0, center + Vector2(32, 29), false)
	expect(point(FIRST) != moved_from and submit.disabled, "Panning selected a square or did not translate.")
	expect(clip.clip_contents and content.get_child_count() > 5 and score.get_global_rect() == banner_rect,
		"The battlefield layers were not clipped together or a gesture moved the score banner.")
	expect(board.call("ReadWaterAtlasIndex", 5, 5) == water, "A gesture reconfigured the water atlas.")
	await capture("pinch-pan")
	fit.pressed.emit()
	expect(zoom() == 1 and fit.disabled, "The fit control did not restore the fitted board.")
	var emulated := InputEventMouseButton.new()
	emulated.button_index = MOUSE_BUTTON_LEFT
	emulated.device = InputEvent.DEVICE_ID_EMULATION
	emulated.position = point(FIRST)
	emulated.pressed = true
	root.push_input(emulated, true)
	emulated.pressed = false
	root.push_input(emulated, true)
	expect(submit.disabled, "A touch-emulated mouse event selected a square.")
	await reveal(FIRST, OPPOSITE, true)
	game.queue_free()
	await settle()
	root.size = Vector2i(720, 880)
	await start_game(true)
	var tall_score: Control = board.get_node("TerritoryScoreBanner")
	var score_bottom := tall_score.get_global_transform_with_canvas() * Vector2(0, tall_score.size.y)
	expect(view().position.y >= score_bottom.y - 0.01,
		"The tall battlefield clipping region can cover the stationary score banner.")
	await verify_water_pixels()
	await reveal(FIRST, NEARBY, false)
	var retained: Node2D = board.get_node("BattlefieldClip/BattlefieldContent")
	root.size = Vector2i(900, 650)
	await settle()
	expect(board.get_node("BattlefieldClip/BattlefieldContent") == retained and zoom() >= 1,
		"Resizing replaced battlefield layers or produced an invalid pose.")
	if not failed:
		print("Verified Android camera routing, clipping, fitted reset, pan and zoom-out turn reveal, and desktop isolation.")
	quit(1 if failed else 0)

func start_game(camera_enabled: bool) -> void:
	game = SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "great-divide")
	game.call("SetTemporaryPresentation", true, false, true)
	if camera_enabled:
		game.call("EnableCameraReview")
	root.add_child(game)
	await settle()
	board = game.get_node("%BoardRenderer")
	submit = game.get_node("%Submit")
	fit = game.find_child("FitBattlefield", true, false)

func verify_water_pixels() -> void:
	const CELL := Vector2i(5, 9)
	board.call("SetWaterReviewMode", 1)
	var fitted := await pixel_at(CELL)
	board.call("FocusCameraForReview", 2.5, CELL.x, CELL.y)
	await settle()
	var zoomed := await pixel_at(CELL)
	expect(fitted.r < 0.6 and fitted.b > fitted.r and
		Vector3(fitted.r, fitted.g, fitted.b).distance_to(Vector3(zoomed.r, zoomed.g, zoomed.b)) < 0.15,
		"At the same visible square the cached water mesh disappeared after a zoom and pan. %s %s" % [fitted, zoomed])
	fit.pressed.emit()

func pixel_at(cell: Vector2i) -> Color:
	await RenderingServer.frame_post_draw
	var frame := root.get_texture().get_image()
	var pixels := point(cell) * Vector2(frame.get_size()) / root.get_visible_rect().size
	return frame.get_pixelv(Vector2i(pixels))

func reveal(first: Vector2i, second: Vector2i, needs_zoom_out: bool) -> void:
	var scores := score_text()
	touch(2, point(first), true)
	expect(submit.disabled, "A press selected before release.")
	touch(2, point(first), false)
	expect(not submit.disabled, "A fitted touch release did not select its target.")
	submit.pressed.emit()
	await settle()
	game.get_node("%PlayerTwo").pressed.emit()
	touch(2, point(second), true)
	touch(2, point(second), false)
	expect(not submit.disabled, "The second player could not select their draft target.")
	var original_zoom := 3.0 if needs_zoom_out else 1.65
	game.get_node("%BoardRenderer").call("FocusCameraForReview", original_zoom, 10, 11)
	expect(not view().has_point(point(first)) and not submit.disabled,
		"Camera movement changed the pending selection or failed to hide the first target.")
	var before := point(first)
	await capture("zoom-out-before" if needs_zoom_out else "pan-before")
	submit.pressed.emit()
	expect(game.call("IsPresentingTurn") and submit.disabled and fit.disabled and score_text() == scores,
		"A zoomed turn did not retain the pre-resolution score and gate gameplay.")
	expect(not board.call("ReadPieceSpriteVisible", first.x, first.y) and not board.call("ReadPieceSpriteVisible", second.x, second.y),
		"The resolved pieces appeared before the camera moved.")
	touch(3, view().get_center(), true)
	await create_timer(0.13).timeout
	await capture("zoom-out-during" if needs_zoom_out else "pan-during")
	for frame in range(120):
		if not game.call("IsPresentingTurn"):
			break
		await process_frame
	touch(3, view().get_center(), false)
	expect(not game.call("IsPresentingTurn") and submit.disabled,
		"The input gate stayed active or a release from the reveal selected a square.")
	expect(view().has_point(point(first)) and view().has_point(point(second)) and point(first) != before,
		"The final view omitted a resolved action.")
	expect(zoom() < original_zoom if needs_zoom_out else is_equal_approx(zoom(), original_zoom),
		"The reveal used the wrong adjustment for the event bounds.")
	expect(board.call("ReadPieceSpriteVisible", first.x, first.y) and board.call("ReadPieceSpriteVisible", second.x, second.y),
		"The resolved board was not published.")
	expect(game.get_node("%Phase").text == "Draft · Round 2", "The resolved draft did not advance.")
	await capture("zoom-out-after" if needs_zoom_out else "pan-after")

func score_text() -> String:
	var banner := board.get_node("TerritoryScoreBanner/Content")
	return banner.get_node("PlayerOneScore").text + ":" + banner.get_node("PlayerTwoScore").text

func capture(name: String) -> void:
	var output := OS.get_environment("CASTRUM_CAMERA_SCREENSHOTS")
	if output.is_empty():
		return
	await RenderingServer.frame_post_draw
	expect(root.get_texture().get_image().save_png(output.path_join(name + ".png")) == OK, "Could not save " + name)

func zoom() -> float:
	return board.call("GetCameraReviewZoom")

func view() -> Rect2:
	return board.call("GetCameraReviewView")

func point(cell: Vector2i) -> Vector2:
	return board.call("GetCameraReviewPoint", cell.x, cell.y)

func touch(index: int, where: Vector2, pressed: bool) -> void:
	var event := InputEventScreenTouch.new()
	event.index = index
	event.position = where
	event.pressed = pressed
	root.push_input(event, true)

func drag(index: int, where: Vector2) -> void:
	var event := InputEventScreenDrag.new()
	event.index = index
	event.position = where
	root.push_input(event, true)

func settle() -> void:
	for frame in range(6):
		await process_frame

func expect(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
