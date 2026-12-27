extends CharacterBody2D
## LPC 分层行走（Demo2D 的进阶形态）：
## 身体/上衣/裤三层 PNG 按同一 walk 循环同步换帧——LPC 标准帧表：
## 64×64 一帧 · 9 列 × 4 行（每向 9 帧）· 行序=朝向（下/左/上/右）。
## 换装＝换同名 PNG 叠层——不用改代码（LPC 模块化的好处）。

const FRAME_SIZE := 64
const FRAMES := 9
const ROW_DOWN := 0
const ROW_LEFT := 1
const ROW_UP := 2
const ROW_RIGHT := 3

@export var move_speed := 220.0
@export var sprint_multiplier := 1.8
@export var frame_rate := 10.0  # 帧/秒

var _row := ROW_DOWN
var _frame := 0
var _accum := 0.0

@onready var layers: Array[Sprite2D] = [$LegsLayer, $BodyLayer, $TorsoLayer]

func _physics_process(delta: float) -> void:
	var input_vec := Input.get_vector("move_left", "move_right", "move_up", "move_down")
	var speed := move_speed
	if Input.is_action_pressed("sprint"):
		speed *= sprint_multiplier
	velocity = input_vec * speed  # get_vector 已归一化——斜向不会更快
	move_and_slide()

	if input_vec == Vector2.ZERO:
		_accum = 0.0
		_frame = 0
		_show_frame()
		return
	# 朝向行
	if absf(input_vec.x) >= absf(input_vec.y):
		_row = ROW_RIGHT if input_vec.x > 0 else ROW_LEFT
	else:
		_row = ROW_DOWN if input_vec.y > 0 else ROW_UP
	# 行走帧循环
	_accum += delta * frame_rate
	if _accum >= 1.0:
		_accum = fmod(_accum, 1.0)
		_frame = (_frame + 1) % FRAMES
	_show_frame()

func _show_frame() -> void:
	for l in layers:
		l.frame_coords = Vector2i(_frame, _row)
		l.flip_h = false  # LPC 行序已含左右——不翻
