extends Node2D
## 河对岸地图（地图建模方案 §3.2）
## 唯一状态入口：只读 game.gd 的 get_paddy_status() / advance_river()，
## 不直接读写 region.gd，不新增存档字段；所有热点行为绑定在 HOTSPOT_ACTIONS。

signal close_requested

const HotspotScript := preload("res://scripts/river_hotspot.gd")
const FishScript := preload("res://scripts/river_fish.gd")

const ART_DIR := "res://assets/river"
const COW_PATCH_PATH := "res://assets/river/cow_shed_patch.webp"
const CROSSFADE_SECONDS := 0.8
const ZOOM_MIN := 1.0
const ZOOM_MAX := 2.5
const FISH_POOL := 16

## hotspot_id → 行为名（唯一绑定表，不散落）
const HOTSPOT_ACTIONS := {
	"paddy_field": "open_paddy_panel",
	"fish_school": "inspect_fish",
	"cow_shed": "inspect_cow",
	"granary": "inspect_granary",
	"river": "advance_river",
	"spring": "spring_tooltip",
	"dry_field": "inspect_dry_field",
}

## §4 概念图 → 阶段映射表：river_stage 0–5 → 整图编号（9 张图多对一复用）
const STAGE_BACKDROP := {
	0: 1,   # 01 荒地全景
	1: 2,   # 02 隐秘小坑田
	2: 3,   # 03 改造后秘密基地
	3: 3,   # 03 + 牛棚贴片
	4: 6,   # 06 秋收排水收稻
	5: 7,   # 07 越冬冰下藏鱼（春季年计 tick 后切 09）
}
const SPRING_BACKDROP := 9

## 热点表（§5）：位置按背景归一化 (u,v)，不同整图各自一套坐标
const HOTSPOT_DEFS := [
	{
		"id": "river", "title": "河对岸", "stages": [0, 1, 2, 3, 4, 5],
		"pos": {
			"01": Vector2(0.43, 0.50), "02": Vector2(0.27, 0.56),
			"03": Vector2(0.72, 0.51), "06": Vector2(0.50, 0.56),
			"07": Vector2(0.50, 0.56), "09": Vector2(0.50, 0.56),
		},
	},
	{
		"id": "paddy_field", "title": "灵田", "stages": [1, 2, 3, 4, 5],
		"pos": {
			"02": Vector2(0.42, 0.72), "03": Vector2(0.38, 0.62),
			"06": Vector2(0.45, 0.68), "07": Vector2(0.30, 0.70),
			"09": Vector2(0.38, 0.70),
		},
	},
	{
		"id": "fish_school", "title": "宝鱼潭", "stages": [2, 3, 4, 5],
		"pos": {
			"03": Vector2(0.46, 0.49), "06": Vector2(0.47, 0.46),
			"07": Vector2(0.47, 0.47), "09": Vector2(0.46, 0.46),
		},
	},
	{
		"id": "spring", "title": "泉眼", "stages": [1, 2, 3, 4, 5],
		"pos": {
			"02": Vector2(0.51, 0.38), "03": Vector2(0.39, 0.42),
			"06": Vector2(0.56, 0.40), "07": Vector2(0.56, 0.42),
			"09": Vector2(0.55, 0.41),
		},
	},
	{
		"id": "granary", "title": "粮仓", "stages": [2, 3, 4, 5],
		"pos": {
			"03": Vector2(0.29, 0.36), "06": Vector2(0.21, 0.46),
			"07": Vector2(0.21, 0.50), "09": Vector2(0.21, 0.50),
		},
	},
	{
		"id": "cow_shed", "title": "灵牛棚", "stages": [3, 4, 5],
		"pos": {
			"03": Vector2(0.23, 0.25), "06": Vector2(0.62, 0.17),
			"07": Vector2(0.62, 0.16), "09": Vector2(0.63, 0.17),
		},
	},
	{
		"id": "dry_field", "title": "冬翻旱地", "stages": [5],
		"pos": {
			"07": Vector2(0.70, 0.62), "09": Vector2(0.75, 0.34),
		},
	},
]

## 稻穗金变 / 谷堆高亮区域（归一化 Rect2：x=u0, y=v0, w, h）
const RICE_REGIONS := {
	"03": Rect2(0.27, 0.50, 0.29, 0.20),
	"06": Rect2(0.15, 0.50, 0.70, 0.36),
}

## 宝鱼群游弋水域（归一化椭圆）
const FISH_ZONES := {
	"03": {"c": Vector2(0.42, 0.47), "rx": 0.065, "ry": 0.045},
	"06": {"c": Vector2(0.51, 0.46), "rx": 0.075, "ry": 0.045},
	"07": {"c": Vector2(0.51, 0.45), "rx": 0.065, "ry": 0.040},
	"09": {"c": Vector2(0.50, 0.46), "rx": 0.070, "ry": 0.040},
}

## 07 图越冬冰面遮罩（归一化多边形，覆盖聚灵潭水面）
const ICE_POLY := [
	Vector2(0.42, 0.45), Vector2(0.44, 0.41), Vector2(0.50, 0.39),
	Vector2(0.57, 0.40), Vector2(0.61, 0.43), Vector2(0.60, 0.47),
	Vector2(0.55, 0.49), Vector2(0.48, 0.50), Vector2(0.44, 0.48),
]

## 08 图裁切退级方案：09 图旱田区域（红灵药田）叠加半透明深褐色 + 裂纹
const DRY_FIELD_POLY := [
	Vector2(0.64, 0.30), Vector2(0.72, 0.24), Vector2(0.84, 0.26),
	Vector2(0.87, 0.35), Vector2(0.83, 0.41), Vector2(0.72, 0.40),
	Vector2(0.65, 0.37),
]
const DRY_FIELD_CRACKS := [
	[Vector2(0.68, 0.31), Vector2(0.72, 0.34), Vector2(0.70, 0.38)],
	[Vector2(0.76, 0.27), Vector2(0.78, 0.32), Vector2(0.83, 0.34)],
	[Vector2(0.74, 0.35), Vector2(0.78, 0.37), Vector2(0.82, 0.39)],
]

@onready var matte: ColorRect = $Matte
@onready var backdrop_prev: Sprite2D = $BackdropPrev
@onready var stage_backdrop: Sprite2D = $StageBackdrop
@onready var patch_layer: Node2D = $PatchLayer
@onready var fish_group: Node2D = $PatchLayer/FishGroup
@onready var rice_highlight: ColorRect = $PatchLayer/RiceHighlight
@onready var cow_shed: Sprite2D = $PatchLayer/CowShed
@onready var dry_field_overlay: Node2D = $PatchLayer/DryFieldOverlay
@onready var ice_overlay: Polygon2D = $PatchLayer/IceOverlay
@onready var spring_particles: CPUParticles2D = $PatchLayer/SpringParticles
@onready var hotspots_root: Node2D = $Hotspots
@onready var camera: Camera2D = $Camera2D
@onready var ui_layer: CanvasLayer = $UI
@onready var stage_label: Label = $UI/StageLabel
@onready var tip_label: Label = $UI/TipLabel
@onready var back_button: Button = $UI/BackButton
@onready var info_panel: PanelContainer = $UI/InfoPanel
@onready var info_title: Label = $UI/InfoPanel/InfoMargin/InfoVBox/InfoTitle
@onready var info_text: Label = $UI/InfoPanel/InfoMargin/InfoVBox/InfoText
@onready var info_close_btn: Button = $UI/InfoPanel/InfoMargin/InfoVBox/InfoCloseButton

var game: Node = null
var _state: Dictionary = {}
var _hotspots: Dictionary = {}
var _fish: Array = []
var _current_tex_num := -1
var _tex_size := Vector2(1280, 720)
var _disp_size := Vector2(1280, 720)
var _active_key := ""
var _cow_tex: Texture2D = null
var _zoom := 1.0
var _pan := Vector2.ZERO
var _dragging := false
var _drag_last := Vector2.ZERO
var _poll_accum := 0.0
var _panel_hotspot := ""
var _stage_tween: Tween = null
var _ice_tween: Tween = null
var _dry_tween: Tween = null
var _rice_target_alpha := 0.0
var _spring_pulse_timer := 0.0
var _winter_year_mark := -1
var _spring_started := false


func _ready() -> void:
	visible = false
	ui_layer.visible = false
	camera.enabled = false
	set_process(false)
	set_process_unhandled_input(false)
	rice_highlight.material = _make_multiply_material()
	rice_highlight.mouse_filter = Control.MOUSE_FILTER_IGNORE
	rice_highlight.color = Color(1.0, 0.82, 0.35, 0.0)
	back_button.pressed.connect(_on_back_pressed)
	info_close_btn.pressed.connect(_close_info)
	var pill := StyleBoxFlat.new()
	pill.bg_color = Color(0.055, 0.066, 0.082, 0.97)
	pill.border_color = Color(0.627, 0.537, 0.337, 0.85)
	pill.set_border_width_all(1)
	pill.set_corner_radius_all(8)
	pill.content_margin_left = 14
	pill.content_margin_right = 14
	pill.content_margin_top = 6
	pill.content_margin_bottom = 6
	stage_label.add_theme_stylebox_override("normal", pill)
	if ResourceLoader.exists(COW_PATCH_PATH):
		_cow_tex = load(COW_PATCH_PATH)
		cow_shed.texture = _cow_tex
	_build_fish()
	_setup_particles()
	_build_hotspots()
	get_viewport().size_changed.connect(_on_viewport_resized)


func bind_game(g: Node) -> void:
	game = g


func is_open() -> bool:
	return visible


func open_map() -> void:
	if game == null:
		game = get_parent() if get_parent() != null and get_parent().has_method("get_paddy_status") else null
	if game == null:
		return
	visible = true
	ui_layer.visible = true
	camera.enabled = true
	set_process(true)
	set_process_unhandled_input(true)
	_zoom = ZOOM_MIN
	_pan = Vector2.ZERO
	_current_tex_num = -1
	_winter_year_mark = -1
	_spring_started = false
	_poll_accum = 0.0
	_close_info()
	_backdrop_prev_cleanup()
	_refresh_from_game(true)
	_update_camera()


func close_map() -> void:
	if not visible:
		return
	visible = false
	ui_layer.visible = false
	camera.enabled = false
	set_process(false)
	set_process_unhandled_input(false)
	_dragging = false
	_close_info()
	_backdrop_prev_cleanup()


func refresh_from_game() -> void:
	if game == null or not visible:
		return
	_refresh_from_game(false)


func _refresh_from_game(force: bool) -> void:
	if game == null:
		return
	var st: Dictionary = {}
	if game.has_method("get_paddy_status"):
		st = game.get_paddy_status()
	else:
		return
	if (st.has("alive") and not bool(st.get("alive", true))) \
			or (st.has("ascended") and bool(st.get("ascended", false))):
		close_requested.emit()
		return
	_state = st
	var stage := int(st.get("stage", 0))
	var year_tick := int(st.get("year_tick", 0))
	if stage == 5:
		if _winter_year_mark < 0:
			_winter_year_mark = year_tick
		elif not _spring_started and year_tick > _winter_year_mark:
			# §4 过渡规则：07→09 发生在 stage 5 内部，由游戏年计 tick 进春驱动
			_spring_started = true
	else:
		_winter_year_mark = -1
		_spring_started = false
	var backdrop_num := _backdrop_num_for(stage)
	if backdrop_num != _current_tex_num:
		_switch_backdrop(backdrop_num, force or _current_tex_num < 0)
	_update_stage_ui(stage)
	_update_patches(stage)
	_update_hotspots(stage)
	if _panel_hotspot != "":
		_refresh_panel_text()


func _backdrop_num_for(stage: int) -> int:
	if stage == 5:
		return SPRING_BACKDROP if _spring_started else int(STAGE_BACKDROP[5])
	return int(STAGE_BACKDROP.get(stage, 1))


func _key_for_num(num: int) -> String:
	return "%02d" % num


func _switch_backdrop(num: int, instant: bool) -> void:
	var path := "%s/river_%02d_full.webp" % [ART_DIR, num]
	var tex: Texture2D = null
	if ResourceLoader.exists(path):
		tex = load(path)
	if tex == null:
		push_warning("[river_map] 缺少地图资源: %s" % path)
		return
	if _stage_tween != null and _stage_tween.is_valid():
		_stage_tween.kill()
		_stage_tween = null
	_backdrop_prev_cleanup()
	if instant or stage_backdrop.texture == null:
		stage_backdrop.texture = tex
		stage_backdrop.modulate.a = 1.0
		backdrop_prev.visible = false
	else:
		# 交叉溶解：前张 1→0，后张 0→1，0.8s
		backdrop_prev.texture = stage_backdrop.texture
		backdrop_prev.modulate.a = 1.0
		backdrop_prev.visible = true
		stage_backdrop.texture = tex
		stage_backdrop.modulate.a = 0.0
		_stage_tween = create_tween()
		_stage_tween.set_parallel(true)
		_stage_tween.tween_property(stage_backdrop, "modulate:a", 1.0, CROSSFADE_SECONDS)
		_stage_tween.tween_property(backdrop_prev, "modulate:a", 0.0, CROSSFADE_SECONDS)
		_stage_tween.chain().tween_callback(_on_crossfade_done)
	_current_tex_num = num
	_active_key = _key_for_num(num)
	_tex_size = tex.get_size()
	_apply_layout()


func _on_crossfade_done() -> void:
	backdrop_prev.visible = false
	stage_backdrop.modulate.a = 1.0


func _backdrop_prev_cleanup() -> void:
	if _stage_tween != null and _stage_tween.is_valid():
		_stage_tween.kill()
	_stage_tween = null
	backdrop_prev.visible = false
	stage_backdrop.modulate.a = 1.0


func _on_viewport_resized() -> void:
	if not visible:
		return
	_apply_layout()


func _apply_layout() -> void:
	_apply_layout_for_size(get_viewport().get_visible_rect().size)


## 按给定视口尺寸排版（供窗口缩放与自检直接验证 1280×720 / 2560×1440）
func _apply_layout_for_size(vp: Vector2) -> void:
	if vp.x <= 0.0 or vp.y <= 0.0:
		vp = Vector2(1280, 720)
	var base_scale := 1.0
	if _tex_size.x > 0.0 and _tex_size.y > 0.0:
		base_scale = minf(vp.x / _tex_size.x, vp.y / _tex_size.y)
	_disp_size = _tex_size * base_scale
	var sc := Vector2(base_scale, base_scale)
	stage_backdrop.position = Vector2.ZERO
	backdrop_prev.position = Vector2.ZERO
	stage_backdrop.scale = sc
	backdrop_prev.scale = sc
	var ui_k := maxf(1.0, _disp_size.y / 720.0)
	_layout_patches(ui_k)
	_layout_hotspots(ui_k)
	_layout_ui(ui_k)
	_clamp_camera()
	_update_camera()


func _norm_to_world(p: Vector2) -> Vector2:
	return Vector2((p.x - 0.5) * _disp_size.x, (p.y - 0.5) * _disp_size.y)


func _layout_ui(k: float) -> void:
	if stage_label == null:
		return
	stage_label.add_theme_font_size_override("font_size", roundi(26.0 * k))
	tip_label.add_theme_font_size_override("font_size", roundi(16.0 * k))
	back_button.add_theme_font_size_override("font_size", roundi(20.0 * k))
	info_title.add_theme_font_size_override("font_size", roundi(22.0 * k))
	info_text.add_theme_font_size_override("font_size", roundi(17.0 * k))
	info_close_btn.add_theme_font_size_override("font_size", roundi(18.0 * k))
	stage_label.position = Vector2(24.0 * k, 18.0 * k)
	_fit_stage_label()
	tip_label.offset_left = -520.0 * k
	tip_label.offset_right = 520.0 * k
	tip_label.offset_top = -78.0 * k
	tip_label.offset_bottom = -18.0 * k
	back_button.offset_left = -196.0 * k
	back_button.offset_right = -24.0 * k
	back_button.offset_top = 18.0 * k
	back_button.offset_bottom = 66.0 * k
	info_panel.offset_left = -430.0 * k
	info_panel.offset_top = -380.0 * k
	info_panel.offset_right = -24.0 * k
	info_panel.offset_bottom = -24.0 * k


func _layout_patches(k: float) -> void:
	var key := _active_key
	# 宝鱼群
	var zone = FISH_ZONES.get(key, null)
	if zone != null:
		var c: Vector2 = zone["c"]
		var rx: float = float(zone["rx"])
		var ry: float = float(zone["ry"])
		var base_scale := 1.0 if _disp_size.x > _disp_size.y else 0.82
		for i in _fish.size():
			var f = _fish[i]
			var h1 := _frac(sin(float(i + 1) * 12.9898) * 43758.5453)
			var h2 := _frac(sin(float(i + 1) * 78.233) * 19341.123)
			var np := c + Vector2((h1 * 2.0 - 1.0) * rx, (h2 * 2.0 - 1.0) * ry)
			f.base_pos = _norm_to_world(np)
			f.position = f.base_pos
			f.scale_f = base_scale * k
	# 稻穗高亮
	var reg = RICE_REGIONS.get(key, null)
	if reg != null:
		var r: Rect2 = reg
		rice_highlight.position = _norm_to_world(r.position)
		rice_highlight.size = Vector2(r.size.x * _disp_size.x, r.size.y * _disp_size.y)
	# 牛棚贴片（03 图叠加 05 裁切）
	if key == "03" and _cow_tex != null:
		var target_w := 0.19 * _disp_size.x
		var cs := target_w / float(_cow_tex.get_width())
		cow_shed.scale = Vector2(cs, cs)
		cow_shed.position = _norm_to_world(Vector2(0.23, 0.25))
	# 冰面遮罩（07 图）
	if key == "07":
		var ice_pts := PackedVector2Array()
		for p in ICE_POLY:
			ice_pts.append(_norm_to_world(p))
		ice_overlay.polygon = ice_pts
	# 旱田补丁（09 图；08 裁切退级为色块+裂纹）
	if key == "09":
		var poly := PackedVector2Array()
		for p in DRY_FIELD_POLY:
			poly.append(_norm_to_world(p))
		var cracks: Array = []
		for line in DRY_FIELD_CRACKS:
			var pl := PackedVector2Array()
			for p in line:
				pl.append(_norm_to_world(p))
			cracks.append(pl)
		dry_field_overlay.set_shape(poly, cracks, Color(0.32, 0.18, 0.10, 0.24), Color(0.16, 0.09, 0.04, 0.55))
	# 泉眼粒子位置
	var spring_pos = _spring_pos_for(key)
	if spring_pos != null:
		spring_particles.position = _norm_to_world(spring_pos)
		spring_particles.emission_sphere_radius = 16.0 * k
		spring_particles.initial_velocity_min = 8.0 * k
		spring_particles.initial_velocity_max = 26.0 * k
		spring_particles.scale_amount_min = 0.22 * k
		spring_particles.scale_amount_max = 0.55 * k


func _layout_hotspots(k: float) -> void:
	var key := _active_key
	var radius := 48.0 * k
	var ring_r := 28.0 * k
	var font_sz := roundi(16.0 * k)
	for def in HOTSPOT_DEFS:
		var id: String = def["id"]
		var h = _hotspots.get(id, null)
		if h == null:
			continue
		h.set_metrics(radius, ring_r, font_sz)
		var pos_map: Dictionary = def["pos"]
		if pos_map.has(key):
			h.position = _norm_to_world(pos_map[key])
			h.visible = true
		else:
			h.visible = false


func _spring_pos_for(key: String) -> Variant:
	for def in HOTSPOT_DEFS:
		if def["id"] == "spring":
			var pos_map: Dictionary = def["pos"]
			if pos_map.has(key):
				return pos_map[key]
	return null


func _build_fish() -> void:
	for i in FISH_POOL:
		var f = FishScript.new()
		f.phase = float(i) * 0.83
		f.visible = false
		f.active = false
		fish_group.add_child(f)
		_fish.append(f)


func _setup_particles() -> void:
	spring_particles.amount = 24
	spring_particles.lifetime = 1.8
	spring_particles.one_shot = false
	spring_particles.explosiveness = 0.15
	spring_particles.randomness = 0.65
	spring_particles.emission_shape = CPUParticles2D.EMISSION_SHAPE_SPHERE
	spring_particles.emission_sphere_radius = 16.0
	spring_particles.direction = Vector2(0, -1)
	spring_particles.spread = 38.0
	spring_particles.gravity = Vector2(0, -18)
	spring_particles.initial_velocity_min = 8.0
	spring_particles.initial_velocity_max = 26.0
	spring_particles.scale_amount_min = 0.22
	spring_particles.scale_amount_max = 0.55
	spring_particles.color = Color(0.70, 0.96, 1.0, 0.72)
	var grad := Gradient.new()
	grad.set_color(0, Color(1, 1, 1, 1))
	grad.set_color(1, Color(1, 1, 1, 0))
	var tex := GradientTexture2D.new()
	tex.gradient = grad
	tex.width = 16
	tex.height = 16
	tex.fill = GradientTexture2D.FILL_RADIAL
	tex.fill_from = Vector2(0.5, 0.5)
	tex.fill_to = Vector2(0.5, 0.0)
	spring_particles.texture = tex
	spring_particles.emitting = false


func _build_hotspots() -> void:
	for def in HOTSPOT_DEFS:
		var id: String = def["id"]
		var h = HotspotScript.new()
		h.setup(id, str(def["title"]))
		h.clicked.connect(_on_hotspot_clicked)
		h.hover_changed.connect(_on_hotspot_hover)
		hotspots_root.add_child(h)
		_hotspots[id] = h


func _make_multiply_material() -> CanvasItemMaterial:
	var mat := CanvasItemMaterial.new()
	mat.blend_mode = CanvasItemMaterial.BLEND_MODE_MUL
	return mat


func _fit_stage_label() -> void:
	stage_label.reset_size()
	var k := maxf(1.0, _disp_size.y / 720.0)
	stage_label.size = Vector2(maxf(stage_label.size.x, 470.0 * k), stage_label.size.y)


func _update_stage_ui(stage: int) -> void:
	stage_label.text = _stage_title(stage)
	_fit_stage_label()
	if tip_label != null and (not _hovering_any()):
		tip_label.text = _default_tip()


func _stage_title(stage: int) -> String:
	match stage:
		0:
			return "第一回 · 分地 — 河对岸荒地"
		1:
			if float(_state.get("river_timer", 0.0)) > 0.0:
				return "第二回 · 开荒见泉 — 开荒中 %d 息" % ceili(float(_state.get("river_timer", 0.0)))
			return "第二回 · 开荒见泉 — 隐秘小坑田"
		2:
			return "第四回 · 鱼稻共生 — 秘密基地"
		3:
			return "第五回 · 灵牛入棚 — 扩建灵牛棚"
		4:
			return "第六回 · 秋收 — 排水收稻"
		5:
			if _spring_started:
				return "第九回 · 开春 — 水旱双轨"
			return "第七·八回 · 越冬冬翻 — 冰下藏鱼"
	return "河对岸"


func _update_patches(stage: int) -> void:
	var key := _active_key
	# 宝鱼群：stage 2 起显示；条数随鱼口 8→16 只（呼应潭容 16 尾）
	var zone_ok := FISH_ZONES.has(key)
	var fish_visible := stage >= 2 and zone_ok
	var fish_n := int(_state.get("fish_n", 0))
	var has_fish := bool(_state.get("has_fish", false))
	var shown := 8
	if has_fish:
		shown = clampi(8 + int(round(float(maxi(0, fish_n - 1)) * 8.0 / 15.0)), 8, FISH_POOL)
	elif fish_n > 0:
		shown = clampi(8 + fish_n, 8, FISH_POOL)
	for i in _fish.size():
		var vis: bool = fish_visible and i < shown
		_fish[i].visible = vis
		_fish[i].active = vis
	# 稻穗金变 / 谷堆高亮（stage 2–4）
	var reg = RICE_REGIONS.get(key, null)
	if reg != null and stage >= 2 and stage <= 4:
		rice_highlight.visible = true
		var season_t := float(_state.get("season_t", 0.0))
		if key == "03":
			_rice_target_alpha = 0.07 + 0.13 * season_t
		else:
			_rice_target_alpha = 0.12 + 0.10 * season_t
	else:
		rice_highlight.visible = false
		_rice_target_alpha = 0.0
		rice_highlight.color = Color(1.0, 0.82, 0.35, 0.0)
	# 牛棚贴片：stage 3 在 03 图上叠加 05 裁切（04–05 图自带牛棚）
	var cow_vis := stage >= 3 and key == "03" and _cow_tex != null
	cow_shed.visible = cow_vis
	# 冰面遮罩：stage 5 越冬图显示，转春淡出
	if stage == 5 and key == "07":
		if _ice_tween != null and _ice_tween.is_valid():
			_ice_tween.kill()
		_ice_tween = null
		ice_overlay.visible = true
		ice_overlay.modulate.a = 1.0
	elif ice_overlay.visible:
		if _ice_tween != null and _ice_tween.is_valid():
			_ice_tween.kill()
		_ice_tween = create_tween()
		_ice_tween.tween_property(ice_overlay, "modulate:a", 0.0, 0.6)
		_ice_tween.tween_callback(func() -> void: ice_overlay.visible = false)
	# 旱田补丁：stage 5 开春 09 图
	var dry_vis := stage == 5 and key == "09"
	if dry_vis:
		if not dry_field_overlay.visible:
			dry_field_overlay.visible = true
			dry_field_overlay.modulate.a = 0.0
			if _dry_tween != null and _dry_tween.is_valid():
				_dry_tween.kill()
			_dry_tween = create_tween()
			_dry_tween.tween_property(dry_field_overlay, "modulate:a", 1.0, 0.8)
	else:
		dry_field_overlay.visible = false
	# 泉眼粒子：stage >= 1 且当前背景有泉眼位置
	var spring_pos = _spring_pos_for(key)
	var particles_on := stage >= 1 and spring_pos != null
	spring_particles.emitting = particles_on
	if particles_on:
		spring_particles.color = Color(0.70, 0.96, 1.0, 0.72 if _spring_pulse_timer <= 0.0 else 1.0)
	else:
		_spring_pulse_timer = 0.0


func _update_hotspots(stage: int) -> void:
	var key := _active_key
	for def in HOTSPOT_DEFS:
		var id: String = def["id"]
		var h = _hotspots.get(id, null)
		if h == null:
			continue
		var stages: Array = def["stages"]
		var pos_map: Dictionary = def["pos"]
		var act: bool = (stage in stages) and pos_map.has(key)
		h.set_active(act)
		if id == "river":
			var bt := str(_state.get("btn_text", ""))
			h.set_title(bt if bt.begins_with("河对岸") else "河对岸 · %s" % bt)
		else:
			h.set_title(str(def["title"]))


func _process(delta: float) -> void:
	if not visible or game == null:
		return
	_poll_accum += delta
	if _poll_accum >= 0.15:
		_poll_accum = 0.0
		_refresh_from_game(false)
	# 稻穗金色随季节插值平滑过渡
	if rice_highlight.visible:
		var c := rice_highlight.color
		var na := move_toward(c.a, _rice_target_alpha, delta * 0.6)
		rice_highlight.color = Color(1.0, 0.82, 0.35, na)
	if _spring_pulse_timer > 0.0:
		_spring_pulse_timer = maxf(_spring_pulse_timer - delta, 0.0)
		if _spring_pulse_timer == 0.0:
			spring_particles.color = Color(0.70, 0.96, 1.0, 0.72)


# ================== 热点交互 ==================

func _on_hotspot_clicked(hotspot_id: String) -> void:
	match str(HOTSPOT_ACTIONS.get(hotspot_id, "")):
		"advance_river":
			_act_advance_river()
		"open_paddy_panel":
			_open_panel_for("paddy_field", "灵稻 · 坑田")
		"inspect_fish":
			_open_panel_for("fish_school", "宝鱼潭")
		"inspect_cow":
			_open_panel_for("cow_shed", "灵牛棚")
		"inspect_granary":
			_open_panel_for("granary", "粮仓")
		"spring_tooltip":
			_act_spring()
		"inspect_dry_field":
			_open_panel_for("dry_field", "冬翻旱地")


func _act_advance_river() -> void:
	if game == null:
		return
	if game.has_method("advance_river"):
		game.advance_river()
	_refresh_from_game(false)
	if tip_label != null and not _hovering_any():
		tip_label.text = _default_tip()


func _act_spring() -> void:
	_spring_pulse_timer = 1.2
	if spring_particles.emitting:
		spring_particles.color = Color(0.86, 1.0, 1.0, 1.0)
		spring_particles.restart()
	tip_label.text = _tooltip_for("spring", _state)


func _on_hotspot_hover(hotspot_id: String, hovered: bool) -> void:
	if not visible:
		return
	if hovered:
		tip_label.text = _tooltip_for(hotspot_id, _state)
	else:
		if not _hovering_any():
			tip_label.text = _default_tip()


func _hovering_any() -> bool:
	for id in _hotspots:
		if _hotspots[id].hovered:
			return true
	return false


func _hotspot_at_screen(screen_pos: Vector2) -> Variant:
	var world_pos: Vector2 = get_viewport().get_canvas_transform().affine_inverse() * screen_pos
	for id in _hotspots:
		var h = _hotspots[id]
		if h == null or not h.visible or not h.active:
			continue
		if world_pos.distance_to(h.global_position) <= h.radius:
			return h
	return null


func _tooltip_for(hotspot_id: String, st: Dictionary) -> String:
	match hotspot_id:
		"river":
			var river_bt := str(st.get("btn_text", ""))
			if river_bt.begins_with("河对岸"):
				return "%s（点击推进回目）" % river_bt
			return "河对岸 · %s（点击推进回目）" % river_bt
		"paddy_field":
			return "灵田 · 点击查看灵稻存量 / 品阶 / 粮仓"
		"fish_school":
			return "宝鱼潭 · 点击查看宝鱼群 / 繁殖进度"
		"cow_shed":
			return "灵牛棚 · 点击查看灵牛产出"
		"granary":
			return "粮仓 · 点击查看灵稻仓 / 宝鱼仓"
		"spring":
			return "泉眼涌灵 %s 灵气/息" % _fmt(float(st.get("spring_rate", 20.0)))
		"dry_field":
			return "冬翻旱地 · 机制待实装"
	return ""


func _default_tip() -> String:
	if _state.is_empty():
		return ""
	return "【%s】点击河面热点推进回目 · 拖拽平移 / 滚轮缩放（1.0–2.5×）" % str(_state.get("btn_text", ""))


func _open_panel_for(hotspot_id: String, title: String) -> void:
	_panel_hotspot = hotspot_id
	info_title.text = title
	info_text.text = _panel_text_for(hotspot_id, _state)
	info_panel.visible = true


func _close_info() -> void:
	_panel_hotspot = ""
	if info_panel != null:
		info_panel.visible = false


func _refresh_panel_text() -> void:
	if _panel_hotspot == "":
		return
	info_text.text = _panel_text_for(_panel_hotspot, _state)


func _panel_text_for(hotspot_id: String, st: Dictionary) -> String:
	var spring_rate := _fmt(float(st.get("spring_rate", 20.0)))
	match hotspot_id:
		"paddy_field":
			if not bool(st.get("paddy_active", false)):
				return "尚未引水成田——第三回「引水成田」后坑田才真正立账。\n泉眼涌灵：%s 灵气/息（待引水入田）" % spring_rate
			var caps: Array = st.get("rice_caps", [800.0, 1600.0, 2400.0])
			return "灵稻存量：含灵气 %s（%s）\n灵稻仓：含灵气 %s（每束含灵气 100）\n收割累计：含灵气 %s\n泉眼涌灵：%s 灵气/息\n稻株上限（两剂品阶轨·随品阶）：下品 %s / 中品 %s / 上品 %s\n灵鱼肥一剂（鱼粪在田）升中品；灵牛肥一剂（牛在栏）升上品\n\n坑田状态行：\n%s" % [
				_fmt(float(st.get("rice_qi", 0.0))), str(st.get("grade", "低品")),
				_fmt(float(st.get("store_rice", 0.0))),
				_fmt(float(st.get("harvest_total", 0.0))),
				spring_rate,
				_fmt(float(caps[0])), _fmt(float(caps[1])), _fmt(float(caps[2])),
				str(st.get("status_text", "")),
			]
		"fish_school":
			if not bool(st.get("has_fish", false)):
				return "潭中尚无宝鱼——第四回「赶集·带籽宝鱼」后入潭。\n\n鱼群含灵气：%s（%s 尾）\n宝鱼仓：含灵气 %s" % [
					_fmt(float(st.get("fish_qi", 0.0))), str(int(st.get("fish_n", 0))),
					_fmt(float(st.get("store_fish", 0.0))),
				]
			var fcaps: Array = st.get("fish_caps", [400.0, 800.0, 1200.0])
			return "宝鱼群：%s\n鱼群含灵气：%s（%s 尾）\n鱼群品阶：%s（随灵稻同品阶——上限 %s；中品饱和不食则钳吃穗，升上品后放开）\n宝鱼仓：含灵气 %s（每份含灵气 100）\n留种鱼苗：含灵气 %s\n繁殖：季末鱼群含灵气 ≥ %s 则条数翻倍（潭容 %d 尾）\n季末吃穗：%s%%（稻→鱼，灵气不灭）" % [
				str(st.get("fish_text", "")),
				_fmt(float(st.get("fish_qi", 0.0))), str(int(st.get("fish_n", 0))),
				str(st.get("grade", "中品")), _fmt(float(fcaps[int(st.get("grade_idx", 1))])),
				_fmt(float(st.get("store_fish", 0.0))),
				_fmt(float(st.get("fish_seed", 40.0))),
				_fmt(float(st.get("fish_breed_min", 200.0))),
				int(st.get("fish_pop_cap", 16)),
				str(roundi(float(st.get("fish_bite", 0.3)) * 100.0)),
			]
		"cow_shed":
			if not bool(st.get("cow", false)):
				return "灵牛尚未入栏——「上山寻灵牛」后入栏。\n灵牛吐纳：%s 灵气/息（经牛转灵粪，改土旱地）\n旱地改土：%s" % [
					_fmt(float(st.get("cow_rate", 2.0))),
					_fmt(float(st.get("dry_qi", 0.0))),
				]
			return "灵牛在栏：是\n灵牛产出：%s 灵气/息（经牛转灵粪，改土旱地）\n旱地改土：%s\n灵牛肥一剂（牛在栏即一剂）：坑田灵稻升上品——稻株上限 2400、鱼群随升 1200\n\n旱地种什么：机制待实装（故事稿留白）" % [
				_fmt(float(st.get("cow_rate", 2.0))),
				_fmt(float(st.get("dry_qi", 0.0))),
			]
		"granary":
			return "灵稻仓：含灵气 %s（每束含灵气 100）\n宝鱼仓：含灵气 %s（每份含灵气 100）\n合计含灵气：%s\n\n可在青禾村坊市按含灵气平价发卖，或取回炼化。\n（与坑田状态行同源）" % [
				_fmt(float(st.get("store_rice", 0.0))),
				_fmt(float(st.get("store_fish", 0.0))),
				_fmt(float(st.get("granary_total", 0.0))),
			]
		"dry_field":
			return "机制待实装。\n\n故事稿第七~九段已写定（越冬、冬翻旱地、开春水旱双轨），\n游戏侧旱地作物机制尚未实装——此处仅作视觉占位，\n点击不产生任何账号变化。"
	return ""


# ================== UI / 相机交互 ==================

func _on_back_pressed() -> void:
	close_requested.emit()
	if game == null:
		close_map()


func _unhandled_input(event: InputEvent) -> void:
	if not visible:
		return
	if event.is_action_pressed("ui_cancel"):
		close_requested.emit()
		if game == null:
			close_map()
		get_viewport().set_input_as_handled()
		return
	if event is InputEventMouseButton:
		var mb := event as InputEventMouseButton
		if mb.button_index == MOUSE_BUTTON_WHEEL_UP and mb.pressed:
			_zoom_at(mb.position, 1.12)
			get_viewport().set_input_as_handled()
		elif mb.button_index == MOUSE_BUTTON_WHEEL_DOWN and mb.pressed:
			_zoom_at(mb.position, 1.0 / 1.12)
			get_viewport().set_input_as_handled()
		elif mb.button_index == MOUSE_BUTTON_LEFT or mb.button_index == MOUSE_BUTTON_MIDDLE:
			# 落在热点上的左键交给 Area2D input_event，不在拖动处理里提前吞掉点击
			if mb.button_index == MOUSE_BUTTON_LEFT and _hotspot_at_screen(mb.position) != null:
				return
			_dragging = mb.pressed
			_drag_last = mb.position
			if mb.pressed:
				get_viewport().set_input_as_handled()
	elif event is InputEventMouseMotion and _dragging:
		var mm := event as InputEventMouseMotion
		_pan -= (mm.position - _drag_last) / _zoom
		_drag_last = mm.position
		_clamp_camera()
		_update_camera()
		get_viewport().set_input_as_handled()


func _zoom_at(screen_pos: Vector2, factor: float) -> void:
	var vp := get_viewport().get_visible_rect().size
	var center := vp * 0.5
	var old_zoom := _zoom
	_zoom = clampf(_zoom * factor, ZOOM_MIN, ZOOM_MAX)
	if is_equal_approx(old_zoom, _zoom):
		return
	# 保持鼠标指向的世界点不动
	_pan += (screen_pos - center) * (1.0 / old_zoom - 1.0 / _zoom)
	_clamp_camera()
	_update_camera()


func _clamp_camera() -> void:
	var vp := get_viewport().get_visible_rect().size
	var half := vp / (2.0 * _zoom)
	var max_x := maxf(0.0, _disp_size.x * 0.5 - half.x)
	var max_y := maxf(0.0, _disp_size.y * 0.5 - half.y)
	_pan.x = clampf(_pan.x, -max_x, max_x)
	_pan.y = clampf(_pan.y, -max_y, max_y)


func _update_camera() -> void:
	if camera == null:
		return
	camera.position = _pan
	camera.zoom = Vector2(_zoom, _zoom)


func _fmt(x: float) -> String:
	if game != null and game.has_method("fmt"):
		return str(game.fmt(x))
	if x < 10000.0:
		return str(roundi(x))
	return "%.2f万" % (x / 10000.0)


func _frac(x: float) -> float:
	return x - floor(x)
