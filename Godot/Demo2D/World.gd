extends Node2D
## 地图边界与摄像机跟随的胶水（移动逻辑不在这里——只在 Player.gd）。

const WORLD_RECT := Rect2(0, 0, 2304, 1296)  # 可活动区域（背景两倍屏幕）

@onready var player: CharacterBody2D = $Player

func _ready() -> void:
	# 摄像机限制在地图内
	var cam: Camera2D = $Camera2D
	cam.limit_left = int(WORLD_RECT.position.x)
	cam.limit_top = int(WORLD_RECT.position.y)
	cam.limit_right = int(WORLD_RECT.end.x)
	cam.limit_bottom = int(WORLD_RECT.end.y)

func _physics_process(_delta: float) -> void:
	# 人物不出界（双保险——碰撞体之外再钳一次）
	player.global_position = player.global_position.clamp(
		WORLD_RECT.position + Vector2(24, 24), WORLD_RECT.end - Vector2(24, 24))
	# 摄像机跟随（limit 钳在地图内）
	$Camera2D.global_position = player.global_position
