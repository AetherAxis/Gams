extends CharacterBody3D
## 修仙者 · 3D 行走控制（WASD 移动 + 鼠标转视角 + 朝向移动方向 + Shift 加速）

@export var move_speed := 6.0
@export var sprint_multiplier := 1.8
@export var gravity := 18.0

@onready var cam_rig: SpringArm3D = $CameraRig

func _ready() -> void:
	Input.mouse_mode = Input.MOUSE_MODE_CAPTURED  # 鼠标锁屏——视角控制（Esc 释放）

func _unhandled_input(event: InputEvent) -> void:
	if event is InputEventMouseMotion and Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
		rotate_y(-event.relative.x * 0.003)          # 人在水平面转向
		cam_rig.rotate_x(-event.relative.y * 0.003)  # 相机俯仰（SpringArm 内钳制）
		cam_rig.rotation.x = clampf(cam_rig.rotation.x, -1.2, 0.5)
	if event.is_action_pressed("ui_cancel"):
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE

func _physics_process(delta: float) -> void:
	if not is_on_floor():
		velocity.y -= gravity * delta                # 贴地——不飞不坠穿

	var input_vec := Input.get_vector("move_left", "move_right", "move_up", "move_down")
	var direction := (transform.basis * Vector3(input_vec.x, 0, input_vec.y)).normalized()
	var speed := move_speed
	if Input.is_action_pressed("sprint"):
		speed *= sprint_multiplier
	if direction != Vector3.ZERO:
		# 朝移动方向平滑转向
		var target_angle := atan2(-direction.x, -direction.z)
		rotation.y = lerp_angle(rotation.y, target_angle, 0.2)
		velocity.x = direction.x * speed
		velocity.z = direction.z * speed
	else:
		velocity.x = move_toward(velocity.x, 0, speed)
		velocity.z = move_toward(velocity.z, 0, speed)
	move_and_slide()
