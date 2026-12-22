extends Node2D
## 宝鱼代码小图（04 图抠图成本高时的既定退级方案：发光鱼形 + 正弦漂浮）。
## 由 river_map.gd 的 FishGroup 实例化 16 只，按鱼口数量控制可见条数。

var base_pos := Vector2.ZERO
var phase := 0.0
var scale_f := 1.0
var active := true
var _t := 0.0


func _process(delta: float) -> void:
	if not visible or not active:
		return
	_t += delta
	position = base_pos + Vector2(
		sin(_t * 0.85 + phase) * 30.0 * scale_f,
		sin(_t * 1.35 + phase * 1.7) * 9.0 * scale_f
	)
	rotation = sin(_t * 0.85 + phase) * 0.22
	queue_redraw()


func _draw() -> void:
	var s := scale_f
	# 光晕
	draw_circle(Vector2.ZERO, 18.0 * s, Color(1.0, 0.86, 0.45, 0.09))
	draw_circle(Vector2.ZERO, 11.0 * s, Color(1.0, 0.88, 0.55, 0.16))
	# 身体（椭圆）
	var body := PackedVector2Array()
	for i in 18:
		var a: float = TAU * float(i) / 18.0
		body.append(Vector2(cos(a) * 10.0, sin(a) * 4.6) * s)
	draw_colored_polygon(body, Color(1.0, 0.78, 0.35, 0.96))
	# 尾鳍
	var tail := PackedVector2Array([
		Vector2(-8.5, -2.0) * s, Vector2(-17.0, -7.0) * s,
		Vector2(-15.0, 0.0) * s, Vector2(-17.0, 7.0) * s,
		Vector2(-8.5, 2.0) * s,
	])
	draw_colored_polygon(tail, Color(1.0, 0.70, 0.30, 0.90))
	# 背鳍
	var fin := PackedVector2Array([
		Vector2(-2.0, -4.0) * s, Vector2(2.0, -8.5) * s, Vector2(5.0, -4.0) * s,
	])
	draw_colored_polygon(fin, Color(1.0, 0.72, 0.32, 0.85))
	# 眼
	draw_circle(Vector2(5.2, -1.0) * s, 1.3 * s, Color(0.22, 0.15, 0.10, 0.95))
	# 鳞光
	draw_arc(Vector2(1.0, 0.0) * s, 5.0 * s, -0.9, 0.9, 10, Color(1.0, 0.96, 0.80, 0.55), 1.3 * s, true)
