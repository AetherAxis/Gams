extends Node2D
## 地图系统 + 摄像机/边界胶水（移动逻辑只在 LpcPlayer.gd）：
## · TileSet 运行时构建：terrain-v7.png 的 LPC 草地/泥土瓦片 + 不可见的瓦片碰撞源
## · GroundLayer 铺地面（'.'草地 / 'D'泥土）、BlockLayer 铺整格碰撞；实体动态进 Entities（Y 排序）
## · '#' 障碍 = wall_style：forest 成片大树/松树（board 外补树冠）· stone 石壁（矿山）
## · 起始地图 =「主角的家」：帐篷(家)+栅栏+产业位地标（丹/阵/器）+ 药园/矿山/十万大山三出口
## · 踩近出口光门切地图：重建瓦片与实体、换出生点、重设摄像机 limit

const Maps = preload("res://Maps.gd")
const ExitMarker = preload("res://ExitMarker.gd")

const TILE := Maps.TILE
const GRASS_SRC := 0
const WALL_SRC := 1
const GRASS_ROW := 12
const DIRT_ROW := 5  # terrain-v7.png 第 5 行＝整行不透明的泥土/沙土瓦片
const WALL_ATLAS := Vector2i(0, 12)
const EXIT_RADIUS := 28.0
const SWITCH_LOCK := 0.4

# LPC 图集（Assets/LPC/Terrain/·来源与许可见同目录 NOTICE.md / CREDITS-*.txt）
const TEX_TERRAIN := preload("res://Assets/LPC/Terrain/terrain-v7.png")
const TEX_PLANTS := preload("res://Assets/LPC/Terrain/plants.png")
const TEX_OUTSIDE := preload("res://Assets/LPC/Terrain/outside.png")

# 精灵在源图中的像素区域（按连通块实测的 bbox·32px 网格）
const SPR_TREES := [  # plants.png：小树
	Rect2(288, 962, 32, 59),
	Rect2(333, 960, 36, 59),
	Rect2(398, 970, 34, 45),
]
const SPR_STUMP := Rect2(36, 811, 50, 41)  # plants.png：大树桩
const SPR_BIG_TREES := [  # outside.png：阔叶大树
	Rect2(194, 0, 94, 80),
	Rect2(290, 16, 94, 80),
]
const SPR_PINES := [  # outside.png：松树
	Rect2(196, 101, 85, 91),
	Rect2(294, 117, 85, 91),
]
const SPR_CHERRY := Rect2(390, 128, 107, 128)  # outside.png：樱花树
const FLOWER_CELLS := [  # plants.png 顶部花草格（32×32 格坐标）
	Vector2i(0, 0), Vector2i(1, 0), Vector2i(2, 0), Vector2i(3, 0), Vector2i(4, 0), Vector2i(5, 0),
	Vector2i(0, 1), Vector2i(1, 1), Vector2i(2, 1), Vector2i(3, 1), Vector2i(4, 1), Vector2i(5, 1),
]

# 家园/矿山新素材（已从 outside.png 按连通块裁出为独立 PNG· spr_*.png）
const TEX_TENT := preload("res://Assets/LPC/Terrain/spr_tent.png")        # 帐篷（家）
const TEX_FENCE := preload("res://Assets/LPC/Terrain/spr_fence.png")     # 木栅栏段
const TEX_BARREL := preload("res://Assets/LPC/Terrain/spr_barrel.png")   # 木桶
const TEX_SACKS := preload("res://Assets/LPC/Terrain/spr_sacks.png")     # 麻袋组
const TEX_GRAIN := preload("res://Assets/LPC/Terrain/spr_grain.png")     # 谷袋组
const TEX_LOGS := preload("res://Assets/LPC/Terrain/spr_logs.png")       # 木柴堆
const TEX_CART := preload("res://Assets/LPC/Terrain/spr_cart.png")       # 手推车
const TEX_ORE := preload("res://Assets/LPC/Terrain/spr_ore.png")         # 矿石堆（程序生成·金脉石块）

# 矿山石壁：terrain-v7 第 5 行泥土不适用；石壁用 2×2 拼格的大块深色石墙
# （outside.png 512,352 起的石墙素材·64×64 一块＝2×2 格）
const SPR_STONE_WALL := Rect2(512, 352, 64, 64)

# 地标 kind → 贴图（可再叠加 label）
const LANDMARK_TEX := {
	"tent": TEX_TENT,
	"fence": TEX_FENCE,
	"barrel": TEX_BARREL,
	"sacks": TEX_SACKS,
	"grain": TEX_GRAIN,
	"logs": TEX_LOGS,
	"cart": TEX_CART,
}

@onready var player: CharacterBody2D = $Player
@onready var cam: Camera2D = $Camera2D
@onready var ground_layer: TileMapLayer = $World/GroundLayer
@onready var block_layer: TileMapLayer = $World/BlockLayer
@onready var entities: Node2D = $World/Entities
@onready var map_label: Label = $UI/MapLabel
@onready var hint_label: Label = $UI/HintLabel

var current_map := ""
var _exits: Array = []
var _lock := 0.0
var _world_rect := Rect2()
var _cols := 0
var _rows := 0

func _ready() -> void:
	var ts := _build_tileset()
	ground_layer.tile_set = ts
	block_layer.tile_set = ts
	block_layer.modulate = Color(1, 1, 1, 0)  # 碰撞层只留物理·视觉由森林树精灵接管
	entities.y_sort_enabled = true
	player.outfit_changed.connect(_on_outfit_changed)
	_on_outfit_changed(player.current_outfit_name())
	_go_to("home", Maps.DATA["home"]["spawn"])

func _on_outfit_changed(outfit_name: String) -> void:
	hint_label.text = "WASD 移动 · Shift 加速 · J 攻击 · K 施法 · L 受伤 · R 换装    ｜ 当前服装：%s" % outfit_name

func _build_tileset() -> TileSet:
	var ts := TileSet.new()
	ts.tile_size = Vector2i(TILE, TILE)
	ts.add_physics_layer()

	# 草地源：terrain-v7.png 第 12 行 0..5 列（0-2 翠绿·3-5 嫩绿·每格取 3 选 1 变体）
	# 泥土源：同图第 5 行 0..7 列（整行不透明的泥土/沙土·药园田垄/矿山地表）
	var ground := TileSetAtlasSource.new()
	ground.texture = TEX_TERRAIN
	ground.texture_region_size = Vector2i(32, 32)
	ts.add_source(ground, GRASS_SRC)
	for x in 6:
		ground.create_tile(Vector2i(x, GRASS_ROW))
	for x in 8:
		ground.create_tile(Vector2i(x, DIRT_ROW))

	# 碰撞源：只取一张瓦片加整格物理多边形（层整体透明·不参与视觉）
	var walls := TileSetAtlasSource.new()
	walls.texture = TEX_TERRAIN
	walls.texture_region_size = Vector2i(32, 32)
	ts.add_source(walls, WALL_SRC)  # 先入 TileSet，瓦片数据才带上物理层
	walls.create_tile(WALL_ATLAS)
	var td := walls.get_tile_data(WALL_ATLAS, 0)
	var half := TILE / 2.0
	td.add_collision_polygon(0)
	td.set_collision_polygon_points(0, 0, PackedVector2Array([
		Vector2(-half, -half), Vector2(half, -half),
		Vector2(half, half), Vector2(-half, half),
	]))
	return ts

func _hash2(x: int, y: int) -> int:
	var h := (x * 73856093) ^ (y * 19349663)
	h = (h ^ (h >> 13)) * 1274126177
	h = h ^ (h >> 16)
	return absi(h)

func _go_to(map_id: String, spawn_cell: Vector2i) -> void:
	current_map = map_id
	_lock = SWITCH_LOCK
	var map: Dictionary = Maps.DATA[map_id]
	var rows: Array = map["rows"]
	_cols = rows[0].length()
	_rows = rows.size()
	_world_rect = Rect2(0, 0, _cols * TILE, _rows * TILE)
	var palette: int = map.get("grass_palette", 0)
	var wall_style: String = map.get("wall_style", "forest")

	ground_layer.clear()
	block_layer.clear()
	for child in entities.get_children():
		entities.remove_child(child)
		child.queue_free()
	_exits.clear()

	for y in _rows:
		var row: String = rows[y]
		for x in _cols:
			var ch := row[x]
			var cell := Vector2i(x, y)
			var h := _hash2(x, y)
			match ch:
				"#":
					block_layer.set_cell(cell, WALL_SRC, WALL_ATLAS)
					if wall_style == "stone":
						_spawn_stone_wall(cell, h)
					else:
						_spawn_forest_tree(cell, h)
				".":
					ground_layer.set_cell(cell, GRASS_SRC, Vector2i(palette + h % 3, GRASS_ROW))
					if h % 100 < 4:
						_spawn_flower(cell, h)
				"D":
					ground_layer.set_cell(cell, GRASS_SRC, Vector2i(h % 8, DIRT_ROW))
				"T":
					ground_layer.set_cell(cell, GRASS_SRC, Vector2i(palette + h % 3, GRASS_ROW))
					_spawn_tree(cell, h)
				"R":
					ground_layer.set_cell(cell, GRASS_SRC, Vector2i(palette + h % 3, GRASS_ROW))
					_spawn_stump(cell, h)
				"O":
					ground_layer.set_cell(cell, GRASS_SRC, Vector2i(palette + h % 3, GRASS_ROW))
					_spawn_ore(cell, h)
				"E":
					ground_layer.set_cell(cell, GRASS_SRC, Vector2i(palette + h % 3, GRASS_ROW))
					pass  # 光门按 map["exits"] 统一生成（格子与出口数据一致）

	# forest 边界补一圈森林树冠（纯视觉·无碰撞）——不露出光秃秃的切边
	if wall_style != "stone":
		for y in range(-1, _rows + 1):
			for x in range(-1, _cols + 1):
				if x >= 0 and x < _cols and y >= 0 and y < _rows:
					continue
				var h := _hash2(x + 911, y + 577)
				_spawn_forest_tree(Vector2i(x, y), h)

	for ex in map["exits"]:
		_spawn_exit(ex)
	for lm in map.get("landmarks", []):
		_spawn_landmark(lm)

	player.global_position = _cell_center(spawn_cell)
	player.velocity = Vector2.ZERO
	# 摄像机限制在当前地图内并立即归位
	cam.limit_left = int(_world_rect.position.x)
	cam.limit_top = int(_world_rect.position.y)
	cam.limit_right = int(_world_rect.end.x)
	cam.limit_bottom = int(_world_rect.end.y)
	cam.global_position = player.global_position
	cam.reset_smoothing()
	map_label.text = "%s  ·  走到光门切换地图" % map["title"]

func _cell_center(cell: Vector2i) -> Vector2:
	return Vector2(cell.x * TILE + TILE * 0.5, cell.y * TILE + TILE * 0.5)

func _cell_top_left(cell: Vector2i) -> Vector2:
	return Vector2(cell.x * TILE, cell.y * TILE)

func _make_sprite(tex: Texture2D, region: Rect2, anchor: Vector2) -> Sprite2D:
	## anchor = 精灵底边中点（脚下落点）
	var spr := Sprite2D.new()
	spr.texture = tex
	spr.region_enabled = true
	spr.region_rect = region
	spr.centered = false
	spr.position = anchor - Vector2(region.size.x * 0.5, region.size.y)
	entities.add_child(spr)
	return spr

func _make_whole_sprite(tex: Texture2D, anchor: Vector2) -> Sprite2D:
	## 整张贴图（已裁好的 spr_*.png）· anchor = 底边中点
	var spr := Sprite2D.new()
	spr.texture = tex
	spr.centered = false
	spr.position = anchor - Vector2(tex.get_width() * 0.5, tex.get_height())
	entities.add_child(spr)
	return spr

func _add_label(parent: Node2D, text: String) -> void:
	if text == "":
		return
	var lbl := Label.new()
	lbl.text = text
	lbl.position = Vector2(-text.length() * 8.0, -58)
	lbl.add_theme_font_size_override("font_size", 14)
	lbl.add_theme_color_override("font_outline_color", Color.BLACK)
	lbl.add_theme_constant_override("outline_size", 4)
	parent.add_child(lbl)

func _make_decal(tex: Texture2D, region: Rect2, center: Vector2) -> Sprite2D:
	## center = 精灵中心（地面花草贴花）
	var spr := Sprite2D.new()
	spr.texture = tex
	spr.region_enabled = true
	spr.region_rect = region
	spr.centered = false
	spr.position = center - region.size * 0.5
	entities.add_child(spr)
	return spr

func _add_collision(center: Vector2, size: Vector2) -> void:
	var body := StaticBody2D.new()
	body.position = center
	var shape := CollisionShape2D.new()
	var rect := RectangleShape2D.new()
	rect.size = size
	shape.shape = rect
	body.add_child(shape)
	entities.add_child(body)

func _spawn_forest_tree(cell: Vector2i, h: int) -> void:
	## 密林树：阔叶大树/松树混种·按哈希微抖·底边落在格子下半部
	var anchor := _cell_top_left(cell) + Vector2(TILE * 0.5 + (h % 9) - 4, TILE * 0.86 + ((h >> 5) % 7) - 3)
	var pick := h % 4
	if pick == 0:
		_make_sprite(TEX_OUTSIDE, SPR_PINES[0], anchor)
	elif pick == 1:
		_make_sprite(TEX_OUTSIDE, SPR_PINES[1], anchor)
	elif pick == 2:
		_make_sprite(TEX_OUTSIDE, SPR_BIG_TREES[0], anchor)
	else:
		_make_sprite(TEX_OUTSIDE, SPR_BIG_TREES[1], anchor)

func _spawn_stone_wall(cell: Vector2i, _h: int) -> void:
	## 矿山石壁：64×64 石墙贴图缩到 32×32 每格一块（逐格铺满·不依赖 2×2 对齐）
	var spr := Sprite2D.new()
	spr.texture = TEX_OUTSIDE
	spr.region_enabled = true
	spr.region_rect = SPR_STONE_WALL
	spr.centered = false
	spr.scale = Vector2(0.5, 0.5)
	spr.position = _cell_top_left(cell)
	entities.add_child(spr)

func _spawn_tree(cell: Vector2i, h: int) -> void:
	var anchor := _cell_center(cell) + Vector2((h % 9) - 4, 12)
	var region: Rect2 = SPR_TREES[h % SPR_TREES.size()]
	_make_sprite(TEX_PLANTS, region, anchor)
	_add_collision(anchor + Vector2(0, -6), Vector2(14, 10))

func _spawn_stump(cell: Vector2i, h: int) -> void:
	var anchor := _cell_center(cell) + Vector2((h % 7) - 3, 12)
	_make_sprite(TEX_PLANTS, SPR_STUMP, anchor)
	_add_collision(anchor + Vector2(0, -10), Vector2(36, 18))

func _spawn_ore(cell: Vector2i, h: int) -> void:
	## 矿石堆：可采点占位（2×2 大石+金脉·脚下碰撞）
	var anchor := _cell_center(cell) + Vector2((h % 7) - 3, 20)
	_make_whole_sprite(TEX_ORE, anchor)
	_add_collision(anchor + Vector2(0, -14), Vector2(44, 24))

func _spawn_flower(cell: Vector2i, h: int) -> void:
	var cfg: Vector2i = FLOWER_CELLS[h % FLOWER_CELLS.size()]
	var region := Rect2(cfg.x * 32, cfg.y * 32, 32, 32)
	var center := _cell_center(cell) + Vector2(((h >> 3) % 13) - 6, ((h >> 7) % 13) - 6)
	_make_decal(TEX_PLANTS, region, center)

func _spawn_landmark(lm: Dictionary) -> void:
	var kind: String = lm.get("kind", "")
	var cell: Vector2i = lm["cell"]
	if kind == "cherry":
		var anchor := _cell_center(cell) + Vector2(0, 16)
		_make_sprite(TEX_OUTSIDE, SPR_CHERRY, anchor)
		_add_collision(anchor + Vector2(0, -8), Vector2(16, 12))
		_add_label_at(anchor, lm.get("label", ""), 108.0)
		return
	var tex: Texture2D = LANDMARK_TEX.get(kind)
	if tex == null:
		return
	var anchor2 := _cell_center(cell) + Vector2(0, 18)
	_make_whole_sprite(tex, anchor2)
	# 碰撞盒贴物体底部
	_add_collision(anchor2 + Vector2(0, -10), Vector2(tex.get_width() * 0.6, 16))
	_add_label_at(anchor2, lm.get("label", ""), maxf(tex.get_width(), 60.0) * 0.5)

func _add_label_at(anchor: Vector2, text: String, width: float) -> void:
	if text == "":
		return
	var lbl := Label.new()
	lbl.text = text
	lbl.position = anchor + Vector2(-width, -76.0)
	lbl.add_theme_font_size_override("font_size", 14)
	lbl.add_theme_color_override("font_outline_color", Color.BLACK)
	lbl.add_theme_constant_override("outline_size", 4)
	entities.add_child(lbl)

func _spawn_exit(ex: Dictionary) -> void:
	var pos := _cell_center(ex["cell"])
	var marker := Node2D.new()
	marker.set_script(ExitMarker)
	marker.position = pos
	marker.label_text = ex["label"]
	var lbl := Label.new()
	lbl.text = "→ " + ex["label"]
	lbl.position = Vector2(-24, -52)
	lbl.add_theme_font_size_override("font_size", 16)
	lbl.add_theme_color_override("font_outline_color", Color.BLACK)
	lbl.add_theme_constant_override("outline_size", 4)
	marker.add_child(lbl)
	entities.add_child(marker)
	_exits.append({"pos": pos, "to": ex["to"], "spawn": ex["spawn"]})

func _physics_process(delta: float) -> void:
	if _lock > 0.0:
		_lock -= delta
	# 人物不出界（双保险——碰撞体之外再钳一次）
	var pad := Vector2(24, 24)
	player.global_position = player.global_position.clamp(
		_world_rect.position + pad, _world_rect.end - pad)
	# 摄像机跟随（limit 钳在地图内）
	cam.global_position = player.global_position
	if _lock > 0.0:
		return
	for ex in _exits:
		if player.global_position.distance_to(ex["pos"]) <= EXIT_RADIUS:
			_go_to(ex["to"], ex["spawn"])
			break
