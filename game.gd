extends Control
## 《修仙录》 —— 放置挂机修仙
## 核心循环：采集灵植炼化灵气 → 灵气圆满 → 尝试突破 → 增寿延年 → 金丹圆满即人间至境
## v1.1：历练奇遇事件、丹药库存、临时状态
## v2.0：守恒天地经济——新手村灵气有限，修士共享地脉，坐化反哺天地
## v3.1：铁律生效——修士无一例外不直接引天地灵气，一切灵气经载体转化
## v11：三境三区——人的境界只到金丹（炼气→筑基→金丹，三区各送一境），无飞升
##
## 经济总账（见 region.gd）：
##   环境灵气 + 修士持有（灵气+已炼修为） + 离开本地的灵气 == 初始灵气 + 灵脉累计产出
## 玩家的一切灵气进出都走 reg().draw / deposit，账目闭合。此界灵气永不变：
## 坐化归还天地；金丹圆满者安享清福，寿尽同样坐化归尘。

# ---------- 配色 ----------
const GOLD := Color(0.92, 0.81, 0.57)
const RED := Color(0.90, 0.48, 0.45)
const TEAL := Color(0.42, 0.83, 0.78)
const DIM := Color(0.62, 0.65, 0.70)
const INK := Color(0.86, 0.88, 0.90)

# ---------- 新手村（起始天地） ----------
# 经济容量核算：灵脉 120/息 ≈ 村中修士（5-8 人，约 50/息）+ 一名中低境界修士；
# 高境界修士的吐纳远超灵脉，会把环境灵气抽稀——这正是「此地已养不起你」的信号。
# ---------- 三级天地（村 → 镇 → 市）：云都市一郡的三个层级，从属而非并列 ----------
# 全图 1045 万 = 一个市（云都市）总灵气 = 村 10 万 + 镇 100 万 + 市 935 万
# 一个市（云都市）即一个郡：镇下辖很多村、市下辖很多镇——村税于镇、镇税于市，资源层层涌向郡治
# 当前只呈现一个村、一个镇、一个市（各为其层级的代表，余者同构省略、不入此账）；市之 935 万，便是省略处亿万年上贡的沉淀
# 初始流通 45 万 = 村 4 万 + 镇 11 万 + 市 30 万；蕴藏 1000 万 = 6 万 + 89 万 + 905 万
# 灵气随修士之身、商队之货与贡赋自下而上流动（人才上行、原料上行、税赋上行）；小盘困不住大道，末法自村向上蔓延
const TOTAL_SUPPLY := 10450000.0
const AREAS: Array = [
	{
		"name": "青禾村", "market": "老槐树集市", "desc": "临江镇下辖数十村之一（余村从略）",
		"env": 40000.0, "e_max": 50000.0, "vein": 40.0, "reserve": 60000.0,
		"pop": 0, "cap_realm": 1, "realm_need": 0, "beasts": 2, "mine": true,
		"elders": [],
	},
	{
		"name": "临江镇", "market": "临江坊市", "desc": "云都市下辖诸镇之一（余镇从略），诸村之货所集",
		"env": 110000.0, "e_max": 130000.0, "vein": 120.0, "reserve": 890000.0,
		"pop": 2, "cap_realm": 2, "realm_need": 1, "beasts": 0, "mine": true,
		"elders": [[2, 0], [1, 0], [1, 1]],  # 一位金丹坐镇、两位筑基老修
	},
	{
		"name": "云都", "market": "云都大市", "desc": "云都市治，下辖诸镇（余者从略），全郡灵气所归",
		"env": 300000.0, "e_max": 500000.0, "vein": 120.0, "reserve": 9050000.0,
		"pop": 5, "pop_max": 20, "plant_max": 50, "cap_realm": 2, "realm_need": 2, "beasts": 0, "mine": false,
		"elders": [[2, 2], [2, 0], [2, 1]],  # 一位金丹老祖（后期圆满）、两位金丹——高阶修士涌向市
	},
]
# 云都之设（v11 三境三区）：地脉 120/息与镇同——云都之富在沉淀不在流速（蕴藏 905 万是亿万年上贡的死账）；
# cap_realm 2＝金丹即全郡之巅（无上级、不走）；人口 20 修士如云、灵田 50 株郡治规格——
# 三境封顶后顶部爬升消费消失，市 env 的接盘者是本地金丹生态的炼化吞吐（实验室 32 种子验证）。

# ---------- 境界体系 ----------
const REALMS: Array = [
	{
		"name": "炼气期",
		"stages": ["一层", "二层", "三层", "四层", "五层", "六层", "七层", "八层", "九层"],
		"base": 160.0, "rate": 10.0, "chance": 0.92, "bonus_life": 0.0,
		"gongfa": "吐纳诀", "gongfa_mult": 1.0,
	},
	{
		"name": "筑基期",
		"stages": ["初期", "中期", "后期"],
		"base": 1900.0, "rate": 20.0, "chance": 0.85, "bonus_life": 40.0,
		"gongfa": "聚灵诀", "gongfa_mult": 1.6,
	},
	{
		"name": "金丹期",
		"stages": ["初期", "中期", "后期"],
		"base": 7600.0, "rate": 40.0, "chance": 0.75, "bonus_life": 60.0,
		"gongfa": "金丹九转功", "gongfa_mult": 2.4,
	},
]
# 三境三区（v11）：人的境界只到金丹——村容炼气出筑基、镇容筑基出金丹、市即金丹之巅。
# 金丹圆满即人间至境：再无更高境界可破，寿尽坐化、转世重修是唯一出口（无飞升）。

# ---------- 大境界突破：黄金窗口 + 限次 + 冷却（合并自沙盘验证设计） ----------
# 灵气攒够只是入场券；窗口内正常成功率，窗口前 ×0.1（火候未到），
# 窗口后按 exp(-(age-w1)/tau) 衰减；一生限 N 次，失败冷却数年。
const REALM_UP := [
	{},
	{"from": 22.0, "to": 80.0, "chance": 0.60, "tau": 25.0, "tries": 5, "cd_years": 3.0},   # →筑基
	{"from": 45.0, "to": 140.0, "chance": 0.45, "tau": 40.0, "tries": 3, "cd_years": 5.0},  # →金丹
]

# 境界定寿元（三境止：金丹即人间至境，寿三百载）
const REALM_LIFE := [80.0, 200.0, 300.0]

# ---------- 灵根（转世时随机） ----------
const ROOTS: Array = [
	{"name": "伪根", "mult": 0.5, "weight": 30},
	{"name": "凡品灵根", "mult": 1.0, "weight": 34},
	{"name": "地品灵根", "mult": 1.5, "weight": 22},
	{"name": "天品灵根", "mult": 2.2, "weight": 11},
	{"name": "混沌灵根", "mult": 3.5, "weight": 3},
]

# ---------- 历练奇遇事件 ----------
# qi_pct: 灵气增减（当前需求百分比，实际从地脉抽取/归还）；life: 寿元（年）
# pills: 回气丹（服下时才从地脉牵引灵气）；buff: [倍率, 持续秒, 名称]；cd_add: 额外冷却
const EVENTS: Array = [
	{
		"title": "古战场遗宝",
		"text": "你行至一处古修士陨落之地，断剑残碑间剑意游走，隐隐嗡鸣。",
		"options": [
			{"label": "入内仔细搜寻（机缘与凶险并存）", "outcomes": [
				{"weight": 70, "text": "你寻得一枚储物残袋，内有丹药与灵石之气", "qi_pct": 0.2, "pills": 1},
				{"weight": 30, "text": "一道残存剑气掠过你的手臂", "qi_pct": -0.1, "buff": [0.7, 60.0, "剑气伤"]},
			]},
			{"label": "碑前叩首，谨慎离开", "outcomes": [
				{"weight": 100, "text": "你心念通达，剑意未侵", "qi_pct": 0.05},
			]},
		],
	},
	{
		"title": "山涧灵泉",
		"text": "山涧深处，一泓灵泉泛着微光，泉底隐见气泡上浮。",
		"options": [
			{"label": "泉边打坐，引泉入体（大补）", "outcomes": [
				{"weight": 100, "text": "灵泉入体，气脉舒张", "qi_pct": 0.25, "buff": [1.5, 120.0, "灵泉润体"]},
			]},
			{"label": "取一壶泉水，留作炼丹", "outcomes": [
				{"weight": 100, "text": "你以泉水炼出两枚上好的回气丹", "pills": 2},
			]},
		],
	},
	{
		"title": "妖兽拦路",
		"text": "一头浑身黑鳞的妖兽盘踞山道，双目如炬，正盯着你。",
		"options": [
			{"label": "拔剑与之一战（凶险）", "outcomes": [
				{"weight": 60, "text": "你剑落妖啸，妖兽负伤遁走", "qi_pct": 0.3},
				{"weight": 40, "text": "你被兽爪扫中，负伤而退", "qi_pct": -0.15, "buff": [0.7, 60.0, "兽爪之伤"]},
			]},
			{"label": "绕行十里，避其锋芒", "outcomes": [
				{"weight": 100, "text": "你多行了半日山路，却也平安", "qi_pct": 0.05, "cd_add": 15.0},
			]},
		],
	},
	{
		"title": "游方道人",
		"text": "一位游方道人拦住你去路：「小友，可愿与老道论上一论？」",
		"options": [
			{"label": "盘坐论道三日", "outcomes": [
				{"weight": 70, "text": "道人抚须而笑，你若有所悟", "qi_pct": 0.15},
				{"weight": 30, "text": "论至玄处，道人袖中飞出一道灵光没入你眉心", "qi_pct": 0.15, "life": 3},
			]},
			{"label": "请道人为你相面", "outcomes": [
				{"weight": 50, "text": "「骨相清奇，寿数绵长。」", "life": 5},
				{"weight": 50, "text": "「嗯……尘缘未了。」道人摇头而去", "qi_pct": 0.05},
			]},
		],
	},
	{
		"title": "无名坟冢",
		"text": "荒野孤坟，碑文风化难辨。夜里路过，隐闻坟中剑鸣。",
		"options": [
			{"label": "坟前叩首，添土三捧", "outcomes": [
				{"weight": 80, "text": "剑鸣渐息，一缕剑意没入你体内", "qi_pct": 0.1, "buff": [1.2, 300.0, "剑意淬体"]},
				{"weight": 20, "text": "坟中传出一声轻叹，你悟得一段残诀", "qi_pct": 0.35},
			]},
			{"label": "掘开坟冢，取其遗物（大不敬）", "outcomes": [
				{"weight": 60, "text": "你得了殉葬的玉匣，灵气充盈", "qi_pct": 0.35},
				{"weight": 40, "text": "怨气缠身，连日修为不振", "buff": [0.5, 90.0, "怨气缠身"]},
			]},
		],
	},
	{
		"title": "坊市药翁",
		"text": "凡人坊市里，一位药翁认出了你的修士打扮，低声向你招手。",
		"cond": "market",
		"options": [
			{"label": "以 3 枚灵石换他三枚回气丹", "outcomes": [
				{"weight": 100, "text": "药翁收了灵石，递来三枚回气丹", "stones": -3, "pills": 3},
			]},
			{"label": "摇摇头，匆匆离去", "outcomes": [
				{"weight": 100, "text": "你避开了一场是非", "qi_pct": 0.05},
			]},
		],
	},
	{
		"title": "雷雨夜",
		"text": "暴雨倾盆，惊雷滚滚。天地灵气在雷光中躁动不安。",
		"options": [
			{"label": "立于雷下，以雷炼体（大凶大机）", "outcomes": [
				{"weight": 55, "text": "一道雷光入体，气海翻涌，大有精进", "qi_pct": 0.4, "buff": [1.5, 90.0, "雷体初成"]},
				{"weight": 45, "text": "你被雷火燎伤，狼狈避雨", "qi_pct": -0.2, "buff": [0.6, 90.0, "雷火之伤"]},
			]},
			{"label": "寻山洞避雨，静待天晴", "outcomes": [
				{"weight": 100, "text": "雨过天青，你安然无恙", "qi_pct": 0.08},
			]},
		],
	},
	{
		"title": "镜湖问心",
		"text": "湖平如镜。你俯身掬水，水中倒影却先你一步抬起了头。",
		"options": [
			{"label": "与镜像论剑（问心）", "outcomes": [
				{"weight": 50, "text": "镜像含笑消散，你心境圆融，气海大涨", "qi_pct": 0.4},
				{"weight": 50, "text": "你败于镜像之手，道心蒙尘", "qi_pct": -0.05, "buff": [0.6, 120.0, "心境蒙尘"]},
			]},
			{"label": "转身离去，不照此镜", "outcomes": [
				{"weight": 100, "text": "湖面涟漪散尽，你心境如常", "qi_pct": 0.08},
			]},
		],
	},
	{
		"title": "灵田采药",
		"text": "山野间一片灵田，几株灵草吞吐着灵气，年份深浅不一。",
		"cond": "plant",
		"options": [
			{"label": "择蕴灵最足的一株，连根采下炼化", "outcomes": [
				{"weight": 100, "text": "你盘膝炼化灵草，草木精气尽数入体", "harvest": true},
			]},
			{"label": "留药田三分生机，空手离去", "outcomes": [
				{"weight": 100, "text": "灵草继续生长，来日方长", "qi_pct": 0.03},
			]},
		],
	},
	{
		"title": "妖兽现踪",
		"text": "田垄尽头，一头吸饱了灵气的妖兽卧在阴影里，鳞光幽幽。",
		"cond": "beast",
		"options": [
			{"label": "猎杀它，取其一身精气（凶险）", "outcomes": [
				{"weight": 60, "text": "你祭出法诀，妖兽哀鸣倒地", "hunt": true, "pills": 1},
				{"weight": 40, "text": "妖兽反扑，你负伤退走", "qi_pct": -0.08, "buff": [0.75, 60.0, "兽爪之伤"]},
			]},
			{"label": "绕道而行，不惹此獠", "outcomes": [
				{"weight": 100, "text": "你悄悄退开，妖兽依旧吞吐着灵气", "qi_pct": 0.03},
			]},
		],
	},
	{
		"title": "黑市丹商",
		"text": "坊市后的暗巷里，一名蒙面丹商掀开木匣，低声道：「上品回气丹，三枚只要 5 灵石。」",
		"cond": "market",
		"options": [
			{"label": "付 5 枚灵石买三枚回气丹（来路不明）", "outcomes": [
				{"weight": 70, "text": "丹药成色十足，比坊市便宜两成", "stones": -5, "pills": 3},
				{"weight": 30, "text": "药是假货！你强忍呕意吞了下去", "stones": -5, "buff": [0.8, 60.0, "假药之弊"]},
			]},
			{"label": "来路不明，不碰为妙", "outcomes": [
				{"weight": 100, "text": "你退出暗巷", "qi_pct": 0.03},
			]},
		],
	},
	{
		"title": "收药商队",
		"text": "一支商队停在田边，管事拱手：「贵村的灵草药气十足，我们愿加价两成收购。」",
		"cond": "plant_market",
		"options": [
			{"label": "售予五株灵草（加价两成）", "outcomes": [
				{"weight": 100, "text": "银货两讫", "caravan_sell": 5},
			]},
			{"label": "婉拒商队", "outcomes": [
				{"weight": 100, "text": "管事遗憾而去", "qi_pct": 0.03},
			]},
		],
	},
]

# ---------- 闲笔（每年小概率触发） ----------
const FLAVORS: Array = [
	"山中无甲子，你枯坐又是一年。",
	"你感应到远处有灵禽长鸣，心神微动。",
	"一株无名灵草在洞府外悄然抽芽。",
	"你吐纳周天，隐约摸到了一丝门槛。",
	"夜观星象，紫微垣亮度如常。",
	"山下凡人换了新的王朝年号。",
	"你服气辟谷，尘俗烟火气又淡了几分。",
	"一只小狐在洞口蹲了半宿，走了。",
	"灵气如雾，缠绵掌心又散去。",
	"你梦见一口古井，井中有星。",
	"同门师侄来讨教，你指点三句便闭关。",
	"指尖过处，薄尘簌簌而落。",
	"今日灵气格外活泼，修炼顺畅。",
]

# ---------- 参数 ----------
const LAYER_GROWTH := 1.35      # 同境界内逐层需求增长
const YEAR_SECONDS := 12.0      # 现实 12 秒 = 游戏内 1 年
const MEDITATE_SECONDS := 5.0   # 采药炼化一次 = 5 息采集量
const PILL_COOLDOWN := 60.0     # 回气丹冷却（息）
const PILL_SECONDS := 60.0      # 回气丹：药力催发，一息采得六十息之药
const ADVENTURE_COOLDOWN := 30.0  # 历练冷却（息）
const DIG_COOLDOWN := 30.0       # 挖矿冷却（息）——挖矿与采药同为一桩劳作
const DIG_BATCH := 5             # 一镐头最多挖几枚

# ---------- 坊市货价（灵石计） ----------
const SHOP_PILL_COST := 2      # 回气丹
const SHOP_HEAL_COST := 5      # 疗伤散：清除减益状态
const SHOP_LIFE_COST := 20     # 续命丹：+5 年寿元（每世限购）
const SHOP_LIFE_MAX := 6
const SHOP_LIFE_YEARS := 5.0
const SHOP_ROOT_COST := 60     # 洗髓丹：重掷灵根
const OFFLINE_CAP := 7200.0     # 离线收益上限（2 小时）
const OFFLINE_RATIO := 0.5      # 离线效率
const SAVE_PATH := "user://save.json"
const SAVE_VERSION := 9  # v9：从属天地（人才上行·商路上行·产业分工；v8- 旧档结构平迁）

var rng := RandomNumberGenerator.new()

# ---------- 玩家状态 ----------
var realm_idx := 0
var stage := 0
var qi := 0.0
var invested := 0.0    # 已炼入修为的灵气（坐化时归还天地）
var age := 16.0
var lifespan := 80.0
var root_idx := 0
var pill_cd := 0.0
var alive := true
var ascended := false
var play_seconds := 0.0
var total_breaks := 0
var total_fails := 0
var _ui_accum := 0.0
var _save_accum := 0.0

# v1.1 历练系统
var pill_count := 1
var buff_mult := 1.0
var buff_seconds := 0.0
var buff_name := ""
var adventure_cd := 0.0
var event_active := false
var current_event: Dictionary = {}

# v2.0 世界
var regions: Array = []              # 三方天地（村/镇/市）：各自独立子账，全图加总 == 1045 万
var area_idx := 0                    # 修士当前所在区域（灵气不出本区，唯修士可携）
var area_unlocked: Array = [true, false, false]  # 区域解锁（境界触发：筑基启程往镇，金丹入云都）
var _last_band := ""

# v2.3 坊市
var stone_count := 0        # 灵石（每枚封灵 100——实物货币，你持有）
var market_active := false
var market_life_bought := 0 # 本世续命丹已购
var dig_cd := 0.0           # 挖矿冷却

# v3.0 大境界窗口（索引=目标境界；1=筑基…2=金丹；金丹之上无境——圆满即人间至境）
var realm_tries: Array = [0, 0, 0, 0, 0, 0, 0]
var realm_lock_age := 0.0   # 下次可尝试大境界突破的年龄（冷却）

# v10 河对岸（玩家产业·六回故事链）：0 未分地 → 1 已分地 → 2 开荒见泉 → 3 引水成田
#   → 4 带籽宝鱼入潭（鱼稻共生运转）→ 5 灵牛入栏（旱地改土，产物留白）
# 数值与机制见 region.gd 坑田段（实验室 QiCycle·FishRiceField 同源镜像）；
# 转世保留产业（田是身外之物，却传得下去——与灵石同理）
var river_stage := 0
var river_timer := 0.0   # 开荒耗时（第二回：整了小半年方见泉眼）

# ---------- UI 引用 ----------
@onready var realm_label: Label = %RealmLabel
@onready var age_label: Label = %AgeLabel
@onready var root_label: Label = %RootLabel
@onready var gongfa_label: Label = %GongfaLabel
@onready var rate_label: Label = %RateLabel
@onready var buff_label: Label = %BuffLabel
@onready var vein_label: Label = %VeinLabel
@onready var reserve_label: Label = %ReserveLabel
@onready var qi_bar: ProgressBar = %QiBar
@onready var qi_text: Label = %QiText
@onready var meditate_btn: Button = %MeditateButton
@onready var break_btn: Button = %BreakButton
@onready var adventure_btn: Button = %AdventureButton
@onready var mine_btn: Button = %MineButton
@onready var pill_btn: Button = %PillButton
@onready var log_rich: RichTextLabel = %LogRich
@onready var overlay: Control = %OverlayRoot
@onready var overlay_title: Label = %OverlayTitle
@onready var overlay_text: Label = %OverlayText
@onready var overlay_btn: Button = %OverlayButton
@onready var event_root: Control = %EventRoot
@onready var event_title: Label = %EventTitle
@onready var event_text: Label = %EventText
@onready var event_options: VBoxContainer = %EventOptions
@onready var event_template: Button = %EventOptionTemplate
@onready var market_btn: Button = %MarketButton
@onready var stone_label: Label = %StoneLabel
@onready var window_label: Label = %WindowLabel
@onready var wild_label: Label = %WildLabel
@onready var market_root: Control = %MarketRoot
@onready var market_quote: Label = %MarketQuote
@onready var market_stones: Label = %MarketStones
@onready var sell_small_btn: Button = %SellSmallButton
@onready var sell_big_btn: Button = %SellBigButton
@onready var buy_small_btn: Button = %BuySmallButton
@onready var buy_big_btn: Button = %BuyBigButton
@onready var shop_pill_btn: Button = %ShopPillButton
@onready var shop_heal_btn: Button = %ShopHealButton
@onready var shop_life_btn: Button = %ShopLifeButton
@onready var shop_root_btn: Button = %ShopRootButton
@onready var market_title: Label = %MarketTitle
@onready var area_label: Label = %AreaLabel
@onready var area_btns: Array = [%AreaButton0, %AreaButton1, %AreaButton2]
@onready var market_close_btn: Button = %MarketCloseButton
@onready var river_btn: Button = %RiverButton
@onready var paddy_label: Label = %PaddyLabel


## 当前所在区域的账本（村/镇/市三方天地，玩家操作只作用于脚下这片地）
func reg() -> Region:
	return regions[area_idx]


func _ready() -> void:
	rng.randomize()
	# 三方天地各自立账（同一 rng 流：一证万物）；从属接线——镇的货源自村，市的货源自镇
	regions.clear()
	for i in AREAS.size():
		var r := Region.new()
		r.realms = REALMS
		r.rng = rng
		r.cap_realm = int(AREAS[i]["cap_realm"])
		r.area_name = str(AREAS[i]["name"])
		r.beast_max = int(AREAS[i]["beasts"])
		r.has_mine = bool(AREAS[i]["mine"])
		# 规模每区一值（v11）：村是小庙（缺省 8 人 12 株），郡治修士如云、药市千畦
		r.pop_max = int(AREAS[i].get("pop_max", Region.MAX_POP))
		r.plant_max = int(AREAS[i].get("plant_max", Region.PLANT_MAX))
		if i > 0:
			r.child = regions[i - 1]
			regions[i - 1].parent = r
		regions.append(r)

	meditate_btn.pressed.connect(_on_meditate)
	break_btn.pressed.connect(_on_breakthrough)
	pill_btn.pressed.connect(_on_pill)
	adventure_btn.pressed.connect(_on_adventure)
	mine_btn.pressed.connect(_on_dig)
	river_btn.pressed.connect(_on_river)
	overlay_btn.pressed.connect(_on_rebirth)
	market_btn.pressed.connect(_open_market)
	market_close_btn.pressed.connect(_close_market)
	for i in area_btns.size():
		area_btns[i].pressed.connect(_goto_area.bind(i))
	sell_small_btn.pressed.connect(_do_sell_plants.bind(1))
	sell_big_btn.pressed.connect(_do_sell_plants.bind(5))
	buy_small_btn.pressed.connect(_do_absorb_stones.bind(10))
	buy_big_btn.pressed.connect(_do_absorb_stones.bind(50))
	shop_pill_btn.pressed.connect(_shop_pill)
	shop_heal_btn.pressed.connect(_shop_heal)
	shop_life_btn.pressed.connect(_shop_life)
	shop_root_btn.pressed.connect(_shop_root)
	get_tree().root.close_requested.connect(func() -> void:
		if alive and not ascended:
			_save_game()
	)

	if FileAccess.file_exists(SAVE_PATH) and _load_game():
		event_active = false
		event_root.visible = false
		market_active = false
		market_root.visible = false
		if not alive or ascended:
			_show_end_state()
		else:
			_log("道友闭关归来，道基如初。", DIM)
		_refresh_all()
	else:
		new_run()

	var args := OS.get_cmdline_args()
	if "--test-economy" in args:
		var ok := _run_economy_test(20000, 20261218, false)
		ok = _run_economy_test(20000, 424242, true) and ok
		ok = _run_economy_test(8000, 31337, false, 5000.0, false, 0) and ok  # 末法模拟：零和无市场输血，不要求筑基
		get_tree().quit(0 if ok else 1)
		return
	if "--test-save" in args:
		_run_self_test()
		return
	if "--shot" in args:
		qi = qi_needed() * 0.62
		_refresh_all()
		await get_tree().create_timer(0.8).timeout
		var img := get_viewport().get_texture().get_image()
		img.save_png("/tmp/xiuxian_shot.png")
		_on_adventure()
		await get_tree().create_timer(0.8).timeout
		var img2 := get_viewport().get_texture().get_image()
		img2.save_png("/tmp/xiuxian_event.png")
		print("shots: /tmp/xiuxian_shot.png /tmp/xiuxian_event.png")
		get_tree().quit()


# ================== 主循环 ==================

func _process(delta: float) -> void:
	if not alive or ascended or event_active or market_active:
		return
	play_seconds += delta

	# 天地演化（灵脉、村中修士、生老病死）——全图三方天地同时运转；
	# 只有脚下这片地的动静入日志（他乡之事，闭关不闻）
	for i in regions.size():
		regions[i].step(delta, Callable(self, "_village_log") if i == area_idx else Callable(), stone_count if i == area_idx else 0)
	# 河对岸坑田演化（玩家产业——人在他乡，鱼照吃稻照长；收割入坑田粮仓待取）
	var paddy_gain: float = regions[0].paddy_step(delta)
	if paddy_gain > 0.0:
		_log("【秋收】河对岸坑田又熟一季：稻谷与宝鱼合计 %s 灵气入了坑田粮仓，回村自取。" % fmt(paddy_gain), GOLD)
	# 玩家回村自动取粮（灵气不出本区——货物不出村，人回来背）
	if area_idx == 0:
		var store: float = reg().paddy_take_store()
		if store > 0.0:
			qi += store
			_log("你自坑田粮仓取回秋收：%s 灵气（稻香鱼肥，一年的活计没白费）。" % fmt(store), TEAL)
	# 开荒耗时（第二回：整了小半年，锄头磕空方见泉眼）
	if river_stage == 1 and river_timer > 0.0:
		river_timer = maxf(river_timer - delta, 0.0)
		if river_timer == 0.0:
			river_stage = 2
			_log("【第二回·开荒见泉】整到洼地那日，锄头磕在石上，「咚」的一声空响——撬开石板，一股清灵之气涌上来：泉眼！那片「略显有用」的湿地，原来是一眼灵泉渗出来的。水从岩缝里冒，四季不涸，荒地一夜变活地。", GOLD)
			_save_game()

	# 玩家采集：从灵植被上割取（铁律：修士不直接引天地灵气）
	var need := qi_needed()
	if qi < need:
		var want: float = minf(qi_rate() * delta, need - qi)
		qi += reg().drain_plants(want)

	var year_before := int(age)
	age += delta / YEAR_SECONDS
	if int(age) > year_before and rng.randf() < 0.12:
		_log(FLAVORS[rng.randi_range(0, FLAVORS.size() - 1)], DIM)

	if age >= lifespan:
		_die()
		return

	pill_cd = maxf(pill_cd - delta, 0.0)
	adventure_cd = maxf(adventure_cd - delta, 0.0)
	dig_cd = maxf(dig_cd - delta, 0.0)

	if buff_seconds > 0.0:
		buff_seconds = maxf(buff_seconds - delta, 0.0)
		if buff_seconds == 0.0:
			var expired_name := buff_name
			buff_mult = 1.0
			buff_name = ""
			_log("状态「%s」已然消退。" % expired_name, DIM)

	_ui_accum += delta
	if _ui_accum >= 0.2:
		_ui_accum = 0.0
		_refresh_all()
	_save_accum += delta
	if _save_accum >= 10.0:
		_save_accum = 0.0
		_save_game()


# ================== 数值 ==================

## 采集效率 = 境界 × 功法 × 灵根 × 状态（v3.1：不再直接引地脉，
## 地脉浓度经由灵植生长间接起作用）
func qi_rate() -> float:
	var buff := buff_mult if buff_seconds > 0.0 else 1.0
	return float(REALMS[realm_idx]["rate"]) * float(REALMS[realm_idx]["gongfa_mult"]) \
		* float(ROOTS[root_idx]["mult"]) * buff


func qi_needed() -> float:
	return float(REALMS[realm_idx]["base"]) * pow(LAYER_GROWTH, stage)


func fmt(x: float) -> String:
	if x < 10000.0:
		return str(roundi(x))
	if x < 100000000.0:
		var v := x / 10000.0
		if v < 10.0:
			return "%.2f万" % v
		return "%.1f万" % v
	if x < 1000000000000.0:
		var w := x / 100000000.0
		if w < 10.0:
			return "%.2f亿" % w
		return "%.1f亿" % w
	return "%.2f兆" % (x / 1000000000000.0)


func _fmt_time(sec: float) -> String:
	var mins := int(sec) / 60
	if mins < 60:
		return "%d 分钟" % mins
	return "%d 小时 %d 分" % [mins / 60, mins % 60]


# ================== 玩家操作 ==================

func _on_meditate() -> void:
	if not alive or ascended or event_active or market_active:
		return
	var need := qi_needed()
	if qi < need:
		var want: float = minf(qi_rate() * MEDITATE_SECONDS, need - qi)
		qi += reg().drain_plants(want)
	_refresh_all()


func _on_pill() -> void:
	if not alive or ascended or event_active or pill_cd > 0.0 or pill_count <= 0:
		return
	# 丹药是药引：药力催发，从田间灵植被上疾采六十息之药（无药可引则不消耗）
	var got: float = reg().drain_plants(qi_rate() * PILL_SECONDS)
	if got < 1.0:
		_log("田中无药可引，药力无处着落。", DIM)
		return
	pill_count -= 1
	pill_cd = PILL_COOLDOWN
	qi += got
	_log("你服下一枚回气丹，药力催发，疾采田间灵草（+%s，余 %d 枚）。" % [fmt(got), pill_count], TEAL)
	_refresh_all()


func _on_breakthrough() -> void:
	if not alive or ascended or event_active or market_active:
		return
	var need := qi_needed()
	if qi < need:
		return
	# 最后一个小层 = 大境界突破：走黄金窗口 + 限次 + 冷却
	if stage >= REALMS[realm_idx]["stages"].size() - 1:
		_try_realm_up(need)
		return
	if rng.randf() < float(REALMS[realm_idx]["chance"]):
		# 灵气炼入修为（仍属你所有，坐化归还天地）
		qi -= need
		invested += need
		total_breaks += 1
		stage += 1
		_log("【精进】修为精进：%s · %s。" % [
			REALMS[realm_idx]["name"],
			REALMS[realm_idx]["stages"][stage],
		], INK)
	else:
		total_fails += 1
		# 失败：四成灵气溃散，归还天地
		var lost: float = minf(need * 0.4, qi)
		qi -= lost
		reg().deposit(lost, "玩家")
		_log("【失败】气机紊乱，灵气溃散四成归于天地。莫急，道心为重。", RED)
	_refresh_all()
	_save_game()


## 大境界突破：窗口前×0.1，窗口内全额，窗口后指数衰减；一生限次，失败冷却
## 金丹圆满即人间至境（三境三区）：再无更高境界可破，唯寿尽坐化、转世重修
func _try_realm_up(need: float) -> void:
	if realm_idx >= REALMS.size() - 1:
		_log("【至境】金丹圆满——人间之巅，再无可破之境。此生大道已极，且享清福，待寿尽坐化、转世再来。", GOLD)
		return
	var target := realm_idx + 1
	var w: Dictionary = REALM_UP[mini(target, REALM_UP.size() - 1)]
	var t_name: String = REALMS[target]["name"]
	if realm_tries[mini(target, realm_tries.size() - 1)] >= int(w["tries"]):
		_log("【道途】此生「%s」之机已尽数用尽，唯有待来世。" % t_name, RED)
		return
	if age < realm_lock_age:
		_log("【道途】气机未复，尚需静养 %d 年。" % ceilf(realm_lock_age - age), DIM)
		return
	var eff: float = float(w["chance"])
	if age < float(w["from"]):
		eff *= 0.1
	elif age > float(w["to"]):
		eff *= exp(-(age - float(w["to"])) / float(w["tau"]))
	if rng.randf() < eff:
		qi -= need
		invested += need
		total_breaks += 1
		stage = 0
		realm_idx = target
		lifespan = maxf(lifespan, REALM_LIFE[realm_idx])
		_log("【破境】%s！天地灵气灌体，寿元上限至 %d 岁。" % [
			REALMS[realm_idx]["name"], roundi(REALM_LIFE[realm_idx]),
		], GOLD)
		_log("于神识深处习得功法《%s》（吐纳效率 ×%.1f）。" % [
			REALMS[realm_idx]["gongfa"],
			float(REALMS[realm_idx]["gongfa_mult"]),
		], TEAL)
		_sync_area_unlock()
	else:
		total_fails += 1
		realm_tries[mini(target, realm_tries.size() - 1)] += 1
		var lost: float = minf(need * 0.4, qi)
		qi -= lost
		reg().deposit(lost, "玩家")
		realm_lock_age = age + float(w["cd_years"])
		var left: int = int(w["tries"]) - realm_tries[mini(target, realm_tries.size() - 1)]
		_log("【破境失败】道基震荡，灵气溃散四成。此生之机余 %d 次，需静养 %d 年。" % [
			left, int(w["cd_years"]),
		], RED)
	_refresh_all()
	_save_game()


# ================== 三级地图：出行与解锁（村 → 镇 → 市） ==================

## 境界触发解锁：筑基功成，村中天地困不住你；金丹已成，一镇之地再无门径
func _sync_area_unlock() -> void:
	for i in AREAS.size():
		if not area_unlocked[i] and realm_idx >= int(AREAS[i]["realm_need"]):
			area_unlocked[i] = true
			if i == 1:
				_log("【启程】筑基功成，青禾村的薄田浅矿已困不住你的大道。听闻临江镇水陆通衢、金丹辈出——此地不修，此去镇上。", GOLD)
			elif i == 2:
				_log("【启程】金丹已成，临江镇的方寸坊市再无你求道之门。云都广厦万间、蕴藏千里——大道在市，此去云都。", GOLD)


## 出行：灵气不出本区，唯修士可携（qi/修为/灵石随身）
func _goto_area(i: int) -> void:
	if i == area_idx or i < 0 or i >= regions.size() or not area_unlocked[i]:
		return
	if not alive or ascended or event_active or market_active:
		return
	var from_name: String = AREAS[area_idx]["name"]
	area_idx = i
	if i == 0:
		_log("你回到下辖的青禾村。故田故矿依旧，只是村中修士见了你，皆执礼甚恭。", TEAL)
	elif i == 1:
		_log("你自 %s 入临江镇——村所属的镇集。镇下辖数十村（青禾村其一，余者从略），水陆码头，商队络绎，坊市吞吐下辖诸村之灵材。此地天地气象，又是一番格局。" % from_name, TEAL)
	else:
		_log("你自 %s 入云都——郡治所在，临江镇亦是其下辖。市下辖诸镇、镇下辖诸村（图上皆从略），村税于镇、镇税于市，全郡灵气与高阶修士尽汇于此。广厦万间，蕴藏千里。此地天地气象，又是一番格局。" % from_name, TEAL)
	_refresh_all()
	_save_game()


# ================== 挖矿（与采药同模型：世界养载体，修士来取） ==================

func _on_dig() -> void:
	if not alive or ascended or event_active or market_active or dig_cd > 0.0:
		return
	dig_cd = DIG_COOLDOWN
	var got: int = reg().dig_stones(DIG_BATCH)
	if got < 1:
		_log("矿里被挖空了，只有丁丁当当的凿石声——坊市的商队手脚真快。", DIM)
		_refresh_all()
		return
	stone_count += got
	_log("你在矿上挥镐，挖得灵石 %d 枚（矿中余 %d 枚，每枚封灵 %d）。" % [
		got, reg().mine_stock, int(reg().STONE_QI),
	], GOLD)
	_refresh_all()


# ================== 河对岸（玩家产业·六回故事链） ==================

## 河对岸六回：分地 → 开荒见泉 → 引水成田 → 带籽宝鱼 → 鱼稻共生（自动运转）→ 山上灵牛。
## 每回推进只走确定账（买鱼 3 枚灵石或渔翁白送——零随机），坑田机制与守恒账见 region.gd。
func _on_river() -> void:
	if not alive or ascended or event_active or market_active:
		return
	match river_stage:
		0:
			river_stage = 1
			_log("【第一回·分地】村长领你过河，指着密林边上一块巴掌大的荒地：「就这块。荆棘遍地、杂树丛生、石砾散布，能捡的早被人捡走了。就河边一小片湿地，勉强略显有用。爱要不要。」对岸望不见人家——密林遮挡，连村口炊烟都看不见。你搭了间小茅屋，住下了。", GOLD)
		1:
			if river_timer > 0.0:
				return
			river_timer = 60.0
			_log("你清荆棘、伐杂树、捡石砾，一锄一锄整地——这荒地，得整上些时日。", DIM)
		2:
			river_stage = 3
			regions[0].paddy = {
				"active": true, "fish": false, "rice_qi": 0.0, "fish_qi": 0.0,
				"time": 0.0, "seasons": 0, "cow": false, "dry_qi": 0.0,
				"store": 0.0, "harvest_total": 0.0,
			}
			_log("【第三回·引水成田】依泉凿潭，引沟灌田。潭边留瀑口，沟不封死；三块坑田的田埂各留缺口，浅水覆田，沟、潭、田连成一片。村人笑你：「田埂开缺口，不怕跑水？」你不答。泉眼涌灵 %s 灵气/息——自此坑田自立一账，稻熟自入粮仓，回村自取。" % fmt(regions[0].PADDY_SPRING), GOLD)
		3:
			river_stage = 4
			regions[0].paddy["fish"] = true
			if stone_count >= 3:
				stone_count -= 3
				regions[0].stones_to_market(3)
				_log("【第四回·机缘·带籽宝鱼】赶集那日，渔翁担里剩最后一条鱼，鱼腹滚圆——带籽的宝鱼。渔翁不识货，你以三枚灵石换得。携鱼归潭，次年开春，潭里鱼苗成群。", GOLD)
			else:
				_log("【第四回·机缘·带籽宝鱼】赶集那日，渔翁担里剩最后一条鱼，鱼腹滚圆——带籽的宝鱼。你囊中灵石不足，渔翁见你日日巡田护水、心诚志坚，摆摆手白送了你。携鱼归潭，次年开春，潭里鱼苗成群。", GOLD)
			_log("鱼粪肥田，稻株蕴灵上限翻倍（低品升中品）；宝鱼见穗就跃，季末吃去三成——灵气一缕不灭，全在鱼身。鱼稻共生，自此运转。", TEAL)
		4:
			river_stage = 5
			regions[0].paddy["cow"] = true
			_log("【第六回·机缘·山上灵牛】坑田成了秘密基地——密林遮挡，对岸不可见，无人知道你怎么发的家。你盯上后山：高山密林、妖兽出没，山腰一片石砾旱地。旱地无水，泉眼引不上山。山里却有灵牛——险中求得，牛拉灵粪，一车车驮上山坡，改土旱地。山的篇章，开了。", GOLD)
		5:
			_log("山上旱地改土中（灵粪沉淀 %s 灵气）——旱地种什么，且看来年。" % fmt(float(regions[0].paddy.get("dry_qi", 0.0))), DIM)
	_refresh_all()
	_save_game()


# ================== 历练奇遇 ==================

## 历练事件池：按条件筛出可用事件（灵田需有灵植，妖兽需有妖兽，坊市类需坊市已开张）
func _event_pool() -> Array:
	var pool: Array = []
	for ev in EVENTS:
		var cond := str(ev.get("cond", ""))
		if (cond == "plant" or cond == "plant_market") and reg().plants.is_empty():
			continue
		if cond == "plant_market" and not reg().market_open:
			continue
		if cond == "beast" and reg().beasts.is_empty():
			continue
		if cond == "market" and not reg().market_open:
			continue
		pool.append(ev)
	return pool


func _on_adventure() -> void:
	if not alive or ascended or event_active or adventure_cd > 0.0:
		return
	var pool: Array = _event_pool()
	if pool.is_empty():
		return
	current_event = pool[rng.randi_range(0, pool.size() - 1)]
	event_title.text = str(current_event["title"])
	event_text.text = str(current_event["text"])
	for c in event_options.get_children():
		c.queue_free()
	for opt in current_event["options"]:
		var b := event_template.duplicate() as Button
		b.visible = true
		b.text = str(opt["label"])
		b.pressed.connect(_resolve_event.bind(opt))
		event_options.add_child(b)
	event_root.visible = true
	event_active = true
	_refresh_all()


func _resolve_event(option: Dictionary, quiet := false) -> void:
	if not event_active and not quiet:
		return
	if not quiet:
		event_active = false
		event_root.visible = false

	# 按权重抽取结果
	var total := 0
	for o in option["outcomes"]:
		total += int(o["weight"])
	var roll := rng.randi_range(1, total)
	var acc := 0
	var chosen: Dictionary = option["outcomes"][option["outcomes"].size() - 1]
	for o in option["outcomes"]:
		acc += int(o["weight"])
		if roll <= acc:
			chosen = o
			break

	# 坊市买卖（灵石计价）：付不起，整笔不成
	if chosen.has("stones") and int(chosen["stones"]) < 0 and stone_count + int(chosen["stones"]) < 0:
		adventure_cd = ADVENTURE_COOLDOWN
		if not quiet:
			_log("【坊市】囊中灵石不足，掌柜摇头：「改日带钱再来。」", DIM)
			_refresh_all()
			_save_game()
		return

	# 结算（灵气转移全部过账本）
	var need := qi_needed()
	var parts: PackedStringArray = [str(chosen["text"])]
	if chosen.has("stones"):
		var sv := int(chosen["stones"])
		stone_count += sv
		if sv < 0:
			reg().stones_to_market(-sv)  # 商贩收的钱终归流回市面
		parts.append("灵石 %s%d 枚" % ["+" if sv >= 0 else "−", absi(sv)])
	if chosen.has("caravan_sell"):
		var base: int = reg().market_sell_plants(int(chosen["caravan_sell"]), 1.2)
		if base > 0:
			stone_count += base
			parts.append("售药得灵石 %d 枚（商队加价两成）" % base)
		else:
			parts.append("无药可卖或坊市灵石告罄，商队摇头而去")
	if chosen.has("harvest"):
		var got_p: float = reg().harvest_best_plant()
		if got_p > 0.0:
			qi += got_p
			parts.append("炼化灵草，得灵气 %s" % fmt(got_p))
	if chosen.has("hunt"):
		var got_b: float = reg().hunt_weakest_beast()
		if got_b > 0.0:
			qi += got_b
			parts.append("斩妖取精，得灵气 %s" % fmt(got_b))
	if chosen.has("qi_pct"):
		var delta := need * float(chosen["qi_pct"])
		if delta >= 0.0:
			# 奇遇所得也是采集物：环境灵气先凝入遗宝（载体），再由玩家收取
			var got: float = reg().collect_windfall(delta)
			qi += got
			if got < delta - 0.01:
				parts.append("灵气稀薄，遗宝只得 %s" % fmt(got))
			else:
				parts.append("灵气 +%s" % fmt(got))
		else:
			var lost: float = minf(-delta, qi)
			qi -= lost
			reg().deposit(lost, "玩家")
			parts.append("灵气 −%s" % fmt(lost))
	if chosen.has("life"):
		var years := int(chosen["life"])
		lifespan = maxf(lifespan + float(years), age + 1.0)
		parts.append("寿元 %s%d 年" % ["+" if years >= 0 else "−", absi(years)])
	if chosen.has("pills"):
		pill_count += int(chosen["pills"])
		parts.append("回气丹 ×%d" % absi(int(chosen["pills"])))
	if chosen.has("buff"):
		var b: Array = chosen["buff"]
		buff_mult = float(b[0])
		buff_seconds = float(b[1])
		buff_name = str(b[2])
		parts.append("吐纳效率 ×%s（%d 息）" % [str(buff_mult), roundi(buff_seconds)])

	adventure_cd = ADVENTURE_COOLDOWN + float(chosen.get("cd_add", 0.0))

	if not quiet:
		var bad := float(chosen.get("qi_pct", 0.0)) < 0.0 \
			or float(chosen.get("life", 0.0)) < 0.0 \
			or int(chosen.get("stones", 0)) < 0 \
			or (chosen.has("buff") and float(chosen["buff"][0]) < 1.0)
		_log("【历练 · %s】%s。" % [current_event["title"], "，".join(parts)], RED if bad else GOLD)
		_refresh_all()
		_save_game()


# ================== 坊市 ==================

func _open_market() -> void:
	if not alive or ascended or event_active or market_active:
		return
	if not reg().market_open:
		_log("此处尚无坊市——村中修士渐多，方会有集市。眼下唯有山野与矿洞。", DIM)
		return
	market_active = true
	market_title.text = str(AREAS[area_idx]["market"])
	_refresh_market()
	market_root.visible = true


func _close_market() -> void:
	market_active = false
	market_root.visible = false
	_refresh_all()
	_save_game()


func _refresh_market() -> void:
	market_quote.text = "灵石  一枚封灵 %d · 坊市库存 %d 枚 · 世间流通 %d 枚（矿凝 %d · 炼化 %d · 粮仓 %s）" % [
		int(reg().STONE_QI), reg().stones_market,
		reg().stones_market + stone_count, reg().stones_minted, reg().stones_burned,
		fmt(reg().granary_qi),
	]
	market_stones.text = "你身怀 %d 枚灵石（可当钱使，也可炼化——%s 灵气）" % [
		stone_count, fmt(float(stone_count) * reg().STONE_QI),
	]

	var sell_s: int = reg().market_quote_sell_plants(1)
	var sell_b: int = reg().market_quote_sell_plants(5)
	sell_small_btn.text = "卖一株药材 → %d 灵石" % sell_s
	sell_big_btn.text = "卖五株药材 → %d 灵石" % sell_b
	sell_small_btn.disabled = sell_s < 1 or sell_s > reg().stones_market
	sell_big_btn.disabled = sell_b < 1 or sell_b > reg().stones_market

	buy_small_btn.text = "炼化灵石 ×10（+%s 灵气）" % fmt(10.0 * reg().STONE_QI)
	buy_big_btn.text = "炼化灵石 ×50（+%s 灵气）" % fmt(50.0 * reg().STONE_QI)
	buy_small_btn.disabled = stone_count < 10
	buy_big_btn.disabled = stone_count < 50

	shop_pill_btn.text = "回气丹（%d 灵石）" % SHOP_PILL_COST
	shop_heal_btn.text = "疗伤散（%d 灵石）" % SHOP_HEAL_COST
	shop_life_btn.text = ("续命丹 +5 年（%d 灵石）" % SHOP_LIFE_COST) if market_life_bought < SHOP_LIFE_MAX else "续命丹（此生已尽）"
	shop_root_btn.text = "洗髓丹 换灵根（%d 灵石）" % SHOP_ROOT_COST
	shop_pill_btn.disabled = stone_count < SHOP_PILL_COST
	shop_heal_btn.disabled = stone_count < SHOP_HEAL_COST or not (buff_seconds > 0.0 and buff_mult < 1.0)
	shop_life_btn.disabled = stone_count < SHOP_LIFE_COST or market_life_bought >= SHOP_LIFE_MAX
	shop_root_btn.disabled = stone_count < SHOP_ROOT_COST


## 卖药材换灵石：一株药，炼化自用 or 售予坊市——真正的经济抉择
func _do_sell_plants(count: int) -> void:
	if not market_active:
		return
	var s := reg().market_sell_plants(count)
	if s < 1:
		if reg().plants.is_empty():
			_log("田里无药可卖。", DIM)
		elif reg().market_quote_sell_plants(count) > reg().stones_market:
			_log("坊市灵石告罄，掌柜摊手：「矿上还没送新石来，改日再来。」", DIM)
		else:
			_log("这批药材太小，掌柜懒得开箱。多凑些再来。", DIM)
		_refresh_market()
		return
	stone_count += s
	_log("你售出药材，兑得灵石 %d 枚（平价：一枚封灵 %d）。" % [s, int(reg().STONE_QI)], GOLD)
	_refresh_market()
	_refresh_all()


## 炼化灵石：把封存的灵气直接吸出来（灵石既是钱亦是粮，饥馑时的底牌）
func _do_absorb_stones(n: int) -> void:
	if not market_active or stone_count < n:
		return
	stone_count -= n
	var got: float = reg().absorb_stones(n, "玩家")
	qi += got
	_log("你捏碎 %d 枚灵石，引出封存灵气 %s。（灵石太有用，平日少有人舍得这么烧）" % [n, fmt(got)], TEAL)
	_refresh_market()
	_refresh_all()


func _shop_pill() -> void:
	if not market_active or stone_count < SHOP_PILL_COST:
		return
	stone_count -= SHOP_PILL_COST
	reg().stones_to_market(SHOP_PILL_COST)
	pill_count += 1
	_log("你买下一枚回气丹（余 %d 枚）。" % pill_count, TEAL)
	_refresh_market()
	_refresh_all()


func _shop_heal() -> void:
	if not market_active or stone_count < SHOP_HEAL_COST:
		return
	if not (buff_seconds > 0.0 and buff_mult < 1.0):
		_log("你并无伤患，不必破费。", DIM)
		_refresh_market()
		return
	stone_count -= SHOP_HEAL_COST
	reg().stones_to_market(SHOP_HEAL_COST)
	var cured := buff_name
	buff_seconds = 0.0
	buff_mult = 1.0
	buff_name = ""
	_log("一散「%s」入腹，郁结尽消。" % cured, TEAL)
	_refresh_market()
	_refresh_all()


func _shop_life() -> void:
	if not market_active or stone_count < SHOP_LIFE_COST or market_life_bought >= SHOP_LIFE_MAX:
		return
	stone_count -= SHOP_LIFE_COST
	reg().stones_to_market(SHOP_LIFE_COST)
	market_life_bought += 1
	lifespan += SHOP_LIFE_YEARS
	_log("你服下续命丹，寿元上限 +5 年（此生第 %d/%d 枚）。" % [market_life_bought, SHOP_LIFE_MAX], GOLD)
	_refresh_market()
	_refresh_all()


func _shop_root() -> void:
	if not market_active or stone_count < SHOP_ROOT_COST:
		return
	stone_count -= SHOP_ROOT_COST
	reg().stones_to_market(SHOP_ROOT_COST)
	var old_name: String = ROOTS[root_idx]["name"]
	var old_mult: float = float(ROOTS[root_idx]["mult"])
	root_idx = _roll_root()
	var new_name: String = ROOTS[root_idx]["name"]
	var new_mult: float = float(ROOTS[root_idx]["mult"])
	if new_mult > old_mult:
		_log("【洗髓】药力翻江倒海！你的灵根自「%s」化为「%s」——脱胎换骨！" % [old_name, new_name], GOLD)
	elif new_mult < old_mult:
		_log("【洗髓】药力翻江倒海！你的灵根自「%s」化为「%s」……命也。" % [old_name, new_name], RED)
	else:
		_log("【洗髓】药力翻江倒海！你的灵根仍是「%s」，冥冥中自有定数。" % new_name, DIM)
	_refresh_market()
	_refresh_all()


# ================== 结局 ==================
# v11 三境三区：人的境界只到金丹——无飞升。终局唯二：寿尽坐化（修为归还天地）或金丹圆满后安享清福，
# 转世重修回村再来一轮完整攀登（炼气→筑基→金丹，三境三区）。

func _die() -> void:
	alive = false
	# 坐化：一身修为（体内灵气+已炼修为）尽数归还天地
	var returned := qi + invested
	reg().deposit(returned, "玩家")
	qi = 0.0
	invested = 0.0
	_show_overlay("寿元耗尽", _death_text(), "转世重修")
	_log("【坐化】油尽灯枯……你一身修为（%s 灵气）尽数散于天地，反哺此地。" % fmt(returned), RED)
	_save_game()
	_refresh_all()


func _death_text() -> String:
	return "你止步于 %s · %s，享年 %d 岁。\n此生突破 %d 次，败 %d 次。\n大道未成，且待来世。" % [
		REALMS[realm_idx]["name"],
		REALMS[realm_idx]["stages"][stage],
		roundi(age), total_breaks, total_fails,
	]


func _show_end_state() -> void:
	_show_overlay("寿元耗尽", _death_text(), "转世重修")


func _show_overlay(title: String, body: String, btn: String) -> void:
	overlay_title.text = title
	overlay_text.text = body
	overlay_btn.text = btn
	overlay.visible = true


func _on_rebirth() -> void:
	# 转世：天地（含你前世散逸的灵气）长存，你重入轮回
	_reset_player()
	if reg().concentration() > 0.9:
		_log("你转世归来，重入轮回。前世散逸的灵气仍泽被此地。", GOLD)
	else:
		_log("你转世归来，重入轮回。", GOLD)
	_save_game()


# ================== 开新档 ==================

## 全新开局（fresh=true 时天地也重置）；转世只重置玩家、保留天地
func new_run(fresh_world := true) -> void:
	if fresh_world:
		_reset_world()
		stone_count = 0  # 全新开局，身无分文
		river_stage = 0  # 河对岸荒地未开垦（转世则保留产业——田是身外之物，却传得下去）
		river_timer = 0.0
	_reset_player()
	if fresh_world:
		log_rich.clear()
		_log("青禾村外，灵气充盈于地脉，草木吞吐，妖兽横行，矿中灵石无人采撷。", DIM)
		_log("你于山村之中觉醒灵根——青禾村第一个修士。凡人见你吐纳灵光，惊为神异。", GOLD)
		_log("青禾村隶属临江镇，临江镇隶属云都——一个市便是一个郡：镇下辖数十村，市下辖诸镇，村税于镇、镇税于市，收的都是坐镇高修的保护钱，资源层层涌向郡治。全郡灵气共 1045 万，村中这 10 万不过一隅。地图上只得一个村、一个镇、一个市，其余同构，皆省略了——只是村中少年，还无从知晓。", DIM)
		_log("灵根「%s」—— 修炼效率 ×%.1f。" % [
			ROOTS[root_idx]["name"], float(ROOTS[root_idx]["mult"]),
		], TEAL)
		_log("点击「采药炼化」从灵植被上割取灵气；灵气圆满后，方可「尝试突破」。", DIM)
		_log("修士不直接引天地灵气——草木所藏，方是修炼之资。", DIM)
		_log("村中尚无坊市。待修士渐多、互通有无，集市自会成形——文明是攒出来的。", DIM)
		_log("村中天地不过 %s 灵气之盘，蕴藏尤薄——筑基之后此地便困不住大道，届时当启程临江镇。" % fmt(_area_total(0)), DIM)
	_refresh_all()


## 三方天地立账（p_reserve_scale 缩放蕴藏：末法模拟用）
## 山外之地点将开局：镇有金丹坐镇，市有金丹老祖——高阶修士涌向市，修为如实自环境入账
func _reset_world(reserve_scale := 1.0) -> void:
	area_idx = 0
	area_unlocked = [true, false, false]
	for i in AREAS.size():
		var a: Dictionary = AREAS[i]
		regions[i].reset(
			float(a["env"]), float(a["e_max"]), float(a["vein"]),
			int(a["pop"]), float(a["reserve"]) * reserve_scale,
		)
		for e in a["elders"]:
			regions[i].seed_elder(int(e[0]), int(e[1]))


## 本区总盘（环境初始 + 蕴藏：一地之天地几何）
func _area_total(i: int) -> float:
	return float(AREAS[i]["env"]) + float(AREAS[i]["reserve"])


# ================== 全图核账（三级地图总口径） ==================

## 流量恒等式（全图）：三区 (初始+涌出) 之和 == 三区 (环境+万物) 之和 + 玩家
func ledger_error_all(p_qi: float, p_inv: float, p_stones := 0) -> float:
	var env_sum := 0.0
	var hold_sum := 0.0
	var base_sum := 0.0
	for r in regions:
		env_sum += r.env
		hold_sum += r.holdings()
		base_sum += r.initial + r.produced
	return env_sum + hold_sum + p_qi + p_inv + float(p_stones) * Region.STONE_QI - base_sum


## 总量恒等式（全图）：三区 (环境+蕴藏+万物) + 玩家 == 三区各自立账之盘合计
## 默认开盘（村 10 万 + 镇 100 万 + 市 935 万 == TOTAL_SUPPLY 1045 万，永不变）；
## 末法模拟按 reserve_scale 缩放蕴藏时，各盘随之缩放，恒等式对「实际立账之盘」核。
func fixed_supply_error_all(p_qi: float, p_inv: float, p_stones := 0) -> float:
	var tracked := p_qi + p_inv + float(p_stones) * Region.STONE_QI
	var base := 0.0
	for r in regions:
		tracked += r.env + r.reserve + r.holdings()
		base += r.total
	return tracked - base


## 灵石枚数守恒（全图）：三区 (凝−炼) 之和 == 三区 (坊市+矿) 之和 + 玩家
func stones_error_all(p_stones: int) -> int:
	var minted := 0
	var burned := 0
	var stocked := 0
	for r in regions:
		minted += r.stones_minted
		burned += r.stones_burned
		stocked += r.stones_market + r.mine_stock
	return minted - burned - stocked - p_stones


func _reset_player() -> void:
	realm_idx = 0
	stage = 0
	qi = 0.0
	invested = 0.0
	age = 16.0
	lifespan = 80.0
	pill_cd = 0.0
	alive = true
	ascended = false
	play_seconds = 0.0
	total_breaks = 0
	total_fails = 0
	pill_count = 1
	buff_mult = 1.0
	buff_seconds = 0.0
	buff_name = ""
	adventure_cd = 0.0
	dig_cd = 0.0
	event_active = false
	current_event = {}
	# 灵石是实物货币：坐化不清零，随身传给转世（遗产存续）
	# 转世重修，回到青禾村（轮回美学：每一世都是「村→镇→市」的完整攀登）
	area_idx = 0
	market_active = false
	market_life_bought = 0
	realm_tries = [0, 0, 0, 0, 0, 0, 0]
	realm_lock_age = 0.0
	root_idx = _roll_root()
	overlay.visible = false
	event_root.visible = false
	market_root.visible = false
	_last_band = ""
	_refresh_all()


func _roll_root() -> int:
	var total := 0
	for r in ROOTS:
		total += int(r["weight"])
	var roll := rng.randi_range(1, total)
	var acc := 0
	for i in ROOTS.size():
		acc += int(ROOTS[i]["weight"])
		if roll <= acc:
			return i
	return 0


# ================== 存档 ==================

func _save_game() -> void:
	var d := {
		"version": SAVE_VERSION,
		"time": Time.get_unix_time_from_system(),
		"realm": realm_idx,
		"stage": stage,
		"qi": qi,
		"invested": invested,
		"age": age,
		"lifespan": lifespan,
		"root": root_idx,
		"alive": alive,
		"ascended": ascended,
		"play": play_seconds,
		"breaks": total_breaks,
		"fails": total_fails,
		"pills": pill_count,
		"buff_mult": buff_mult,
		"buff_secs": buff_seconds,
		"buff_name": buff_name,
		"adv_cd": adventure_cd,
		"dig_cd": dig_cd,
		"stones": stone_count,
		"life_bought": market_life_bought,
		"realm_tries": realm_tries,
		"realm_lock": realm_lock_age,
		"area": area_idx,
		"unlock": area_unlocked.duplicate(),
		"river": river_stage,
		"river_timer": river_timer,
		"regions": regions.map(func(r): return r.to_dict()),
	}
	var f := FileAccess.open(SAVE_PATH, FileAccess.WRITE)
	if f == null:
		return
	f.store_string(JSON.stringify(d))
	f.close()


func _load_game() -> bool:
	var f := FileAccess.open(SAVE_PATH, FileAccess.READ)
	if f == null:
		return false
	var data = JSON.parse_string(f.get_as_text())
	f.close()
	if typeof(data) != TYPE_DICTIONARY:
		return false
	if int(data.get("version", 0)) > SAVE_VERSION:
		return false
	realm_idx = clampi(int(data.get("realm", 0)), 0, REALMS.size() - 1)
	stage = clampi(int(data.get("stage", 0)), 0, REALMS[realm_idx]["stages"].size() - 1)
	qi = float(data.get("qi", 0.0))
	invested = float(data.get("invested", 0.0))
	age = float(data.get("age", 16.0))
	lifespan = float(data.get("lifespan", 80.0))
	root_idx = clampi(int(data.get("root", 0)), 0, ROOTS.size() - 1)
	alive = bool(data.get("alive", true))
	# v11 三境三区（无飞升）：旧档的飞升态按「已转世」迁移——境界已被 clamp 至金丹，人还在此界
	ascended = false
	play_seconds = float(data.get("play", 0.0))
	total_breaks = int(data.get("breaks", 0))
	total_fails = int(data.get("fails", 0))
	pill_count = int(data.get("pills", 1))
	buff_mult = float(data.get("buff_mult", 1.0))
	buff_seconds = float(data.get("buff_secs", 0.0))
	buff_name = str(data.get("buff_name", ""))
	adventure_cd = float(data.get("adv_cd", 0.0))
	dig_cd = float(data.get("dig_cd", 0.0))
	stone_count = maxi(int(data.get("stones", 0)), 0)
	market_life_bought = clampi(int(data.get("life_bought", 0)), 0, SHOP_LIFE_MAX)
	var rt: Array = data.get("realm_tries", [])
	for i in mini(realm_tries.size(), rt.size()):
		realm_tries[i] = int(rt[i])
	realm_lock_age = float(data.get("realm_lock", 0.0))
	event_active = false
	market_active = false
	if data.has("regions") and typeof(data["regions"]) == TYPE_ARRAY:
		# v8+：三方天地各自还原
		for i in mini(regions.size(), data["regions"].size()):
			regions[i].from_dict(data["regions"][i])
		area_idx = clampi(int(data.get("area", 0)), 0, regions.size() - 1)
		var ul: Array = data.get("unlock", [true, false, false])
		for i in mini(area_unlocked.size(), ul.size()):
			area_unlocked[i] = bool(ul[i])
		river_stage = clampi(int(data.get("river", 0)), 0, 5)  # v10 河对岸（旧档=0：荒地未开垦）
		river_timer = maxf(float(data.get("river_timer", 0.0)), 0.0)
		_apply_v9_structure(int(data.get("version", 0)))
	elif data.has("region"):
		# v7- 旧档迁移：天地重划，旧界整体并入云都（大数不变，总账不损）
		_reset_world()
		regions[2].from_dict(data["region"])
		area_unlocked = [true, realm_idx >= 1, realm_idx >= 3]
		area_idx = 2 if realm_idx >= 1 else 0
		_apply_v9_structure(0)
	else:
		_reset_world()
	if not alive or ascended:
		return true
	# 离线：全图三方天地照常演化（灵脉涌出、草木生长、村民起居），归来收割脚下田中余量
	var away := clampf(Time.get_unix_time_from_system() - float(data.get("time", 0.0)), 0.0, OFFLINE_CAP)
	if away > 60.0:
		var t := 0.0
		while t < away:
			for r in regions:
				r.step(minf(60.0, away - t), Callable(), stone_count if r == reg() else 0)
			regions[0].paddy_step(minf(60.0, away - t))  # 河对岸坑田照常运转（鱼照吃稻照长）
			t += 60.0
		if area_idx == 0:
			var store: float = reg().paddy_take_store()  # 归来恰在村中：坑田粮仓一并取回
			if store > 0.0:
				qi += store
				_log("洞府闭关 %d 分钟，坑田秋收 %s 灵气入了粮仓，一并取回。" % [roundi(away / 60.0), fmt(store)], TEAL)
		var want: float = minf(reg().total_plant_qi() * OFFLINE_RATIO, qi_needed() - qi)
		var got: float = reg().drain_plants(want)
		if got > 0.0:
			qi += got
			_log("洞府闭关 %d 分钟，归来巡田采得灵气 %s。" % [roundi(away / 60.0), fmt(got)], TEAL)
	return true


func _delete_save() -> void:
	var dir := DirAccess.open("user://")
	if dir != null and dir.file_exists("save.json"):
		dir.remove("save.json")


## v9 从属结构迁移（v8 及更早的档）：妖兽退回乡野（镇市绝迹，存量精气归还天地），
## 市无矿（存量矿藏视作早已采运入坊市）。账目全程走账，总量分毫不动。
func _apply_v9_structure(from_version: int) -> void:
	if from_version >= 9:
		return
	for i in regions.size():
		if int(AREAS[i]["beasts"]) == 0:
			regions[i].fold_beasts()
		if not bool(AREAS[i]["mine"]):
			regions[i].fold_mine()


# ================== 界面刷新 ==================

func _refresh_all() -> void:
	realm_label.text = "境界  %s · %s" % [
		REALMS[realm_idx]["name"], REALMS[realm_idx]["stages"][stage],
	]
	age_label.text = "寿元  %d / %d 岁" % [roundi(age), roundi(lifespan)]
	root_label.text = "灵根  %s（×%.1f）" % [
		ROOTS[root_idx]["name"], float(ROOTS[root_idx]["mult"]),
	]
	gongfa_label.text = "功法  《%s》（×%.1f）" % [
		REALMS[realm_idx]["gongfa"], float(REALMS[realm_idx]["gongfa_mult"]),
	]
	rate_label.text = "采集  %s 灵气 / 息（炼化灵植）" % fmt(qi_rate())
	if buff_seconds > 0.0:
		buff_label.text = "状态  %s（吐纳 ×%s，%d 息）" % [
			buff_name, str(buff_mult), roundi(buff_seconds),
		]
	else:
		buff_label.text = "状态  平心静气"

	# 区域行：身在何方、天地几何
	area_label.text = "所在  %s——%s（本地总盘 %s）" % [
		AREAS[area_idx]["name"], AREAS[area_idx]["desc"], fmt(_area_total(area_idx)),
	]
	for i in area_btns.size():
		var ab: Button = area_btns[i]
		ab.text = str(AREAS[i]["name"]) if area_unlocked[i] else "？？？"
		ab.disabled = i == area_idx or not area_unlocked[i] or not alive or ascended or event_active or market_active

	# 地脉与同修
	var c := reg().concentration()
	var band := "浓郁" if c >= 0.7 else ("充沛" if c >= 0.4 else ("稀薄" if c >= 0.15 else "枯竭"))
	vein_label.text = "地脉  灵气 %d%%（%s）· 同修 %d 人" % [
		roundi(c * 100.0), band, reg().npcs.size() + (1 if alive and not ascended else 0),
	]
	vein_label.add_theme_color_override("font_color", TEAL if c >= 0.4 else (RED if c < 0.15 else DIM))
	if reg().depleted:
		reserve_label.text = "蕴藏  已枯竭（末法时代）"
		reserve_label.add_theme_color_override("font_color", RED)
	else:
		reserve_label.text = "蕴藏  %s（采尽即末法）" % fmt(reg().reserve)
		reserve_label.add_theme_color_override("font_color", DIM)
	stone_label.text = "身家  %d 灵石" % stone_count
	wild_label.text = "生灵  灵植 %d 株（蕴灵 %s）· 妖兽 %d 头" % [
		reg().plants.size(), fmt(reg().total_plant_qi()), reg().beasts.size(),
	]
	if _last_band != "" and band != _last_band:
		match band:
			"浓郁":
				_log("村中灵气浓郁了起来，吐纳事半功倍。", TEAL)
			"充沛":
				_log("村中灵气恢复了平稳。", DIM)
			"稀薄":
				_log("村中灵气稀薄了下来，修行事倍功半。", DIM)
			"枯竭":
				_log("地脉近乎枯竭！村中修士人人自危。", RED)
	_last_band = band

	var need := qi_needed()
	qi_bar.max_value = need
	qi_bar.value = minf(qi, need)
	qi_text.text = "%s / %s" % [fmt(qi), fmt(need)]

	# 契机与大境界窗口
	var is_realm_up: bool = stage >= REALMS[realm_idx]["stages"].size() - 1
	if is_realm_up and realm_idx >= REALMS.size() - 1:
		# 金丹圆满：人间至境——再无可破之境，坐化转世是唯一出口
		window_label.text = "契机  金丹圆满 · 人间至境"
		break_btn.text = "已至人间之巅"
		break_btn.disabled = true
	elif is_realm_up:
		var target := mini(realm_idx + 1, REALM_UP.size() - 1)
		var w: Dictionary = REALM_UP[target]
		var t_name: String = REALMS[realm_idx + 1]["name"]
		var eff: float = float(w["chance"])
		if age < float(w["from"]):
			eff *= 0.1
		elif age > float(w["to"]):
			eff *= exp(-(age - float(w["to"])) / float(w["tau"]))
		var tries_left: int = int(w["tries"]) - realm_tries[mini(realm_idx + 1, realm_tries.size() - 1)]
		if tries_left <= 0:
			window_label.text = "契机  「%s」之机已尽（待来世）" % t_name
			break_btn.text = "此生之机已尽"
			break_btn.disabled = true
		elif age < realm_lock_age:
			window_label.text = "契机  气机未复，静养 %d 年" % ceilf(realm_lock_age - age)
			break_btn.text = "破境静养中"
			break_btn.disabled = true
		else:
			var state_txt := "火候未到" if age < float(w["from"]) else ("正当其时" if age <= float(w["to"]) else "窗口已过")
			window_label.text = "契机  「%s」%s · %d%% · 余 %d 次" % [
				t_name, state_txt, roundi(eff * 100.0), tries_left,
			]
			var action: String = "%s破境" % t_name
			break_btn.text = "%s · %d%%" % [action, roundi(eff * 100.0)]
			break_btn.disabled = qi < need or not alive or ascended
	else:
		window_label.text = "契机  稳步精进"
		break_btn.disabled = qi < need or not alive or ascended
		break_btn.text = "尝试突破 · %d%%" % roundi(float(REALMS[realm_idx]["chance"]) * 100)
	adventure_btn.disabled = not alive or ascended or event_active or adventure_cd > 0.0
	adventure_btn.text = "外出历练" if adventure_cd <= 0.0 else "历练冷却 %d 息" % ceilf(adventure_cd)
	market_btn.disabled = not alive or ascended or event_active or market_active
	market_btn.text = "坊市" if reg().market_open else "坊市（未开张）"
	mine_btn.disabled = not alive or ascended or event_active or market_active or dig_cd > 0.0
	mine_btn.text = "挖灵石" if dig_cd <= 0.0 else "矿镐冷却 %d 息" % ceilf(dig_cd)
	_refresh_river()


## 河对岸：按钮随回目换文案；坑田状态行（第三回起显示——泉眼·稻·鱼·粮仓·旱地）
func _refresh_river() -> void:
	match river_stage:
		0: river_btn.text = "河对岸·分地"
		1: river_btn.text = "开荒中 %d 息" % ceilf(river_timer) if river_timer > 0.0 else "开荒河对岸"
		2: river_btn.text = "引水成田"
		3: river_btn.text = "赶集·带籽宝鱼"
		4: river_btn.text = "上山寻灵牛"
		5: river_btn.text = "旱地改土中"
	river_btn.disabled = not alive or ascended or event_active or market_active \
		or (river_stage == 1 and river_timer > 0.0)
	if river_stage < 3 or not (regions[0].paddy is Dictionary):
		paddy_label.visible = false
		return
	var p: Dictionary = regions[0].paddy
	var has_fish := bool(p.get("fish", false))
	var grade := "中品" if has_fish else "低品"
	var txt := "河对岸 · 坑田  灵稻 %s（%s）· 宝鱼 %s · 待取粮仓 %s" % [
		fmt(float(p.get("rice_qi", 0.0))), grade,
		fmt(float(p.get("fish_qi", 0.0))), fmt(float(p.get("store", 0.0))),
	]
	if has_fish:
		txt += " · 第 %d 季（鱼粪在田，稻株上限翻倍）" % int(p.get("seasons", 0))
	if bool(p.get("cow", false)):
		txt += "\n山上 · 灵牛在栏 · 旱地改土 %s（种什么，且看来年）" % fmt(float(p.get("dry_qi", 0.0)))
	paddy_label.text = txt
	paddy_label.visible = true
	pill_btn.disabled = not alive or ascended or event_active or pill_cd > 0.0 or pill_count <= 0
	if pill_count <= 0:
		pill_btn.text = "回气丹（无）"
	elif pill_cd > 0.0:
		pill_btn.text = "回气丹冷却 %d 息" % ceilf(pill_cd)
	else:
		pill_btn.text = "服回气丹 ×%d" % pill_count
	meditate_btn.disabled = not alive or ascended


func _log(text: String, color: Color = INK) -> void:
	log_rich.append_text("[color=#%s]【%d 岁】%s[/color]\n" % [
		color.to_html(false), roundi(age), text,
	])


func _village_log(text: String) -> void:
	_log(text, DIM)


# ================== 经济模拟验证（godot --headless --test-economy） ==================
## 长时间随机模拟整个世界与玩家行为，逐步核对守恒账本，断言经济不崩。

func _run_economy_test(steps: int, seed: int, chaos: bool, p_reserve := 10000000.0, expect_world := true, min_best := 1) -> bool:
	print("=== ECONOMY TEST: steps=", steps, " seed=", seed, " chaos=", chaos, " 总蕴藏=", fmt(p_reserve), " ===")
	rng.seed = seed  # 先钉种子再立世界：灵植初值也走种子流，整局可复现（否则重置吃 randomize 熵，同 seed 不同局）
	_reset_world(p_reserve / 10000000.0)  # 蕴藏按比例缩放（末法模拟用）
	_reset_player()
	stone_count = 0  # 模拟新开局：新世界新钱包（上一局的灵石不跨世界带）
	if chaos:
		root_idx = 4  # 混沌灵根：最强抽水机，压力测试
	var err_max := 0.0
	var conc_min := 9.9
	var conc_max := -0.1
	var conc_sum := 0.0
	var rebirths := 0
	var best_realm := 0
	var bad_at := -1

	for i in steps:
		var delta := 0.2
		for r in regions:
			r.step(delta, Callable(), stone_count if r == reg() else 0)
		# 修士迁徙（模拟理性玩家）：境界到了就去更大的天地；转世回村由 _reset_player 处理
		for k in range(regions.size() - 1, area_idx, -1):
			if area_unlocked[k] and realm_idx >= int(AREAS[k]["realm_need"]):
				area_idx = k
				break

		# 玩家采集（铁律：不直接引地脉）
		var need := qi_needed()
		if qi < need:
			var want: float = minf(qi_rate() * delta, need - qi)
			qi += reg().drain_plants(want)

		# 年岁
		age += delta / YEAR_SECONDS
		if age >= lifespan:
			reg().deposit(qi + invested, "玩家")
			_reset_player()
			if chaos:
				root_idx = 4
			rebirths += 1

		# 随机玩家行为（三境三区：金丹圆满后 _on_breakthrough 只报至境，不再走任何账）
		if rng.randf() < 0.08:
			_on_meditate()
		if qi >= qi_needed() and rng.randf() < 0.4:
			_on_breakthrough()
		if pill_count > 0 and pill_cd <= 0.0 and rng.randf() < 0.03:
			_on_pill()
		if rng.randf() < 0.02:
			var ev: Dictionary = EVENTS[rng.randi_range(0, EVENTS.size() - 1)]
			current_event = ev
			_resolve_event(ev["options"][rng.randi_range(0, ev["options"].size() - 1)], true)

		# 挖矿（随机）
		dig_cd = maxf(dig_cd - delta, 0.0)
		if dig_cd <= 0.0 and rng.randf() < 0.02:
			var dug: int = reg().dig_stones(DIG_BATCH)
			if dug > 0:
				stone_count += dug
				dig_cd = DIG_COOLDOWN

		# 坊市交易（随机）：卖药材换灵石 / 炼化灵石 / 买回气丹
		if rng.randf() < 0.03:
			if rng.randf() < 0.6:
				var s: int = reg().market_sell_plants(rng.randi_range(1, 5))
				if s > 0:
					stone_count += s
			elif stone_count >= 10:
				stone_count -= 10
				qi += reg().absorb_stones(10, "玩家")
		if stone_count >= SHOP_PILL_COST and rng.randf() < 0.01:
			stone_count -= SHOP_PILL_COST
			reg().stones_to_market(SHOP_PILL_COST)
		best_realm = maxi(best_realm, realm_idx)

		# —— 灵石专项核账（全图）：三区凝出−炼化 == 三区坊市+矿 + 玩家 ——
		if stones_error_all(stone_count) != 0:
			print("  STONE MISMATCH at step ", i, " 差额=", stones_error_all(stone_count))
			for r in regions:
				print("    ", r.audit_line())
			print("  玩家灵石=", stone_count)
			print("  案发最后一笔流水: ", reg().journal.back())
			bad_at = i
			break

		# —— 逐步核账（全图流量口径 + 固定总量口径）——
		var err: float = maxf(
			absf(ledger_error_all(qi, invested, stone_count)),
			absf(fixed_supply_error_all(qi, invested, stone_count))
		)
		err_max = maxf(err_max, err)
		var c := reg().concentration()
		conc_min = minf(conc_min, c)
		conc_max = maxf(conc_max, c)
		conc_sum += c
		var pop_bad := false
		for r in regions:
			if r.npcs.size() > r.pop_max or r.env < -0.0001:
				pop_bad = true
		if err > 0.001 or qi < -0.0001 or pop_bad or stone_count < 0:
			bad_at = i
			break

	if bad_at >= 0:
		print("  BROKEN at step ", bad_at,
			" err=", ledger_error_all(qi, invested, stone_count))
		for i in regions.size():
			var r = regions[i]
			print("  [%s] env=%s pop=%d 坊市=%d 矿=%d 凝=%d 炼=%d" % [
				AREAS[i]["name"], fmt(r.env), r.npcs.size(),
				r.stones_market, r.mine_stock, r.stones_minted, r.stones_burned,
			])
		print("  玩家: 灵石=", stone_count, " 所在=", AREAS[area_idx]["name"])
		print("  最后 30 笔流水：")
		var tail_size := mini(30, reg().journal.size())
		for j in reg().journal.slice(reg().journal.size() - tail_size, reg().journal.size()):
			print("    ", j)
		return false

	var avg := conc_sum / float(steps)
	var all_depleted := true
	for r in regions:
		all_depleted = all_depleted and r.depleted
	print("  ledger_max_err = ", err_max)
	print("  浓度(所在区域): min=%.3f avg=%.3f max=%.3f" % [conc_min, avg, conc_max])
	for i in regions.size():
		var r = regions[i]
		print("  [%s] 环境=%s/%s 蕴藏余=%s（%s）· 修士%d人（坐化%d·觉醒%d·突破%d·徙出%d·迁入%d）· 贡赋：出%s·入%s · 灵石：坊市%d·矿%d（凝%d·炼%d·入%d·出%d）· 粮仓%s" % [
			AREAS[i]["name"], fmt(r.env), fmt(r.e_max), fmt(r.reserve),
			"枯竭" if r.depleted else "在采", r.npcs.size(), r.deaths, r.spawns, r.npc_breaks,
			r.emigrated, r.immigrants, fmt(r.tithed), fmt(r.tithed_in),
			r.stones_market, r.mine_stock, r.stones_minted, r.stones_burned, r.stones_in, r.stones_out,
			fmt(r.granary_qi),
		])
	print("  玩家: 此生 %s·%s（历程至 %s）已炼修为=%s 转世=%d 灵石=%d 所在=%s" % [
		REALMS[realm_idx]["name"], REALMS[realm_idx]["stages"][stage],
		REALMS[mini(best_realm, REALMS.size() - 1)]["name"],
		fmt(invested), rebirths, stone_count, AREAS[area_idx]["name"],
	])
	print("  固定总量误差(全图): ", absf(fixed_supply_error_all(qi, invested, stone_count)))

	var ok := true
	if err_max > 0.001:
		print("  FAIL: 账本误差超限")
		ok = false
	if expect_world:
		if avg < 0.05 or avg > 1.4:
			print("  FAIL: 浓度均值失衡")
			ok = false
		# 浓度峰值阈值 2.0：三级地图小盘（村 5 万池）之下，修士坐化归还（守恒不可销毁）
		# 会令环境短暂漫过 e_max——灵脉自停、灵植缓慢回吸，属设计内瞬态；均值口径不变，防持续膨胀
		if conc_max > 2.0:
			print("  FAIL: 浓度失控膨胀")
			ok = false
		if regions[0].npcs.size() < 2:
			print("  FAIL: 青禾村死绝（生态崩溃）")
			ok = false
	elif not all_depleted:
		print("  FAIL: 末法模拟中有区域灵脉未如期枯竭")
		ok = false
	if best_realm < min_best or invested < 100.0:
		print("  FAIL: 玩家在模拟期内无有效精进（经济淤死）")
		ok = false
	# 从属链断言（长程局）：人才上行——村确有修士迁往镇上；商路上行——市里灵石全靠商路自下运来；税赋上行——村贡于镇、镇贡于市
	if steps >= 10000:
		if regions[0].emigrated < 1:
			print("  FAIL: 村中无人上行（从属链·人才断流）")
			ok = false
		if regions[2].stones_in < 1:
			print("  FAIL: 市中灵石无商路输入（从属链·货物断流）")
			ok = false
		if regions[0].tithed < 1000.0 or regions[1].tithed < 1000.0:
			print("  FAIL: 贡赋断流（从属链·税赋不上行）")
			ok = false
		if absf(regions[1].tithed_in - regions[0].tithed) > 1.0 or absf(regions[2].tithed_in - regions[1].tithed) > 1.0:
			print("  FAIL: 贡赋两头不平（税账错位）")
			ok = false
	if regions[2].stones_minted != 0:
		print("  FAIL: 市中自行凝石（市无矿铁律被破）")
		ok = false
	if steps >= 10000 and not regions[2].npcs.any(func(n): return int(n["realm"]) >= 2):
		print("  FAIL: 云都无金丹以上坐镇（高阶修士未涌向市）")
		ok = false
	print("  -> ", "PASS" if ok else "FAIL")
	return ok


# ================== 开发自检（godot --headless --test-save） ==================

func _run_self_test() -> void:
	print("=== SELF TEST: start ===")
	var checks: Array = []

	# 1) 存档往返（含 v2.0 天地档）
	new_run()
	root_idx = 3
	realm_idx = 1
	stage = 1
	qi = 1234.0
	invested = 555.0
	age = 44.5
	lifespan = 120.0
	play_seconds = 999.0
	total_breaks = 12
	total_fails = 3
	pill_count = 7
	buff_mult = 1.5
	buff_seconds = 88.0
	buff_name = "灵泉润体"
	adventure_cd = 12.0
	stone_count = 88
	market_life_bought = 3
	realm_tries[2] = 2
	realm_lock_age = 55.5
	reg().env = 12345.0
	reg().produced = 42.0
	reg().reserve = 654321.0
	if reg().npcs.is_empty():
		reg().npcs.append(reg()._make_npc())  # 模拟一名觉醒村民（演化开局村中本无人）
	reg().npcs[0]["qi"] = 111.0
	reg().npcs[0]["invested"] = 222.0
	_save_game()
	realm_idx = 0
	stage = 0
	qi = 0.0
	invested = 0.0
	age = 16.0
	lifespan = 80.0
	play_seconds = 0.0
	total_breaks = 0
	total_fails = 0
	pill_count = 0
	buff_mult = 1.0
	buff_seconds = 0.0
	buff_name = ""
	adventure_cd = 0.0
	stone_count = 0
	market_life_bought = 0
	realm_tries[2] = 0
	realm_lock_age = 0.0
	_reset_world()
	checks.append(_load_game())
	checks.append(realm_idx == 1)
	checks.append(stage == 1)
	checks.append(absf(qi - 1234.0) < 0.01)
	checks.append(absf(invested - 555.0) < 0.01)
	checks.append(absf(age - 44.5) < 0.01)
	checks.append(absf(lifespan - 120.0) < 0.01)
	checks.append(total_breaks == 12)
	checks.append(total_fails == 3)
	checks.append(roundi(play_seconds) == 999)
	checks.append(pill_count == 7)
	checks.append(absf(buff_mult - 1.5) < 0.01)
	checks.append(absf(buff_seconds - 88.0) < 0.01)
	checks.append(buff_name == "灵泉润体")
	checks.append(absf(adventure_cd - 12.0) < 0.01)
	checks.append(stone_count == 88)
	checks.append(market_life_bought == 3)
	checks.append(realm_tries[2] == 2)
	checks.append(absf(realm_lock_age - 55.5) < 0.01)
	checks.append(absf(reg().env - 12345.0) < 0.01)
	checks.append(absf(reg().produced - 42.0) < 0.01)
	checks.append(absf(reg().reserve - 654321.0) < 0.01)
	checks.append(reg().npcs.size() > 0 and absf(float(reg().npcs[0]["qi"]) - 111.0) < 0.01)
	# v7：坊市开张状态入档往返（新世界未开张 ↔ 开张后）
	checks.append(reg().market_open == false)
	reg().market_open = true
	_save_game()
	reg().market_open = false
	checks.append(_load_game() and reg().market_open == true)

	# 2) 历练事件流程（灵气从地脉抽取）
	new_run()
	rng.seed = 7
	checks.append(pill_count == 1 and not event_active and adventure_cd == 0.0)
	_on_adventure()
	checks.append(event_active and event_root.visible)
	checks.append(event_options.get_child_count() > 0)
	var env_before := reg().env
	var qi_before := qi
	_resolve_event(EVENTS[0]["options"][1])  # 确定性结果：qi_pct +0.05
	var want_gain := qi_needed() * 0.05
	checks.append(not event_active and not event_root.visible)
	checks.append(absf(qi - (qi_before + want_gain)) < 0.01)
	checks.append(absf(env_before - reg().env - want_gain) < 0.01)  # 地脉确实被抽取
	checks.append(absf(reg().fixed_supply_error(qi, invested, stone_count)) < 0.01)  # 固定总量恒等式
	checks.append(absf(adventure_cd - ADVENTURE_COOLDOWN) < 0.01)

	# 2.5) 坊市：平价卖药换石、炼化灵石回灵（往返无损——以物易物本无滑点）
	new_run()
	checks.append(reg().market_open == false and reg().stones_market == 0)  # 演化开局：坊市未开、库存为零
	checks.append(reg().market_sell_plants(1) == 0)  # 无库存：拒收
	reg().market_open = true  # 模拟演化后期：坊市已开张
	# 模拟商队把矿里的石都运到了坊市（矿→坊市，账户内部转账，正是商队运石之路）
	reg().stones_market = reg().mine_stock
	reg().mine_stock = 0
	var sell_qi: float = reg().draw(500.0, "灵植")
	reg().plants.append({"qi": sell_qi, "age": 2.0})
	var s_gain: int = reg().market_sell_plants(1)
	stone_count += s_gain
	checks.append(s_gain == 5)  # 500 蕴灵 = 5 枚（每枚封灵 100）
	var back: float = reg().absorb_stones(s_gain, "玩家")
	stone_count -= s_gain
	qi += back
	checks.append(absf(back - 500.0) < 0.01)  # 平价往返：无损
	checks.append(stone_count == 0)
	checks.append(absf(reg().fixed_supply_error(qi, invested, stone_count)) < 0.01)

	# 2.5b) 坊市事件：灵石计价交易与拒付守卫（模拟坊市已开张的演化后期）
	new_run()
	reg().market_open = true
	stone_count = 10
	var yaoweng: Dictionary = {}
	for ev in EVENTS:
		if str(ev["title"]) == "坊市药翁":
			yaoweng = ev
	var pill_before: int = pill_count
	current_event = yaoweng
	_resolve_event(yaoweng["options"][0], true)
	checks.append(stone_count == 7 and pill_count == pill_before + 3)
	stone_count = 1
	pill_before = pill_count
	_resolve_event(yaoweng["options"][0], true)
	checks.append(stone_count == 1 and pill_count == pill_before)

	# 坊市购物
	market_active = true
	stone_count = 10
	var pill_pre: int = pill_count
	_shop_pill()
	market_active = false
	checks.append(pill_count == pill_pre + 1 and stone_count == 8)

	# 2.5c) 演化守门：坊市未开张时，坊市类事件不入历练池；开张后解锁
	#（12 事件 − 妖兽现踪（无妖兽）= 11；关张时再挡掉 3 个坊市类 → 8）
	new_run()
	var pool_closed: int = _event_pool().size()
	reg().market_open = true
	var pool_open: int = _event_pool().size()
	checks.append(pool_closed == 8 and pool_open == 11)

	# 2.5d) 坊市开张入口：未开张时不进坊市界面
	new_run()
	_open_market()
	checks.append(not market_active and not market_root.visible)
	reg().market_open = true
	_open_market()
	checks.append(market_active and market_root.visible)
	market_active = false
	market_root.visible = false

	# 2.6) 采集：灵植账户整株转移（守恒）
	new_run()
	var plant_qi: float = reg().draw(500.0, "灵植")
	reg().plants.append({"qi": plant_qi, "age": 5.0})
	var field_total: float = reg().total_plant_qi()
	var got_plant: float = reg().harvest_best_plant()
	qi += got_plant
	checks.append(absf(got_plant - 500.0) < 0.01)
	checks.append(absf(reg().total_plant_qi() - (field_total - 500.0)) < 0.01)
	checks.append(absf(reg().fixed_supply_error(qi, invested, stone_count)) < 0.01)

	# 2.7) 部分割取：按量转移、植株存续（守恒）
	new_run()
	var plant_qi2: float = reg().draw(300.0, "灵植")
	reg().plants.append({"qi": plant_qi2, "age": 6.0})
	var before_total: float = reg().total_plant_qi()
	var drained: float = reg().drain_plants(120.0)
	qi += drained
	checks.append(absf(drained - 120.0) < 0.01)
	checks.append(absf(reg().total_plant_qi() - (before_total - 120.0)) < 0.01)
	checks.append(not reg().plants.is_empty())
	checks.append(absf(reg().fixed_supply_error(qi, invested, stone_count)) < 0.01)

	# 2.8) 从属链·人才上行：修为至本地养不起的境界（村养不起筑基），迁往上级，修为随身
	new_run()
	var v_reg: Region = regions[0]
	var t_reg: Region = regions[1]
	var mig := v_reg._make_npc()
	mig["name"] = "测试道人"
	mig["realm"] = 1
	mig["stage"] = 2  # 筑基后期（村养不起的境界）
	mig["capped"] = true  # 临行不再薅田：capped 只挡采集与突破，不挡上路（上路看境界）
	mig["leave"] = 0.0  # 立即启程
	# 修为来路要正：自环境取（若凭空捏灵气塞给修士，村账与全图恒等式当场抓住——账本不信口头）
	mig["qi"] = v_reg.draw(500.0, "测试道人")
	mig["invested"] = v_reg.draw(2000.0, "测试道人")
	v_reg.npcs.append(mig)
	v_reg.vein = 0.0  # 税口先封：此测只验徙出之账，不夹涌出贡赋（贡赋另有专测）
	v_reg.step(0.2)
	checks.append(t_reg.npcs.has(mig))  # 人到了镇上
	checks.append(v_reg.emigrated == 1 and t_reg.immigrants == 1)
	checks.append(absf(v_reg.xfer_out - 2500.0) < 0.01 and absf(t_reg.xfer_in - 2500.0) < 0.01)
	checks.append(not bool(mig["capped"]))  # 上级天地更宽：峰在故地，路在前方
	checks.append(absf(v_reg.fixed_supply_error(0.0, 0.0, 0)) < 0.01)
	checks.append(absf(t_reg.fixed_supply_error(0.0, 0.0, 0)) < 0.01)
	checks.append(absf(fixed_supply_error_all(0.0, 0.0, 0)) < 0.01)  # 全图恒等式不动分毫

	# 2.8b) 从属链·商路上行：镇坊市商队下乡收药收石（原料上行，灵气以货之名跨区走账）
	new_run()
	v_reg = regions[0]
	t_reg = regions[1]
	# 村坊市备货：模拟商队历史运矿（矿→坊市内部转账）+ 亲凝 30 枚补足库存（走环境凝灵之路）
	v_reg.market_open = true
	v_reg.stones_market += v_reg.mine_stock
	v_reg.mine_stock = 0
	for k in 30:
		if v_reg.draw(Region.STONE_QI, "灵石矿") >= Region.STONE_QI:
			v_reg.mine_stock += 1
			v_reg.stones_minted += 1
	v_reg.stones_market += v_reg.mine_stock
	v_reg.mine_stock = 0
	# 造一株熟药（商队只割熟药）
	var herb_qi: float = v_reg.draw(600.0, "灵植")
	v_reg.plants.append({"qi": herb_qi, "age": 8.0})
	var town_stones_before: int = t_reg.stones_market
	t_reg.market_open = true
	t_reg._trade_child(Callable())
	checks.append(absf(t_reg.granary_qi - 300.0) < 0.01)  # 灵药灵气入了镇坊市粮仓（单趟上限 300）
	checks.append(v_reg.stones_out == 2 and t_reg.stones_in == 2)  # 灵石上行两枚
	checks.append(t_reg.stones_market == town_stones_before + 2)
	checks.append(absf(v_reg.xfer_out - t_reg.xfer_in) < 0.01)  # 两区跨区账互为镜像
	checks.append(absf(v_reg.fixed_supply_error(0.0, 0.0, 0)) < 0.01)
	checks.append(absf(t_reg.fixed_supply_error(0.0, 0.0, 0)) < 0.01)
	checks.append(absf(fixed_supply_error_all(0.0, 0.0, 0)) < 0.01)
	checks.append(stones_error_all(0) == 0)  # 灵石恒等式（全图）不动
	checks.append(regions[2].stones_minted == 0 and not regions[2].has_mine)  # 市无矿：城里灵石全靠商路

	# 2.8c) 从属链·税赋上行（保护钱）：税是高阶修士搞出来的——上级是高阶的地盘，坐镇者收租
	new_run()
	v_reg = regions[0]
	t_reg = regions[1]
	var c_reg: Region = regions[2]
	# 坐镇者：镇上金丹、云都金丹老祖（山外点将）——收保护钱的都是人
	var boss := t_reg._lord()
	checks.append(not boss.is_empty() and int(boss["realm"]) >= 2)  # 镇有金丹坐镇
	var boss_qi0 := float(boss["qi"])
	# 甲·权力真空：镇上无人镇得住场子（门槛抬至无人够格）——无人来收，税断
	var town_cap0 := t_reg.cap_realm
	t_reg.cap_realm = 3  # 三境之上无此境界（realm 3 不存在）：无人够格坐镇
	var v_env0 := v_reg.env
	var v_prod0 := v_reg.produced
	v_reg.vein_step(0.2)
	var v_minted: float = v_reg.produced - v_prod0
	checks.append(v_minted > 0.0)  # 确在涌出（环境低于容量、蕴藏有余）
	checks.append(v_reg.tithed == 0.0)  # 无人坐镇——保护钱无人收，不上行
	checks.append(absf(v_reg.env - (v_env0 + v_minted)) < 0.01)  # 新灵全数留本地
	# 乙·坐镇收租：门槛复原，金丹坐镇收村税——十税其一入其腰包（修为家底，坐化归还）
	t_reg.cap_realm = town_cap0
	var v_prod1 := v_reg.produced
	v_reg.vein_step(0.2)
	var v_minted2: float = v_reg.produced - v_prod1
	checks.append(absf(v_reg.tithed - v_minted2 * Region.TITHE_RATE) < 0.01)  # 十税其一
	checks.append(absf(float(boss["qi"]) - (boss_qi0 + v_reg.tithed)) < 0.01)  # 保护钱入坐镇修士腰包
	checks.append(absf(t_reg.tithed_in - v_reg.tithed) < 0.01)  # 两头税账互为镜像
	# 丙·镇税于市：云都金丹老祖收镇的保护钱，同样入腰包
	var ancestor := c_reg._lord()
	checks.append(not ancestor.is_empty() and int(ancestor["realm"]) >= 2)  # 金丹老祖坐镇（高阶修士涌向市——三境之巅）
	var a_qi0 := float(ancestor["qi"])
	var t_prod0 := t_reg.produced
	t_reg.vein_step(0.2)
	var t_minted: float = t_reg.produced - t_prod0
	checks.append(absf(t_reg.tithed - t_minted * Region.TITHE_RATE) < 0.01)  # 镇同例
	checks.append(absf(float(ancestor["qi"]) - (a_qi0 + t_reg.tithed)) < 0.01)  # 镇税入老祖腰包
	checks.append(absf(c_reg.tithed_in - t_reg.tithed) < 0.01)  # 市·两头镜像
	checks.append(absf(fixed_supply_error_all(0.0, 0.0, 0)) < 0.01)  # 全图恒等式：保护钱层层上行，分毫不动
	checks.append(t_reg.npcs.size() == int(AREAS[1]["pop"]) + AREAS[1]["elders"].size())  # 山外点将：修仙早成气候
	checks.append(absf(c_reg.fixed_supply_error(0.0, 0.0, 0)) < 0.01)  # 老祖修为如实入账（自环境划转，黑账必被抓住）

	# 2.9) 河对岸坑田（鱼稻共生·玩家产业）：六回链路与守恒账——数值与实验室 QiCycle·FishRiceField 同源镜像
	new_run()
	river_stage = 3
	regions[0].paddy = {
		"active": true, "fish": false, "rice_qi": 0.0, "fish_qi": 0.0,
		"time": 0.0, "seasons": 0, "cow": false, "dry_qi": 0.0,
		"store": 0.0, "harvest_total": 0.0,
	}
	var paddy_env0: float = regions[0].env
	for i in 100:
		regions[0].paddy_step(1.0)  # 无鱼之季：泉眼全给稻，吸满低品上限 800
	checks.append(absf(float(regions[0].paddy["store"]) - 800.0) < 1.0)   # 一季恰收 800（低品之顶）
	checks.append(absf(regions[0].env - (paddy_env0 - 800.0)) < 1.0)          # 泉眼自环境抽取——诚实的生态成本
	checks.append(absf(fixed_supply_error_all(0.0, 0.0, 0)) < 0.01)       # 收割入坑田粮仓，恒等式自动涵盖
	# 带籽宝鱼入潭：鱼粪在田 → 稻株上限翻倍（中品 1600）；季末吃穗三成（稻→鱼易主，一缕不灭）
	river_stage = 4
	regions[0].paddy["fish"] = true
	for i in 100:
		regions[0].paddy_step(1.0)
	var two_seasons: float = float(regions[0].paddy["store"])
	checks.append(absf(two_seasons - 2760.0) < 2.0)                      # 无鱼季 800 + 带鱼季 1960（稻 1120 + 鱼 840）
	checks.append(absf(float(regions[0].paddy["fish_qi"]) - 40.0) < 0.01)  # 留种鱼苗在潭续季（带籽是种子不是存货）
	checks.append(absf(fixed_supply_error_all(0.0, 0.0, 0)) < 0.01)
	# 翻倍：带鱼季 1960 vs 无鱼季 800——鱼稻共生收益翻倍（底是泉眼进项 2000/季 vs 800/季，一缕不虚增）
	checks.append((two_seasons - 800.0) / 800.0 >= 2.0)
	# 回村取粮：坑田粮仓 → 玩家（村账内易主——灵气不出本区，人回来背）
	var got_store: float = regions[0].paddy_take_store()
	qi += got_store
	checks.append(absf(got_store - 2760.0) < 2.0)
	checks.append(float(regions[0].paddy.get("store", 0.0)) == 0.0)
	checks.append(absf(fixed_supply_error_all(qi, 0.0, 0)) < 0.01)
	# 灵牛入栏：牛吸灵即转灵粪改土山上旱地（产物留白——改土沉淀只进不出，账仍平）
	river_stage = 5
	regions[0].paddy["cow"] = true
	for i in 100:
		regions[0].paddy_step(1.0)
	checks.append(absf(float(regions[0].paddy["dry_qi"]) - 200.0) < 0.01)  # 2/息 × 100 息，尽数沉淀改土
	checks.append(absf(float(regions[0].paddy["fish_qi"]) - 40.0) < 0.01)  # 下一季照常留种（可持续收成）
	checks.append(absf(fixed_supply_error_all(qi, 0.0, 0)) < 0.01)
	# 存档往返（坑田态 + 回目）；转世保留产业（田传得下去）
	_save_game()
	river_stage = 0
	regions[0].paddy = {}
	checks.append(_load_game())
	checks.append(river_stage == 5 and bool(regions[0].paddy.get("cow", false)))
	checks.append(absf(float(regions[0].paddy.get("dry_qi", 0.0)) - 200.0) < 0.01)
	_reset_player()
	checks.append(river_stage == 5)  # 转世不清产业——河对岸的田还在

	# 3) 坐化：修为归还天地（灵气走地脉取，账目诚实）	new_run()
	qi += reg().draw(100.0, "玩家")
	invested += reg().draw(50.0, "玩家")
	var env2 := reg().env
	_die()
	checks.append(not alive)
	checks.append(absf(reg().env - (env2 + 150.0)) < 0.01)
	checks.append(absf(qi) < 0.01 and absf(invested) < 0.01)
	checks.append(overlay.visible)

	# 4) 金丹至境（v11 三境三区）：金丹圆满即人间之巅——突破按钮对「更高境界」免疫，无飞升
	#    （修为一分不耗：没有可破之境就不花这份灵气；坐化转世是唯一出口——见 3) 坐化测试）
	new_run()
	rng.seed = 42
	realm_idx = REALMS.size() - 1
	stage = REALMS[realm_idx]["stages"].size() - 1  # 金丹后期圆满
	qi = qi_needed()
	invested = 4.0
	alive = true
	ascended = false
	var qi4 := qi
	var inv4 := invested
	_on_breakthrough()
	checks.append(not ascended)                 # 无飞升
	checks.append(realm_idx == REALMS.size() - 1)  # 境界纹丝不动
	checks.append(stage == REALMS[realm_idx]["stages"].size() - 1)  # 小层纹丝不动
	checks.append(absf(qi - qi4) < 0.01 and absf(invested - inv4) < 0.01)  # 灵气修为一分未动
	checks.append(absf(reg().fixed_supply_error(0.0, 0.0, 0)) < 0.01)  # 总量分毫未损
	# 4b) 大境界窗口仍在：金丹之前的境界照常可破（筑基→金丹走黄金窗口）
	new_run()
	rng.seed = 42
	realm_idx = 1
	stage = REALMS[1]["stages"].size() - 1  # 筑基后期圆满
	age = 60.0  # 金丹窗口 [45, 140] 之内
	alive = true
	var inv5 := invested
	var tries5 := 0
	while realm_idx != 2 and tries5 < 100:
		realm_tries[2] = 0    # 自检不限次
		realm_lock_age = 0.0  # 自检免冷却
		qi = qi_needed() + 1.0
		_on_breakthrough()
		tries5 += 1
	checks.append(realm_idx == 2 and stage == 0)  # 破入金丹
	checks.append(invested > inv5)  # 修为如实入账

	# 5) 状态增益生效
	new_run()
	buff_mult = 1.5
	buff_seconds = 10.0
	var boosted := qi_rate()
	buff_seconds = 0.0
	var plain := qi_rate()
	checks.append(absf(boosted - plain * 1.5) < 0.01)

	# 6) 小境界突破路径
	new_run()
	root_idx = 0
	rng.seed = 20261218
	var tries := 0
	while stage == 0 and realm_idx == 0 and tries < 100:
		qi += reg().draw(maxf(qi_needed() - qi, 0.0), "玩家")
		if qi >= qi_needed():
			_on_breakthrough()
		tries += 1
	checks.append(stage >= 1)

	# 6.5) 大境界窗口：窗口内尝试，成败皆应留下正确痕迹
	new_run()
	rng.seed = 2026
	root_idx = 1
	stage = REALMS[0]["stages"].size() - 1  # 炼气九层（最后小层）
	age = 30.0  # 筑基窗口 [22, 80] 之内
	qi += reg().draw(qi_needed(), "玩家")
	_on_breakthrough()
	if realm_idx == 1:
		checks.append(lifespan >= REALM_LIFE[1])  # 境界定寿元生效
	else:
		checks.append(realm_tries[1] == 1 and realm_lock_age > 30.0)  # 失败计次+冷却
	checks.append(true)

	# 7) 数值口径
	new_run()
	checks.append(absf(qi_needed() - 160.0) < 0.01)
	stage = 8
	checks.append(absf(qi_needed() - 160.0 * pow(1.35, 8)) < 1.0)

	# 8) 经济模拟（短程；采集制下 5 分钟未必及筑基，验「经济活着」即可）
	checks.append(_run_economy_test(1500, 77, false, 10000000.0, true, 0))

	_delete_save()
	var all_ok := true
	for i in checks.size():
		if not checks[i]:
			print("FAILED check #", i + 1)
			all_ok = false
	print("=== SELF TEST: ", "PASS" if all_ok else "FAIL", " ===")
	get_tree().quit(0 if all_ok else 1)
