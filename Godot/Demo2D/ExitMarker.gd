extends Node2D
## 场景出口光门：脉动圆环 + 方向标签（切换逻辑在 World.gd）。

@export var label_text := ""

var _t := 0.0

func _process(delta: float) -> void:
	_t += delta
	queue_redraw()

func _draw() -> void:
	var pulse := 0.5 + 0.5 * sin(_t * 3.0)
	draw_circle(Vector2.ZERO, 26.0, Color(1.0, 0.86, 0.35, 0.16 + 0.12 * pulse))
	draw_arc(Vector2.ZERO, 22.0, 0.0, TAU, 32, Color(1.0, 0.9, 0.45, 0.85), 3.0)
	draw_arc(Vector2.ZERO, 14.0 + pulse * 4.0, 0.0, TAU, 32, Color(1.0, 0.95, 0.7, 0.55), 2.0)
