extends SceneTree
## 概念图 → 游戏资源预处理（由 tools/preprocess_concept_art.py 调用）
##
## 幂等：每次扫描 故事/概念图/ 下的 01~09 PNG，等比缩到最长边 1280，
## 以 WebP q=0.82 写入 assets/river/river_XX_full.webp；同时从 05 图裁一份
## 羽化边缘的灵牛棚贴片 cow_shed_patch.webp。源图保持不动。

const SRC_DIR := "res://故事/概念图"
const DST_DIR := "res://assets/river"
const MAX_EDGE := 1280
const WEBP_QUALITY := 0.82


func _init() -> void:
	var dst_abs := ProjectSettings.globalize_path(DST_DIR)
	var mk := DirAccess.make_dir_recursive_absolute(dst_abs)
	if mk != OK and mk != ERR_ALREADY_EXISTS:
		push_error("无法创建资源目录: %s (err=%d)" % [dst_abs, mk])
		quit(1)
		return

	var files := Array(DirAccess.get_files_at(SRC_DIR))
	files.sort()
	var converted := 0
	var img_05: Image = null
	for f in files:
		var name: String = str(f)
		if not name.to_lower().ends_with(".png"):
			continue
		if name.length() < 2 or not name.substr(0, 2).is_valid_int():
			continue
		var idx: int = int(name.substr(0, 2))
		if idx < 1 or idx > 9:
			continue
		var src_abs := ProjectSettings.globalize_path(SRC_DIR + "/" + name)
		var img := Image.load_from_file(src_abs)
		if img == null or img.is_empty():
			push_error("读取失败: %s" % src_abs)
			continue
		if idx == 5:
			img_05 = img.duplicate()
		var out := _to_webp_image(img)
		var dst_path := "%s/river_%02d_full.webp" % [dst_abs, idx]
		var err := out.save_webp(dst_path, true, WEBP_QUALITY)
		if err != OK:
			push_error("写入失败: %s (err=%d)" % [dst_path, err])
			continue
		print("converted %s -> %s (%dx%d, %d bytes)" % [
			name, dst_path, out.get_width(), out.get_height(),
			FileAccess.open(dst_path, FileAccess.READ).get_length() if FileAccess.file_exists(dst_path) else -1,
		])
		converted += 1

	if img_05 != null:
		_write_cow_shed_patch(img_05)

	if converted < 9:
		push_error("仅转换 %d/9 张概念图，请检查源文件" % converted)
		quit(1)
		return
	print("preprocess done: %d concept images" % converted)
	quit(0)


## 等比缩放 + 去 alpha（若原图完全不透明）+ WebP 编码用图像
func _to_webp_image(src: Image) -> Image:
	var img: Image = src.duplicate()
	var w := img.get_width()
	var h := img.get_height()
	var edge := maxi(w, h)
	if edge > MAX_EDGE:
		var s: float = float(MAX_EDGE) / float(edge)
		var nw := maxi(1, roundi(w * s))
		var nh := maxi(1, roundi(h * s))
		img.resize(nw, nh, Image.INTERPOLATE_LANCZOS)
	# PNG 源多为 RGB8；若带全不透明 alpha，转为 RGB8 省 10~20%
	if img.detect_alpha() == Image.ALPHA_NONE and img.get_format() != Image.FORMAT_RGB8:
		img.convert(Image.FORMAT_RGB8)
	return img


## 从 05 图裁出灵牛棚区域，椭圆羽化 alpha 边缘，作为 stage 3 的局部贴片
func _write_cow_shed_patch(src: Image) -> void:
	var w := src.get_width()
	var h := src.get_height()
	var rx := int(float(w) * 0.50)
	var ry := int(float(h) * 0.06)
	var rw := int(float(w) * 0.32)
	var rh := int(float(h) * 0.21)
	var crop: Image = src.get_region(Rect2i(rx, ry, rw, rh))
	crop.convert(Image.FORMAT_RGBA8)
	for y in rh:
		for x in rw:
			var nx: float = (float(x) + 0.5) / float(rw) * 2.0 - 1.0
			var ny: float = (float(y) + 0.5) / float(rh) * 2.0 - 1.0
			var d: float = sqrt(nx * nx + ny * ny)
			var a: float = clampf((1.0 - d) / 0.38, 0.0, 1.0)
			var c: Color = crop.get_pixel(x, y)
			crop.set_pixel(x, y, Color(c.r, c.g, c.b, a))
	var edge := maxi(crop.get_width(), crop.get_height())
	if edge > 420:
		var s: float = 420.0 / float(edge)
		crop.resize(maxi(1, roundi(crop.get_width() * s)), maxi(1, roundi(crop.get_height() * s)), Image.INTERPOLATE_LANCZOS)
	var dst_path := ProjectSettings.globalize_path(DST_DIR + "/cow_shed_patch.webp")
	var err := crop.save_webp(dst_path, true, 0.86)
	if err != OK:
		push_error("写入失败: %s (err=%d)" % [dst_path, err])
	else:
		print("converted 05 crop -> %s (%dx%d)" % [dst_path, crop.get_width(), crop.get_height()])
