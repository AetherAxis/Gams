extends Area2D
## 地图热点：Area2D + 圆形 CollisionShape2D（触控半径 ≥48px 世界坐标）+ 悬停描边 + 名字标签。
## 由 scripts/river_map.gd 动态创建；行为绑定在 river_map.gd 的 HOTSPOT_ACTIONS 表里。

signal clicked(hotspot_id: String)
signal hover_changed(hotspot_id: String, hovered: bool)

const GOLD := Color(0.925, 0.812, 0.573, 1.0)
const GOLD_BRIGHT := Color(1.0, 0.92, 0.66, 1.0)
const PANEL_INK := Color(0.96, 0.93, 0.85, 1.0)

var hotspot_id := ""
var display_name := ""
var radius := 48.0
var ring_radius := 28.0
var active := true
var hovered := false
var _pulse := 0.0
var _label: Label
var _shape: CollisionShape2D
var _circle: CircleShape2D


func setup(id: String, title: String) -> void:
	hotspot_id = id
	display_name = title
	_shape = CollisionShape2D.new()
	_circle = CircleShape2D.new()
	_circle.radius = radius
	_shape.shape = _circle
	add_child(_shape)
	_label = Label.new()
	_label.text = title
	_label.horizontal_alignment = HORIZONTAL_ALIGNMENT_CENTER
	_label.vertical_alignment = VERTICAL_ALIGNMENT_CENTER
	_label.custom_minimum_size = Vector2(180, 0)
	_label.size = Vector2(180, 0)
	_label.position = Vector2(-90, -ring_radius - 30)
	_label.visible = false
	_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_label.add_theme_color_override("font_color", PANEL_INK)
	_label.add_theme_color_override("font_outline_color", Color(0.08, 0.07, 0.06, 0.95))
	_label.add_theme_constant_override("outline_size", 5)
	_label.add_theme_font_size_override("font_size", 16)
	add_child(_label)
	mouse_entered.connect(_on_mouse_entered)
	mouse_exited.connect(_on_mouse_exited)
	input_event.connect(_on_input_event)
	input_pickable = true
	set_process(true)
	_apply_state()


func set_metrics(p_radius: float, p_ring_radius: float, font_size: int) -> void:
	radius = p_radius
	ring_radius = p_ring_radius
	if _circle != null:
		_circle.radius = radius
	if _label != null:
		_label.add_theme_font_size_override("font_size", font_size)
		_label.size = Vector2(240, 0)
		_label.custom_minimum_size = Vector2(240, 0)
		_label.position = Vector2(-120, -ring_radius - font_size * 2.0 - 4.0)


func set_title(title: String) -> void:
	display_name = title
	if _label != null:
		_label.text = title


func set_active(value: bool) -> void:
	if active == value:
		_apply_state()
		return
	active = value
	if not active:
		hovered = false
		hover_changed.emit(hotspot_id, false)
	_apply_state()


func _apply_state() -> void:
	monitoring = active
	monitorable = active
	input_pickable = active
	modulate = Color(1, 1, 1, 1.0) if active else Color(1, 1, 1, 0.28)
	if _label != null:
		_label.visible = active and hovered
	queue_redraw()


func _process(delta: float) -> void:
	if not visible:
		return
	if active:
		_pulse += delta
		if hovered:
			queue_redraw()


func _draw() -> void:
	var alpha := 1.0 if active else 0.35
	var base := GOLD if not hovered else GOLD_BRIGHT
	if hovered:
		draw_circle(Vector2.ZERO, ring_radius + 8.0, Color(base.r, base.g, base.b, 0.16))
		draw_arc(Vector2.ZERO, ring_radius + 6.0, 0.0, TAU, 48, Color(base.r, base.g, base.b, 0.55), 5.0, true)
	draw_circle(Vector2.ZERO, ring_radius, Color(0.12, 0.10, 0.08, 0.30 * alpha))
	draw_circle(Vector2.ZERO, ring_radius, Color(base.r, base.g, base.b, (0.20 if active else 0.12) * (1.6 if hovered else 1.0)))
	draw_arc(Vector2.ZERO, ring_radius, 0.0, TAU, 40, Color(base.r, base.g, base.b, 0.95 * alpha), 2.5 if not hovered else 3.5, true)
	var dot_r := 5.0 if not hovered else 6.5
	draw_circle(Vector2.ZERO, dot_r, Color(base.r, base.g, base.b, 0.95 * alpha))


func _on_mouse_entered() -> void:
	if not active:
		return
	hovered = true
	if _label != null:
		_label.visible = true
	hover_changed.emit(hotspot_id, true)
	queue_redraw()


func _on_mouse_exited() -> void:
	if not hovered:
		return
	hovered = false
	if _label != null:
		_label.visible = false
	hover_changed.emit(hotspot_id, false)
	queue_redraw()


func _on_input_event(_viewport: Node, event: InputEvent, _shape_idx: int) -> void:
	if not active:
		return
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_LEFT and mb.pressed:
			clicked.emit(hotspot_id)
			get_viewport().set_input_as_handled()
