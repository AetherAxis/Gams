extends SpringArm3D
## 相机臂——防穿地：打射线钳制弹簧长度（碰地即缩短）。

const MIN_ARM := 1.2

@export var max_arm := 7.0

@onready var _player: CharacterBody3D = get_parent()  # CameraRig 挂在 Player 下

func _physics_process(_delta: float) -> void:
	var space := get_world_3d().direct_space_state
	var from := _player.global_position + Vector3.UP * 1.5
	var to := from - global_transform.basis.z.normalized() * max_arm
	var query := PhysicsRayQueryParameters3D.create(from, to)
	var hit := space.intersect_ray(query)
	spring_length = MIN_ARM if hit else max_arm
