extends CharacterBody2D
## 修仙者 · 2D 行走控制（WASD 八方向 + Shift 加速）
## 移动逻辑独立于主场景——只管自己这一格。

@export var move_speed := 220.0
@export var sprint_multiplier := 1.8

func _physics_process(_delta: float) -> void:
	var input_vec := Input.get_vector("move_left", "move_right", "move_up", "move_down")
	var speed := move_speed
	if Input.is_action_pressed("sprint"):
		speed *= sprint_multiplier
	velocity = input_vec * speed  # get_vector 已归一化——斜向不会更快
	move_and_slide()
	# 面向行走方向（左右翻转即可，俯视图不旋转）
	if input_vec.x != 0.0:
		$Sprite2D.flip_h = input_vec.x < 0.0
