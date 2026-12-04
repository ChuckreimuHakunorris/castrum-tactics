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
	await verify_expanding_frame(score)
	var water: int = board.call("ReadWaterAtlasIndex", 5, 5)
	var center := view().get_center()
	touch(0, center - Vector2(30, 0), true)
	touch(1, center + Vector2(30, 0), true)
	drag(1, center + Vector2(90, 0))
	touch(1, center + Vector2(90, 0), false)
	touch(0, center - Vector2(30, 0), false)
	expect(is_equal_approx(zoom(), 2.0) and submit.disabled and not fit.disabled,
		"Pinching did not zoom or produced a provisional selection.")
	var zoomed_banner := score.get_global_rect()
	var moved_from := point(FIRST)
	touch(0, center, true)
	drag(0, center + Vector2(32, 29))
	touch(0, center + Vector2(32, 29), false)
	expect(point(FIRST) != moved_from and submit.disabled, "Panning selected a square or did not translate.")
	expect(clip.clip_contents and content.get_child_count() > 5 and score.get_global_rect() == zoomed_banner,
		"The battlefield layers were not clipped together or panning moved the score banner.")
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
	root.size = Vector2i(480, 1000)
	await start_game(true)
	var tall_score: Control = board.get_node("TerritoryScoreBanner")
	await verify_expanding_frame(tall_score)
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

func verify_expanding_frame(score: Control) -> void:
	var grid: Rect2 = board.call("GetRenderedGridBounds")
	var canvas := board.get_global_transform_with_canvas()
	var fitted := view()
	var fitted_score := score.get_global_rect()
	expect(fitted.is_equal_approx(canvas * grid), "The fitted frame did not match the grid.")
	board.call("FocusCameraForReview", 3.0, 0, 0)
	var expanded := view()
	var available := canvas * Rect2(Vector2.ZERO, board.size)
	var score_rect := score.get_global_transform_with_canvas() * Rect2(Vector2.ZERO, score.size)
	expect(expanded.get_area() > fitted.get_area() and available.encloses(expanded.grow(2)),
		"Maximum zoom did not expand the battlefield within the available area.")
	expect(score.get_global_rect() != fitted_score and available.encloses(score_rect) and
		is_equal_approx(score_rect.position.x, expanded.position.x) and
		is_equal_approx(score_rect.size.x, expanded.size.x) and score_rect.end.y < expanded.position.y,
		"The enlarged frame and territory banner did not move together.")
	var points := frame_sample_points(score, expanded)
	var zoomed := await sample_pixels(points)
	for i in range(zoomed.size()):
		var color := zoomed[i]
		expect(color.r > 0.7 and color.b > 0.9, "Frame or banner sample %d was hidden: %s" % [i, color])
	expect(expanded.has_point(point(Vector2i.ZERO)), "The top-left square became unreachable.")
	board.call("FocusCameraForReview", 3.0, 11, 11)
	expect(view() == expanded and expanded.has_point(point(Vector2i(11, 11))),
		"Panning moved the expanded window or made the bottom-right square unreachable.")
	expect(await sample_pixels(points) == zoomed, "Panning changed the board frame or territory banner.")
	await capture("expanded-frame-landscape" if root.size.x > root.size.y else "expanded-frame-portrait")
	fit.pressed.emit()
	expect(view().is_equal_approx(fitted) and score.get_global_rect().is_equal_approx(fitted_score),
		"Returning to fit left the frame or territory banner enlarged.")

func frame_sample_points(score: Control, rect: Rect2) -> Array[Vector2]:
	return [
		Vector2(rect.position.x - 1, rect.get_center().y),
		Vector2(rect.end.x + 1, rect.get_center().y),
		Vector2(rect.get_center().x, rect.position.y - 1),
		Vector2(rect.get_center().x, rect.end.y + 1),
		score.get_global_transform_with_canvas() * (score.size * Vector2(0.5, 0.16)),
	]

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
	var colors := await sample_pixels([point(cell)])
	return colors[0]

func sample_pixels(points: Array[Vector2]) -> PackedColorArray:
	await RenderingServer.frame_post_draw
	var frame := root.get_texture().get_image()
	var scale := Vector2(frame.get_size()) / root.get_visible_rect().size
	var colors := PackedColorArray()
	for sample in points:
		colors.append(frame.get_pixelv(Vector2i(sample * scale)))
	return colors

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
	var pulse: Node2D = board.find_child("OpponentLastMovePulse", true, false)
	if expect(pulse != null and pulse.is_visible_in_tree() and
			pulse.get_global_transform_with_canvas().origin.is_equal_approx(point(first)),
			"The zoomed draft did not highlight only the opponent's resolved piece."):
		var base := await pixel_at(first)
		var changed := false
		for i in range(4):
			await create_timer(0.16).timeout
			var sample := await pixel_at(first)
			if absf(sample.r - base.r) + absf(sample.g - base.g) + absf(sample.b - base.b) > 0.06:
				changed = true
				break
		expect(changed, "The opponent's overlay did not pulse on the rendered sprite.")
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

func expect(condition: bool, message: String) -> bool:
	if not condition:
		failed = true
		push_error(message)
	return condition
