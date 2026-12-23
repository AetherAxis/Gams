extends SceneTree
## 末法长程稳态实测（独立驱动 Region，不依赖场景与 UI）
## 问题：蕴藏采尽后，世界最终是否收敛到一个稳态平衡？
## 用法：godot --headless --path . --script tests/steady_sim.gd
##
## 三组对照（末法 = 三条载体循环并行）：
##   A. 纯自然世界——无修士扰动：灵田环（导管）+ 妖兽环（冻结存款）+ 矿环（冻结）
##   B. 采药修士——80 年一轮回：灵田环流动，矿环凝=炼自稳，妖兽环仍冻结
##   C. 猎人修士——B + 定期猎妖：妖兽环被激活为流动账户（~250-1500 低位震荡）
## 蕴藏仅 3000（开局即枯竭），全程处于末法：涌出归零，永恒零和。

const RegionScript := preload("res://region.gd")

const STEP := 0.2
const WIN_STEPS := 30000    # 每窗 30000 步 = 6000 秒 = 500 游戏年
const WINDOWS := 8          # 共 8 窗 = 4000 游戏年

const REALMS: Array = [
	{
		"name": "炼气期",
		"stages": ["一层", "二层", "三层", "四层", "五层", "六层", "七层", "八层", "九层"],
		"base": 160.0, "rate": 10.0, "chance": 0.92, "bonus_life": 0.0,
	},
	{
		"name": "筑基期",
		"stages": ["初期", "中期", "后期"],
		"base": 1900.0, "rate": 20.0, "chance": 0.85, "bonus_life": 40.0,
	},
	{
		"name": "金丹期",
		"stages": ["初期", "中期", "后期"],
		"base": 7600.0, "rate": 40.0, "chance": 0.75, "bonus_life": 60.0,
	},
]

var rng := RandomNumberGenerator.new()


func _init() -> void:
	var ok := true
	ok = _simulate(0, 20261220) and ok   # A: 纯自然世界
	ok = _simulate(1, 424242) and ok     # B: 采药修士（不猎妖）
	ok = _simulate(2, 31337) and ok      # C: 猎人修士（采药 + 定期猎妖兽）
	quit(0 if ok else 1)


func _simulate(player_mode: int, seed: int) -> bool:
	var tags := [
		"纯自然世界（无修士扰动）",
		"采药修士（80 年一轮回 · 不猎妖）",
		"猎人修士（80 年一轮回 · 定期猎妖）",
	]
	var tag: String = tags[player_mode]
	print("")
	print("=== 末法稳态实测 · %s · 蕴藏 3000 开局即枯竭 · %d 窗 × %d 步（%d 游戏年） ===" % [
		tag, WINDOWS, WIN_STEPS, int(WINDOWS * WIN_STEPS * STEP / 12.0),
	])
	rng.seed = seed
	var region = RegionScript.new()
	region.realms = REALMS
	region.rng = rng
	region.reset(450000.0, 500000.0, 120.0, 0, 3000.0)

	# 玩家代理（B/C 组）：炼气修士，10 灵气/息采集，寿 80 年坐化全额归还，偶尔挖矿炼灵石
	# C 组额外每 90 息猎一头妖兽（与妖兽生发节奏同量级——激活妖兽林循环）
	var p_qi := 0.0
	var p_inv := 0.0
	var p_age := 16.0
	var p_stones := 0
	var dig_cd := 0.0
	var hunt_cd := 0.0

	var err_max := 0.0
	var window := 0
	var c_min := 9.9
	var c_max := -0.1
	var c_sum := 0.0
	var pop_sum := 0.0
	var env_sum := 0.0
	var plant_sum := 0.0
	var beast_sum := 0.0
	var npc_sum := 0.0
	var gran_sum := 0.0
	var d0: int = region.deaths
	var s0: int = region.spawns
	var m0: int = region.stones_minted
	var b0: int = region.stones_burned
	var total := float(WINDOWS * WIN_STEPS)

	for i in int(total):
		region.step(STEP, Callable(), p_stones)
		if player_mode >= 1:
			p_qi += region.drain_plants(10.0 * STEP)
			p_age += STEP / 12.0
			dig_cd = maxf(dig_cd - STEP, 0.0)
			if dig_cd <= 0.0 and rng.randf() < 0.02:
				var got: int = region.dig_stones(5)
				if got > 0:
					p_stones += got
					dig_cd = 30.0
			if p_stones >= 20 and rng.randf() < 0.01:
				p_stones -= 10
				p_qi += region.absorb_stones(10, "玩家")
			if player_mode >= 2:
				hunt_cd = maxf(hunt_cd - STEP, 0.0)
				if hunt_cd <= 0.0:
					var got_b: float = region.hunt_weakest_beast()
					if got_b > 0.0:
						p_qi += got_b
						hunt_cd = 90.0
			if p_age >= 80.0:
				region.deposit(p_qi + p_inv, "玩家")
				p_qi = 0.0
				p_inv = 0.0
				p_age = 16.0
		var err: float = maxf(
			absf(region.ledger_error(p_qi, p_inv, p_stones)),
			absf(region.fixed_supply_error(p_qi, p_inv, p_stones)),
		)
		err_max = maxf(err_max, err)

		var c: float = region.concentration()
		c_min = minf(c_min, c)
		c_max = maxf(c_max, c)
		c_sum += c
		pop_sum += region.npcs.size()
		env_sum += region.env
		plant_sum += region.total_plant_qi()
		for b in region.beasts:
			beast_sum += float(b["qi"])
		for n in region.npcs:
			npc_sum += float(n["qi"]) + float(n["invested"])
		gran_sum += region.granary_qi

		if (i + 1) % WIN_STEPS == 0:
			window += 1
			var n_: float = float(WIN_STEPS)
			print("  窗%d: 浓度 %.3f~%.3f（均 %.3f）· 村均 %.1f 人 · 环境均 %s · 灵植均 %s · 妖兽均 %s · 村民持有均 %s · 粮仓均 %s" % [
				window, c_min, c_max, c_sum / n_, pop_sum / n_,
				region.fmt(env_sum / n_), region.fmt(plant_sum / n_), region.fmt(beast_sum / n_),
				region.fmt(npc_sum / n_), region.fmt(gran_sum / n_),
			])
			print("        灵石：坊市 %d · 矿 %d · 玩家 %d（本窗凝 %d · 炼 %d）· 本窗觉醒 %d · 坐化 %d" % [
				region.stones_market, region.mine_stock, p_stones,
				region.stones_minted - m0, region.stones_burned - b0,
				region.spawns - s0, region.deaths - d0,
			])
			c_min = 9.9
			c_max = -0.1
			c_sum = 0.0
			pop_sum = 0.0
			env_sum = 0.0
			plant_sum = 0.0
			beast_sum = 0.0
			npc_sum = 0.0
			gran_sum = 0.0
			d0 = region.deaths
			s0 = region.spawns
			m0 = region.stones_minted
			b0 = region.stones_burned

	print("  账本最大误差: ", err_max)
	var ok := err_max < 0.001
	if not ok:
		print("  FAIL: 账本漂移")
	return ok
