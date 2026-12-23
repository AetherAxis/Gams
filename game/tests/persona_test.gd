extends SceneTree
## 村民人设台词冒烟测试：跑一个小世界，收集日志验证村民说话有其性情

var lines: Array = []


func _collect(text: String) -> void:
	if not text.is_empty():
		lines.append(text)


func _init() -> void:
	var r := Region.new()
	r.rng = RandomNumberGenerator.new()
	r.rng.seed = 2026
	r.realms = [
		{"name": "炼气期", "stages": ["一层", "二层", "三层", "四层"], "base": 50.0,
			"rate": 10.0, "chance": 0.95, "bonus_life": 0.0, "gongfa": "吐纳诀", "gongfa_mult": 1.0},
		{"name": "筑基期", "stages": ["初期", "后期"], "base": 500.0,
			"rate": 20.0, "chance": 0.8, "bonus_life": 0.0, "gongfa": "聚灵诀", "gongfa_mult": 1.6},
	]
	r.reset(100000.0, 100000.0, 300.0, 4)  # 4 人起步，还剩 4 个觉醒位
	var cb := Callable(self, "_collect")
	var t := 0.0
	while t < 3000.0:
		r.step(0.5, cb)
		t += 0.5
	print("collected lines: ", lines.size())
	for l in lines:
		print("  ", l)
	quit(0 if lines.size() >= 3 else 1)
