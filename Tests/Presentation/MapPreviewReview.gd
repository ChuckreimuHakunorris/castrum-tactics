extends SceneTree

const MATCH_SCENE := preload("res://Scenes/main.tscn")
const MAPS := ["open-meadow", "great-divide", "demonstration", "island-keep", "granite-orchard", "snowmelt-green",
	"crag-cross", "pale-flintmoor"]
const SIZES := [Vector2i(900, 650), Vector2i(461, 789), Vector2i(1013, 521)]
const SCALES := [1.0, 0.9, 1.25]
const GRID := "526749"
const OLD_GRID := "293b2a"
const DECK := "b68b53"
const RAIL := "795732"
const PLANK := "896438"
const WATER := "419fce"
const GRASS := "8cba58"
const GOLD := "ffda53"

var baseline := false
var output := ""
var failed := false
var preview_draw_count := 0

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	baseline = OS.get_environment("CASTRUM_PREVIEW_BASELINE") == "1"
	output = OS.get_environment("CASTRUM_PREVIEW_SCREENSHOTS")
	var game := MATCH_SCENE.instantiate()
	game.set("Mode", 1)
	game.set("MapIdOverride", "great-divide")
	game.call("SetTemporaryPresentation", true, true, false)
	root.add_child(game)
	await settle()
	var board: Control = game.get_node("%BoardRenderer")
	board.call("SetWaterReviewMode", 1)
	await settle()
	var earlier := gameplay_image(board)
	save_image(earlier, "gameplay-before-picker")
	game.get_node("%NewMatch").pressed.emit()
	await settle()
	var dialog: ConfirmationDialog = game.get_node("ConfirmNewMatch")
	var preview: Control = dialog.get_node("Content/Settings/MapSelection/Preview/Board")
	preview.draw.connect(func() -> void: preview_draw_count += 1)
	var entries := dialog.get_node("Content/Settings/MapSelection/Picker/Scroll/Entries")
	for index in SIZES.size():
		root.size = SIZES[index]
		root.content_scale_factor = SCALES[index]
		await settle()
		for id: String in MAPS:
			entries.get_node(id).pressed.emit()
			await settle()
			var definition: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://Maps/" + id + ".json"))
			var dims := Vector2i(int(definition.width), int(definition.height))
			var frame := dialog.get_texture().get_image()
			var canvas := transform_to_target(preview)
			var bounds := canvas * (preview.call("GetGridBounds") as Rect2)
			if baseline and id in ["open-meadow", "great-divide", "demonstration"]:
				measure_original(frame, bounds, dims, "%s-%d" % [id, index])
			if not baseline:
				expect(preview.get_child_count() == 0, "Picker created child rendering nodes on " + id)
				check_layout(preview, definition, dims)
				check_grid(frame, bounds, dims, "%s-%d" % [id, index])
			if index == 0 or id in ["open-meadow", "great-divide", "demonstration"]:
				save_frame("%s-%d" % [id, index])
				save_crop(frame, bounds, "%s-%d-board" % [id, index])
	if not baseline:
		entries.get_node("great-divide").pressed.emit()
		await settle()
		var count := preview_draw_count
		await settle()
		expect(count > 0 and preview_draw_count == count, "The unchanged wet preview queued extra draws.")
	dialog.get_cancel_button().pressed.emit()
	root.size = SIZES[0]
	root.content_scale_factor = 1.0
	await settle()
	var later := gameplay_image(board)
	expect(earlier.get_data() == later.get_data(), "Opening the picker changed production board pixels.")
	save_image(later, "gameplay-after-picker")
	game.queue_free()
	await settle()
	if not baseline:
		await check_fixtures()
	if not failed:
		print("Verified schematic preview layouts, starts, grid pixels and bridge fixtures." if not baseline else "Captured original grid pixel distributions.")
	quit(1 if failed else 0)

func check_layout(preview: Control, definition: Dictionary, dims: Vector2i) -> void:
	var bounds: Rect2 = preview.call("GetGridBounds")
	expect(is_equal_approx(bounds.size.x / dims.x, bounds.size.y / dims.y),
		"Logical tile pitch differs across axes on " + definition.id)
	expect(Rect2(Vector2.ZERO, preview.size).encloses(bounds),
		"Preview exceeds the allocated rectangle on " + definition.id)
	for y in dims.y:
		for x in dims.x:
			var letter: String = definition.layout[y][x]
			expect(preview.call("IsStartingPosition", x, y) == (letter == "S"), "Starting position differs on " + definition.id)
			expect(preview.call("IsTilePlayable", x, y) == (letter != "#"), "Terrain accessibility differs on " + definition.id)

func check_grid(image: Image, bounds: Rect2, dims: Vector2i, label_text: String) -> void:
	var origin := Vector2i(bounds.position.round())
	var end := Vector2i(bounds.end.round())
	var pitch := bounds.size / Vector2(dims)
	var columns: Array[int] = [origin.x, end.x - 1]
	var rows: Array[int] = [origin.y, end.y - 1]
	for x in range(1, dims.x):
		columns.append(roundi(bounds.position.x + x * pitch.x))
	for y in range(1, dims.y):
		rows.append(roundi(bounds.position.y + y * pitch.y))
	var actual_columns: Array[int] = []
	var actual_rows: Array[int] = []
	var scan_y := roundi(bounds.position.y + .12 * pitch.y)
	var scan_x := roundi(bounds.position.x + .12 * pitch.x)
	for x in range(origin.x - 1, end.x + 1):
		if rgb(image, x, scan_y) == GRID:
			actual_columns.append(x)
	for y in range(origin.y - 1, end.y + 1):
		if rgb(image, scan_x, y) == GRID:
			actual_rows.append(y)
	columns.sort()
	rows.sort()
	expect(actual_columns == columns and actual_rows == rows,
		"%s grid mismatch. x %s expected %s y %s expected %s" % [label_text, actual_columns, columns, actual_rows, rows])
	for x in columns:
		for y in range(origin.y, end.y):
			if rgb(image, x, y) != GRID:
				expect(false, label_text + " has a break in a vertical boundary.")
				return
	for y in rows:
		for x in range(origin.x, end.x):
			if rgb(image, x, y) != GRID:
				expect(false, label_text + " has a break in a horizontal boundary.")
				return
	print("%s rendered pitch %.3f × %.3f. Grid columns %s, rows %s" % [label_text, pitch.x, pitch.y, actual_columns, actual_rows])

func measure_original(image: Image, bounds: Rect2, dims: Vector2i, label_text: String) -> void:
	var origin := Vector2i(bounds.position.round())
	var end := Vector2i(bounds.end.round())
	var pitch := bounds.size / Vector2(dims)
	var scan_y := roundi(bounds.position.y + .40 * pitch.y)
	var scan_x := roundi(bounds.position.x + .40 * pitch.x)
	var columns: Array[int] = []
	var rows: Array[int] = []
	for x in range(origin.x, end.x):
		if rgb(image, x, scan_y) == OLD_GRID:
			columns.append(x)
	for y in range(origin.y, end.y):
		if rgb(image, scan_x, y) == OLD_GRID:
			rows.append(y)
	print("%s rendered pitch %.3f × %.3f. Original grid runs x %s, y %s" % [label_text, pitch.x, pitch.y, run_lengths(columns), run_lengths(rows)])

func run_lengths(points: Array[int]) -> Array[int]:
	var runs: Array[int] = []
	for index in points.size():
		if index == 0 or points[index] != points[index - 1] + 1:
			runs.append(1)
		else:
			runs[-1] += 1
	return runs

func check_fixtures() -> void:
	for index in 3:
		var bridges := index == 1
		var fixture_script := load("res://Tests/Presentation/MapPreviewFixture.cs") as Script
		expect(fixture_script.can_instantiate(), "Build with CastrumPreviewReview=true for controlled terrain fixtures.")
		if not fixture_script.can_instantiate():
			return
		var fixture := Control.new()
		fixture.set_script(fixture_script)
		root.add_child(fixture)
		fixture.position = Vector2(17.3, 13.6)
		fixture.size = Vector2(361.4, 228.9)
		fixture.call("Populate", index)
		var preview: Control = fixture.get_node("Board")
		await settle()
		for scale_value: float in [1.0, 0.8, 1.25] if bridges else [1.0]:
			root.content_scale_factor = scale_value
			await settle()
			var frame := root.get_texture().get_image()
			var canvas := root.get_stretch_transform().translated_local(fixture.position.round())
			var bounds := canvas * (preview.call("GetGridBounds") as Rect2)
			var dims := Vector2i(5, 4) if index == 0 else Vector2i(15, 8)
			check_grid(frame, bounds, dims, "fixture %.2f" % scale_value)
			if bridges:
				check_bridges(frame, bounds, dims, preview)
			elif index == 0:
				var starts := 0
				for y in dims.y:
					for x in dims.x:
						if preview.call("IsStartingPosition", x, y):
							starts += 1
				expect(starts == 1 and preview.call("IsStartingPosition", 0, 3), "Terrain sheet fixture has incorrect starts.")
				var start := point_in_tile(bounds, dims, 0, 3, .4, .3)
				expect(rgb(frame, start.x, start.y) == GOLD, "Starting shield did not render over terrain.")
				var front := point_in_tile(bounds, dims, 4, 3, .5, .76)
				var rear := point_in_tile(bounds, dims, 4, 3, .5, .10)
				expect(preview.call("GetTerrainIcon", 4, 3) == "Pyramid" and
					rgb(frame, front.x, front.y) == "f8ce76" and rgb(frame, rear.x, rear.y) == "a96929",
					"The pyramid preview lost its four-face identity.")
			if scale_value == 1.0:
				save_crop(frame, bounds, ["terrain-icons", "bridge-fixtures", "ridge-and-woods"][index])
		fixture.queue_free()
		await settle()

func check_bridges(image: Image, bounds: Rect2, dims: Vector2i, preview: Control) -> void:
	var east_west: Array[Vector2i] = []
	var north_south: Array[Vector2i] = []
	for y in dims.y:
		for x in dims.x:
			match preview.call("GetTerrainIcon", x, y):
				"BridgeEastWest": east_west.append(Vector2i(x, y))
				"BridgeNorthSouth": north_south.append(Vector2i(x, y))
	for group in [east_west, north_south]:
		var horizontal: bool = group == east_west
		for cell: Vector2i in group:
			var has_lower_rail: bool = horizontal and cell.y + 1 < dims.y and preview.call("GetTerrainIcon", cell.x, cell.y + 1) == "Water"
			var lower_rail_top := point_in_tile(bounds, dims, cell.x, cell.y, 0.0, 0.8).y
			var minimum := point_in_tile(bounds, dims, cell.x, cell.y, 0.0, 0.0)
			var maximum := point_in_tile(bounds, dims, cell.x, cell.y, 1.0, 1.0)
			for x in range(minimum.x, maximum.x):
				for y in range(minimum.y, maximum.y):
					var color := rgb(image, x, y)
					if color == RAIL and has_lower_rail and y >= lower_rail_top:
						continue
					if color not in [DECK, PLANK, GRID]:
						expect(false, "Bridge exposes %s at %s." % [color, cell])
						return
			for direction: int in [-1, 1]:
				var neighbor := cell + (Vector2i(0, direction) if horizontal else Vector2i(direction, 0))
				if not Rect2i(Vector2i.ZERO, dims).has_point(neighbor):
					continue
				var across := 0.91 if direction < 0 else 0.08
				var target_uv := Vector2(.40, across) if horizontal else Vector2(across, .40)
				var test_point := point_in_tile(bounds, dims, neighbor.x, neighbor.y, target_uv.x, target_uv.y)
				var is_water: bool = preview.call("GetTerrainIcon", neighbor.x, neighbor.y) == "Water"
				if horizontal and direction > 0:
					var lower := point_in_tile(bounds, dims, cell.x, cell.y, .40, .9)
					expect((rgb(image, lower.x, lower.y) == RAIL) == is_water and rgb(image, test_point.x, test_point.y) != RAIL,
						"Lower bridge rail must be inside the tile at %s." % cell)
					continue
				expect((rgb(image, test_point.x, test_point.y) == RAIL) == is_water, "External bridge rail misaligned at %s." % cell)
			for fraction in [.25, .50, .75]:
				var depth: float = fraction if horizontal else .5
				var span: float = .5 if horizontal else fraction
				var plank := point_in_tile(bounds, dims, cell.x, cell.y, depth, span)
				var step := Vector2i.RIGHT if horizontal else Vector2i.DOWN
				expect([rgb(image, plank.x, plank.y), rgb(image, plank.x - step.x, plank.y - step.y),
					rgb(image, plank.x + step.x, plank.y + step.y)].has(PLANK), "Bridge plank spacing changed at %s." % cell)
			if cell + (Vector2i.RIGHT if horizontal else Vector2i.DOWN) in group:
				var joint := point_in_tile(bounds, dims, cell.x, cell.y, 1.0 if horizontal else .5, .5 if horizontal else 1.0)
				var step := Vector2i.RIGHT if horizontal else Vector2i.DOWN
				expect(rgb(image, joint.x, joint.y) == GRID and
					rgb(image, joint.x - step.x, joint.y - step.y) == DECK and
					rgb(image, joint.x + step.x, joint.y + step.y) == DECK, "Adjacent decks have more than one grid pixel at %s." % cell)
	var water := point_in_tile(bounds, dims, 6, 5, .5, .5)
	var land := point_in_tile(bounds, dims, 5, 6, .5, .5)
	expect(rgb(image, water.x, water.y) == WATER and rgb(image, land.x, land.y) == GRASS, "Bridge fixture omitted banks or water.")

func point_in_tile(bounds: Rect2, dims: Vector2i, x: int, y: int, u: float, v: float) -> Vector2i:
	var pitch := bounds.size / Vector2(dims)
	var corner := (bounds.position + Vector2(x, y) * pitch).round()
	var next := (bounds.position + Vector2(x + 1, y + 1) * pitch).round()
	# Pixel centers sample the fractional coordinates inside the snapped tile.
	return Vector2i((corner + (next - corner) * Vector2(u, v)).floor())

func transform_to_target(control: Control) -> Transform2D:
	var target := control.get_viewport()
	var transform := target.get_stretch_transform() * control.get_global_transform_with_canvas()
	if target is Window and target.is_embedded() and target.oversampling_override > 0.0:
		transform = transform.scaled(Vector2.ONE * target.oversampling_override)
	return transform

func rgb(image: Image, x: int, y: int) -> String:
	return image.get_pixel(x, y).to_html(false) if Rect2i(Vector2i.ZERO, image.get_size()).has_point(Vector2i(x, y)) else ""

func gameplay_image(board: Control) -> Image:
	var bounds := transform_to_target(board) * (board.call("GetRenderedGridBounds") as Rect2)
	return root.get_texture().get_image().get_region(Rect2i(Vector2i(bounds.position.ceil()), Vector2i(bounds.size.floor())))

func save_frame(name: String) -> void:
	if not output.is_empty():
		save_image(root.get_texture().get_image(), name)

func save_image(image: Image, name: String) -> void:
	if not output.is_empty():
		expect(image.save_png(output.path_join(name + ".png")) == OK, "Could not save " + name)

func save_crop(image: Image, bounds: Rect2, name: String) -> void:
	if not output.is_empty():
		var area := Rect2i(Vector2i(bounds.position.floor()), Vector2i(bounds.end.ceil() - bounds.position.floor()))
		expect(image.get_region(area.grow(2)).save_png(output.path_join(name + ".png")) == OK, "Could not save " + name)

func settle() -> void:
	await process_frame
	await process_frame
	await RenderingServer.frame_post_draw

func expect(condition: bool, message: String) -> void:
	if not condition:
		failed = true
		push_error(message)
