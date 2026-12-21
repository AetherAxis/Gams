extends SceneTree
## 对账演示：走账 vs 黑账（验证不是口头保证）
## 用法：godot --headless --path . --script tests/audit_demo.gd

const RegionScript := preload("res://region.gd")


func _init() -> void:
	var rng := RandomNumberGenerator.new()
	rng.seed = 7
	var region = RegionScript.new()
	region.realms = []
	region.rng = rng
	region.reset(450000.0, 500000.0, 120.0, 0, 3000.0)

	var p_qi := 0.0
	print("=== 对账演示（总盘子 %s，账面基准已钉死） ===" % region.fmt(region.total))

	# 1) 正常转账：环境 → 玩家（走 draw 入口）
	p_qi += region.draw(500.0, "玩家")
	print("[走账] 环境转给玩家 500：")
	print("   流量误差 = ", region.ledger_error(p_qi, 0.0, 0),
		"  总量误差 = ", region.fixed_supply_error(p_qi, 0.0, 0))

	# 2) 玩家坐化：全额归还（走 deposit 入口）
	region.deposit(p_qi, "玩家")
	p_qi = 0.0
	print("[走账] 玩家坐化归还 500：")
	print("   流量误差 = ", region.ledger_error(0.0, 0.0, 0),
		"  总量误差 = ", region.fixed_supply_error(0.0, 0.0, 0))

	# 3) 黑账：凭空给玩家 100 灵气（不走任何入口）
	p_qi += 100.0
	print("[黑账] 凭空捏 100 灵气塞给玩家：")
	print("   流量误差 = ", region.ledger_error(p_qi, 0.0, 0),
		"  总量误差 = ", region.fixed_supply_error(p_qi, 0.0, 0))

	# 4) 黑账之二：直接改坊市库存（不转账）
	region.stones_market += 5
	print("[黑账] 直接改坊市库存 +5 枚灵石：")
	print("   流量误差 = ", region.ledger_error(0.0, 0.0, 0),
		"  总量误差 = ", region.fixed_supply_error(0.0, 0.0, 0))

	print("=== 账本流水（每笔转账留痕） ===")
	for j in region.journal:
		print("   ", j)
	quit(0)
