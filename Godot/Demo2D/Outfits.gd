extends RefCounted
## 换装系统数据正本（LPC 模块化换装）：
## 每套服装 = 按层配置 {prefix, modulate}；贴图文件命名约定：
##   res://Assets/LPC/<prefix>_<sheet>.png
##   sheet ∈ idle / walk / slash / spellcast / hurt（与动作表一一对应）
## 换装 = 换哪个 PNG 叠层 + 该层染色；想加新衣服只要在 OUTFITS 里加一条（或换 PNG），不用改代码。
## prefix 留空 = 该层不显示（例：素衣不戴发髻）。

const OUTFITS := [
	{
		"name": "青衫",
		"layers": {
			"legs": {"prefix": "legs", "modulate": Color(0.84, 0.9, 1.0, 1.0)},
			"body": {"prefix": "body", "modulate": Color(1.0, 1.0, 1.0, 1.0)},
			"torso": {"prefix": "torso", "modulate": Color(0.58, 0.84, 0.92, 1.0)},
			"head": {"prefix": "head", "modulate": Color(1.0, 1.0, 1.0, 1.0)},
			"hair": {"prefix": "hair_bun", "modulate": Color(0.12, 0.1, 0.1, 1.0)},
		},
	},
	{
		"name": "赤霞袍",
		"layers": {
			"legs": {"prefix": "legs", "modulate": Color(0.92, 0.72, 0.62, 1.0)},
			"body": {"prefix": "body", "modulate": Color(1.0, 1.0, 1.0, 1.0)},
			"torso": {"prefix": "torso", "modulate": Color(1.0, 0.52, 0.46, 1.0)},
			"head": {"prefix": "head", "modulate": Color(1.0, 1.0, 1.0, 1.0)},
			"hair": {"prefix": "hair_bun", "modulate": Color(0.42, 0.18, 0.12, 1.0)},
		},
	},
	{
		"name": "玄霄袍",
		"layers": {
			"legs": {"prefix": "legs", "modulate": Color(0.42, 0.45, 0.56, 1.0)},
			"body": {"prefix": "body", "modulate": Color(1.0, 1.0, 1.0, 1.0)},
			"torso": {"prefix": "torso", "modulate": Color(0.36, 0.4, 0.58, 1.0)},
			"head": {"prefix": "head", "modulate": Color(1.0, 1.0, 1.0, 1.0)},
			"hair": {"prefix": "hair_bun", "modulate": Color(0.06, 0.06, 0.1, 1.0)},
		},
	},
	{
		"name": "素衣",
		"layers": {
			"legs": {"prefix": "legs", "modulate": Color(0.95, 0.95, 0.92, 1.0)},
			"body": {"prefix": "body", "modulate": Color(1.0, 1.0, 1.0, 1.0)},
			"torso": {"prefix": "torso", "modulate": Color(0.96, 0.95, 0.9, 1.0)},
			"head": {"prefix": "head", "modulate": Color(1.0, 1.0, 1.0, 1.0)},
			"hair": {"prefix": "", "modulate": Color(1, 1, 1, 1)},
		},
	},
]
