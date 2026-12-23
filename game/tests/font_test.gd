extends SceneTree

func _init() -> void:
	var font = load("res://assets/fonts/NotoSerifSC.ttf")
	var missing := -1
	if font != null:
		missing = 0
		var chars := ["修", "仙", "录", "灵", "气", "突", "破", "转", "世", "渡", "劫"]
		for c in chars:
			if not font.has_char(c.unicode_at(0)):
				missing += 1
		print("font loaded: ", font.get_font_name())
		print("CJK glyph check: %d/%d missing" % [missing, chars.size()])
	var code := 0
	if missing != 0:
		code = 1
		print("FONT FAIL")
	quit(code)
