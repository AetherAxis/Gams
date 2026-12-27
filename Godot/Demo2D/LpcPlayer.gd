extends CharacterBody2D
## LPC 分层角色（Demo2D 角色深度版）：
## · 动作帧表：idle / walk / attack(slash) / cast(spellcast) / hurt（每层同一套 LPC 帧表：
##   64×64 一帧·行序=朝向 上(0)/左(1)/下(2)/右(3)·各动作列数不同：idle2 / walk9 / attack6 / cast7 / hurt6×1行）
## · 状态机：IDLE ↔ WALK，动作态 ATTACK / CAST / HURT 播完自动回 IDLE（受伤可打断一切）
## · 八向判定：输入向量量化成 8 方向（N/NE/E/SE/S/SW/W/NW），斜向按主分量映射到 LPC 四行
## · 换装系统：Outfits.gd 按层定义 PNG 前缀+染色；R 键循环换装，所有动作/方向同步换贴图

signal state_changed(state_name: String)
signal outfit_changed(outfit_name: String)

const Outfits = preload("res://Outfits.gd")

enum State { IDLE, WALK, ATTACK, CAST, HURT }

const FRAME_SIZE := 64
const ROW_UP := 0
const ROW_LEFT := 1
const ROW_DOWN := 2
const ROW_RIGHT := 3

# 8 向单位向量（屏幕坐标系：x 右 y 下），按角度 0°/45°… 排列
const DIR8_NAME := ["E", "SE", "S", "SW", "W", "NW", "N", "NE"]
const DIR8_VEC := [
	Vector2i(1, 0), Vector2i(1, 1), Vector2i(0, 1), Vector2i(-1, 1),
	Vector2i(-1, 0), Vector2i(-1, -1), Vector2i(0, -1), Vector2i(1, -1),
]

# 状态 → (动作 key, 表名, 帧率, 循环)
const STATE_ANIM := {
	State.IDLE: {"action": "idle", "sheet": "idle", "fps": 2.0, "loop": true},
	State.WALK: {"action": "walk", "sheet": "walk", "fps": 10.0, "loop": true},
	State.ATTACK: {"action": "attack", "sheet": "slash", "fps": 12.0, "loop": false},
	State.CAST: {"action": "cast", "sheet": "spellcast", "fps": 10.0, "loop": false},
	State.HURT: {"action": "hurt", "sheet": "hurt", "fps": 8.0, "loop": false},
}

@export var move_speed := 220.0
@export var sprint_multiplier := 1.8
@export var frame_rate := 10.0  # 走路的帧/秒（STATE_ANIM 里 walk 用这个基准的同步值）

var state: int = State.IDLE
var dir8: Vector2i = Vector2i(0, 1)  # 当前八向朝向（单位向量，屏幕坐标）
var dir8_name: String = "S"
var outfit_index := 0

var _row := ROW_DOWN
var _frame := 0
var _accum := 0.0
var _frame_count := 2
var _sheet := "idle"
var _loop := true
var _fps := 2.0
var _single_row := false
var _tex_cache: Dictionary = {}

@onready var layer_nodes: Dictionary = {
	"legs": $LegsLayer,
	"body": $BodyLayer,
	"torso": $TorsoLayer,
	"head": $HeadLayer,
	"hair": $HairLayer,
}

func _ready() -> void:
	_apply_outfit()
	_enter_state(State.IDLE, true)

func _physics_process(delta: float) -> void:
	var input_vec := Input.get_vector("move_left", "move_right", "move_up", "move_down")

	# —— 动作触发（受伤最高优先·可打断一切；攻击/施法仅在 IDLE/WALK 时触发） ——
	if Input.is_action_just_pressed("hurt") and state != State.HURT:
		_enter_state(State.HURT)
	elif Input.is_action_just_pressed("attack") and (state == State.IDLE or state == State.WALK):
		_enter_state(State.ATTACK)
	elif Input.is_action_just_pressed("cast") and (state == State.IDLE or state == State.WALK):
		_enter_state(State.CAST)
	if Input.is_action_just_pressed("next_outfit"):
		cycle_outfit()

	var busy := state == State.ATTACK or state == State.CAST or state == State.HURT
	if busy:
		velocity = Vector2.ZERO
	else:
		if input_vec != Vector2.ZERO:
			_set_dir8(input_vec)
			if state != State.WALK:
				_enter_state(State.WALK)
		elif state == State.WALK:
			_enter_state(State.IDLE)
		var speed := move_speed
		if Input.is_action_pressed("sprint"):
			speed *= sprint_multiplier
		velocity = input_vec * speed

	move_and_slide()
	_advance_anim(delta)

# —— 状态机 ————————————————————————————————————————————————

func _enter_state(new_state: int, force_restart := false) -> void:
	if new_state == state and not force_restart:
		return
	state = new_state
	var anim: Dictionary = STATE_ANIM[new_state]
	_sheet = anim["sheet"]
	_fps = frame_rate if new_state == State.WALK else anim["fps"]
	_loop = anim["loop"]
	_frame = 0
	_accum = 0.0
	_apply_sheet_textures()
	_update_frame()
	state_changed.emit(state_name())

func state_name() -> String:
	return State.keys()[state]

func _advance_anim(delta: float) -> void:
	_accum += delta * _fps
	while _accum >= 1.0:
		_accum -= 1.0
		_frame += 1
		if _frame >= _frame_count:
			if _loop:
				_frame = 0
			else:
				# 动作态播完 → 回 IDLE（若仍按着方向键下一帧自动转 WALK）
				_enter_state(State.IDLE)
				return
	_update_frame()

func _update_frame() -> void:
	var y := 0 if _single_row else _row
	for key in layer_nodes:
		var spr: Sprite2D = layer_nodes[key]
		if spr.visible:
			spr.frame_coords = Vector2i(mini(_frame, spr.hframes - 1), mini(y, spr.vframes - 1))

# —— 八向判定 ——————————————————————————————————————————————

func _set_dir8(v: Vector2) -> void:
	if v.length_squared() < 0.0001:
		return
	# atan2: 0=E, +PI/2=S（屏幕坐标 y 向下）
	var idx := posmod(int(round(v.angle() / (PI / 4.0))), 8)
	dir8 = DIR8_VEC[idx]
	dir8_name = DIR8_NAME[idx]
	# 斜向（|x|==|y|）按水平分量归左右；其余取主分量映射 LPC 四行
	if absf(v.x) >= absf(v.y):
		_row = ROW_RIGHT if v.x > 0.0 else ROW_LEFT
	else:
		_row = ROW_DOWN if v.y > 0.0 else ROW_UP

# —— 换装系统 ——————————————————————————————————————————————

func cycle_outfit() -> void:
	outfit_index = (outfit_index + 1) % Outfits.OUTFITS.size()
	_apply_outfit()
	_apply_sheet_textures()
	_update_frame()
	outfit_changed.emit(Outfits.OUTFITS[outfit_index]["name"])

func set_outfit(index: int) -> void:
	outfit_index = posmod(index, Outfits.OUTFITS.size())
	_apply_outfit()
	_apply_sheet_textures()
	_update_frame()
	outfit_changed.emit(Outfits.OUTFITS[outfit_index]["name"])

func current_outfit_name() -> String:
	return Outfits.OUTFITS[outfit_index]["name"]

func _apply_outfit() -> void:
	var outfit: Dictionary = Outfits.OUTFITS[outfit_index]
	for key in layer_nodes:
		var spr: Sprite2D = layer_nodes[key]
		var cfg: Dictionary = outfit["layers"].get(key, {})
		spr.modulate = cfg.get("modulate", Color.WHITE)

func _apply_sheet_textures() -> void:
	var outfit: Dictionary = Outfits.OUTFITS[outfit_index]
	for key in layer_nodes:
		var spr: Sprite2D = layer_nodes[key]
		var cfg: Dictionary = outfit["layers"].get(key, {})
		var prefix: String = cfg.get("prefix", "")
		if prefix == "":
			spr.visible = false
			continue
		var path := "res://Assets/LPC/%s_%s.png" % [prefix, _sheet]
		if not _tex_cache.has(path):
			_tex_cache[path] = load(path)
		var tex: Texture2D = _tex_cache[path]
		if tex == null:
			spr.visible = false
			continue
		spr.visible = true
		spr.texture = tex
		spr.hframes = tex.get_width() / FRAME_SIZE
		spr.vframes = tex.get_height() / FRAME_SIZE
		_single_row = spr.vframes == 1
		if key == "legs":
			_frame_count = spr.hframes
