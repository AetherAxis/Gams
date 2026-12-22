extends Node2D
## 程序化旱田补丁（08 图裁切效果不确定时的退级方案：深褐色半透明色块 + 裂纹线）。
## 由 river_map.gd 传入归一化坐标换算后的世界坐标点。

var fill_color := Color(0.32, 0.18, 0.10, 0.26)
var crack_color := Color(0.16, 0.09, 0.04, 0.55)
var _polygon := PackedVector2Array()
var _cracks: Array = []


func set_shape(polygon: PackedVector2Array, cracks: Array, fill: Color, crack_col: Color) -> void:
	_polygon = polygon
	_cracks = cracks
	fill_color = fill
	crack_color = crack_col
	queue_redraw()


func _draw() -> void:
	if _polygon.size() >= 3:
		draw_colored_polygon(_polygon, fill_color)
	for line in _cracks:
		var pts: PackedVector2Array = line
		if pts.size() >= 2:
			draw_polyline(pts, crack_color, 2.0, true)
