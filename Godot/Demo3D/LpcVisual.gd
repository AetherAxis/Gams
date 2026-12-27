extends Node3D
## 3D 版 LPC 分层行走（2.5D 面向相机的公告板）：
## 模型＝Legs/Body/Torso/Head 四层 Sprite3D，共用同一张 LPC walk 帧表
## （64×64 一帧·9 列×4 行·每向 9 帧·行序＝上(0)/左(1)/下(2)/右(3)）。
## 行由「摄像机在角色本地坐标系的方位」决定（角色 forward = -Z），
## 帧由角色水平速度驱动；四层同帧同步换帧。换装＝换同名 PNG 叠层。

const FRAMES := 9
const ROW_UP := 0
const ROW_LEFT := 1
const ROW_DOWN := 2
const ROW_RIGHT := 3

@export var frame_rate := 10.0

var _row := ROW_DOWN
var _frame := 0
var _accum := 0.0
@onready var layers: Array[Sprite3D] = [$LegsLayer, $BodyLayer, $TorsoLayer, $HeadLayer]
@onready var _player: CharacterBody3D = get_parent()
var _cam: Camera3D

func _ready() -> void:
	_cam = get_viewport().get_camera_3d()
	_show_frame()

func _process(delta: float) -> void:
	if _cam == null:
		_cam = get_viewport().get_camera_3d()
	var v := _player.velocity
	v.y = 0.0
	if v.length() <= 0.1:
		_accum = 0.0
		_frame = 0
		_show_frame()
		return
	# 行：摄像机相对角色朝向的方位（角色本地 forward = -Z）
	var to_cam := _cam.global_position - _player.global_position
	to_cam.y = 0.0
	if to_cam.length_squared() > 0.001:
		var local := _player.global_transform.basis.inverse() * to_cam.normalized()
		if absf(local.x) > absf(local.z):
			_row = ROW_RIGHT if local.x > 0.0 else ROW_LEFT
		else:
			_row = ROW_DOWN if local.z < 0.0 else ROW_UP
	# 行走帧循环
	_accum += delta * frame_rate
	if _accum >= 1.0:
		_accum = fmod(_accum, 1.0)
		_frame = (_frame + 1) % FRAMES
	_show_frame()

func _show_frame() -> void:
	for l in layers:
		l.frame_coords = Vector2i(_frame, _row)
