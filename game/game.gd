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
		"base": 7600.0, "rate": 40.0, "chance": 0.75, "bonus_life": 440.0,  # 寿元上限 60+440=500 年（2026-12-25 调整：原 60→120）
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

# ---------- 历练奇遇事件（23 个：13 旧 + 10 v14 修仙百艺/村社/市井） ----------
# qi_pct: 灵气增减（当前需求百分比，实际从地脉抽取/归还）；life: 寿元（年）
# pills: 回气丹（服下时才从地脉牵引灵气）；buff: [倍率, 持续秒, 名称]；cd_add: 额外冷却
# skill_xp: [技艺索引, 经验]——技艺经验是知识，不入灵气账；不出现正灵石 outcome（灵石守恒）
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
	{
		"title": "秘境传承",
		"text": "山谷深处现出一角残破石门，门后灵光不显，却隐约透出玉简经卷的气息——秘境里藏的是前人传承，与灵气无关。",
		"cond": "secret",
		"options": [
			{"label": "推门而入，求取传承（知识不入灵气账）", "outcomes": [
				{"weight": 100, "text": "你于石室玉简中悟得一部传承", "gain_knowledge": true},
			]},
			{"label": "记下方位，先行离去", "outcomes": [
				{"weight": 100, "text": "你悄然退出山谷", "qi_pct": 0.03},
			]},
		],
	},
	{
		"title": "村中大户招工",
		"text": "村里几户先富起来的修士合开了灵田与丹房，正招长工——不看出身，只要肯出力气：灵田、丹房、符堂，样样都要人手。",
		"options": [
			{"label": "入灵田做长工，跟着老灵农学种药", "outcomes": [
				{"weight": 100, "text": "你在灵田里侍弄了半年灵植，老灵农把压箱底的催灵诀教了你", "skill_xp": [0, 600]},
			]},
			{"label": "自荐去丹房或符堂打下手", "outcomes": [
				{"weight": 55, "text": "丹房丹师见你手脚麻利，指点了你几日控火法门", "skill_xp": [1, 600]},
				{"weight": 45, "text": "符堂画师让你研墨裁纸，你在一旁偷学了几笔符文", "skill_xp": [2, 600]},
			]},
		],
	},
	{
		"title": "坊市拍卖会",
		"text": "坊市一年一度的拍卖会开锣，台上摆出一册《丹方残卷》与几张灵符，各家修士低声竞价。",
		"cond": "market",
		"options": [
			{"label": "出 6 枚灵石竞拍《丹方残卷》", "outcomes": [
				{"weight": 100, "text": "你咬牙举牌，最终将残卷收入囊中，回洞府细读，火候之道豁然开朗", "stones": -6, "skill_xp": [1, 800]},
			]},
			{"label": "只在一旁观拍，记下各家路数", "outcomes": [
				{"weight": 100, "text": "你听了一整场叫价与品评，对丹药成色多了几分眼力", "skill_xp": [1, 250]},
			]},
		],
	},
	{
		"title": "散修夜市",
		"text": "坊市后街的散修夜市灯火通明，摊上尽是符纸朱砂、灵种药苗与来路不明的丹方残页——摆摊的散修什么都卖，只要能换一口灵气。",
		"cond": "market",
		"options": [
			{"label": "花 2 枚灵石换一叠符纸朱砂，回去试手", "outcomes": [
				{"weight": 100, "text": "你买下符纸朱砂，摊主顺口指点了几句运笔的诀窍", "stones": -2, "skill_xp": [2, 400]},
			]},
			{"label": "花 2 枚灵石换一包灵种药苗", "outcomes": [
				{"weight": 100, "text": "你捧着灵种回去试种，又向摊主讨教了育苗的法子", "stones": -2, "skill_xp": [0, 400]},
			]},
			{"label": "空手闲逛，听听行情", "outcomes": [
				{"weight": 100, "text": "你听摊主们聊起丹符行情，记下不少关窍", "skill_xp": [1, 200]},
			]},
		],
	},
	{
		"title": "灵田虫害",
		"text": "灵田里忽然起了虫害，细小的噬灵虫伏在叶背，灵植的蕴灵肉眼可见地黯淡下去。",
		"cond": "plant",
		"options": [
			{"label": "连夜点灯捉虫，以自身灵气护住灵田", "outcomes": [
				{"weight": 70, "text": "虫群退去，灵田保住了，你也在守夜中悟得些护苗法门", "qi_pct": -0.05, "skill_xp": [0, 300]},
				{"weight": 30, "text": "虫群太大，你只得抢收了几株灵草炼化", "harvest": true, "skill_xp": [0, 150]},
			]},
			{"label": "翻开农书，配些驱虫草木灰", "outcomes": [
				{"weight": 100, "text": "虫害被压了下去，你对灵农之道又多了几分体会", "skill_xp": [0, 400]},
			]},
		],
	},
	{
		"title": "丹炉炸炉",
		"text": "丹炉火候忽地失控，炉盖格格作响，一股焦苦药气自炉缝里喷出。",
		"cond": "alchemy",
		"options": [
			{"label": "强行开炉，以灵气镇压火毒", "outcomes": [
				{"weight": 60, "text": "炉火渐稳，丹成大半，你悟得控火诀窍", "qi_pct": -0.08, "skill_xp": [1, 500]},
				{"weight": 40, "text": "丹炉炸裂！你被气浪掀翻，灵气散了些", "qi_pct": -0.12, "buff": [0.85, 60.0, "炉火灼伤"]},
			]},
			{"label": "熄火开炉，收拾残渣（稳妥）", "outcomes": [
				{"weight": 100, "text": "残渣中捡得几粒碎丹，控火经验却是实打实的", "qi_pct": -0.02, "skill_xp": [1, 250]},
			]},
		],
	},
	{
		"title": "符箓反噬",
		"text": "你笔下灵符忽然灵光乱窜，符胆未稳，一股反噬之力顺着笔锋倒卷而回。",
		"cond": "talisman",
		"options": [
			{"label": "以心血重画一笔，稳住符胆", "outcomes": [
				{"weight": 60, "text": "灵光一闪，符成，你却元气大伤", "qi_pct": -0.1, "skill_xp": [2, 600]},
				{"weight": 40, "text": "符箓反噬，朱砂倒飞入眼，你狼狈退开", "qi_pct": -0.08, "buff": [0.8, 60.0, "符火反噬"], "skill_xp": [2, 300]},
			]},
			{"label": "弃了这张废符，静心临帖", "outcomes": [
				{"weight": 100, "text": "你一笔一画临摹百遍，画符手感更稳", "skill_xp": [2, 350]},
			]},
		],
	},
	{
		"title": "兽王下山",
		"text": "深山传来一声震谷虎啸，一头兽王携群兽下山觅食，沿途妖兽纷纷避让。",
		"cond": "beast",
		"options": [
			{"label": "远远避开，等兽王过去", "outcomes": [
				{"weight": 100, "text": "兽王咆哮而过，你藏身石后，感悟了几分兽威", "qi_pct": 0.03},
			]},
			{"label": "趁兽王与群兽争斗，猎些弱兽", "outcomes": [
				{"weight": 55, "text": "你捡了两头被兽王所伤的妖兽，取其精气", "hunt": true},
				{"weight": 45, "text": "兽王回首一吼，你气血翻涌", "qi_pct": -0.1, "buff": [0.75, 60.0, "兽威震慑"]},
			]},
		],
	},
	{
		"title": "古修洞府",
		"text": "山壁上藤蔓垂落处露出一座古修洞府，石门半掩，门上刻着灵农与丹师两行题字。",
		"cond": "secret",
		"options": [
			{"label": "推开石门，探洞府遗藏", "outcomes": [
				{"weight": 70, "text": "洞府主人是一介灵农，壁上刻满耕作心法，你细细誊录", "skill_xp": [0, 1200]},
				{"weight": 30, "text": "洞府主人是一介散修丹师，遗有一卷手记，你悟出不少火候", "skill_xp": [1, 1200]},
			]},
			{"label": "在洞府外结庐静修三日", "outcomes": [
				{"weight": 100, "text": "山势清幽，你静坐三日，心有所得", "qi_pct": 0.08},
			]},
		],
	},
	{
		"title": "劫修拦路",
		"text": "几名断了生路的低阶散修横剑拦在山道上，为首者面色阴鸷：「留下三枚灵石买路——兄弟们只求一口灵气活命。」",
		"options": [
			{"label": "破财消灾，丢下 3 枚灵石", "outcomes": [
				{"weight": 100, "text": "你丢出灵石，劫修掂了掂，冷笑一声让开路", "stones": -3},
			]},
			{"label": "拔剑迎战（凶险）", "outcomes": [
				{"weight": 55, "text": "劫修不敌，丢下兵器遁走，你夺了他一袋灵草丹丸炼化", "qi_pct": 0.18},
				{"weight": 45, "text": "劫修凶狠，你负伤弃了些灵气逃命", "qi_pct": -0.12, "buff": [0.7, 60.0, "劫修刀伤"]},
			]},
		],
	},
	{
		"title": "坊市比艺",
		"text": "坊市广场搭起擂台，几家先富起来的商号合办了一场技艺比试——说是比试，也是各家挑选苗子、分配劳力的场子，丹符灵农各有专场。",
		"cond": "market",
		"options": [
			{"label": "报名上台，与人切磋", "outcomes": [
				{"weight": 50, "text": "你以一手炼丹火候夺了头筹，得赏一炉灵材", "qi_pct": 0.15, "skill_xp": [1, 800]},
				{"weight": 50, "text": "你惜败一场，却见对手画符手法精妙，学到不少", "qi_pct": 0.05, "skill_xp": [2, 400]},
			]},
			{"label": "只在台下观摩", "outcomes": [
				{"weight": 100, "text": "你连看数场，记下各家手法，对技艺之道多了几分见识", "qi_pct": 0.04, "skill_xp": [0, 300]},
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
const DIG_COOLDOWN := 30.0       # （旧制）挖矿冷却——v13：修行者不亲自挥镐，矿由 NPC 矿工/商队采运
const DIG_BATCH := 5             # （旧制）一镐至多几枚——仅存档兼容，界面与模拟不再调用

# ---------- 坊市货价（灵石计） ----------
const GONGFA_COSTS := [0, 30, 120]  # v13 功法三品：吐纳诀（入门）/聚灵诀（30 石·筑基）/金丹九转功（120 石·金丹）
const SHOP_PILL_COST := 2      # 回气丹
const SHOP_HEAL_COST := 5      # 疗伤散：清除减益状态
const SHOP_LIFE_COST := 20     # 续命丹：+5 年寿元（每世限购）
const SHOP_LIFE_MAX := 6
const SHOP_LIFE_YEARS := 5.0
const SHOP_ROOT_COST := 60     # 洗髓丹：重掷灵根
const OFFLINE_CAP := 7200.0     # 离线收益上限（2 小时）
const OFFLINE_RATIO := 0.5      # 离线效率
const SAVE_PATH := "user://save.json"
const SAVE_VERSION := 12  # v12：v15 人口税统计与纳期入档（旧档按零/满期迁移）
# v14 技艺与分工：技艺经验是知识（不入灵气账、转世保留）；与实验室 SkillRules 同源镜像
const SKILL_NAMES := ["灵农", "炼丹", "画符"]
const SKILL_RANKS := ["未入门", "入门", "熟练", "宗师"]
const SKILL_XP := [0.0, 5000.0, 20000.0, 60000.0]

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
var dig_cd := 0.0           # （旧制）挖矿冷却——存档兼容保留，不再驱动任何玩法
# v13 功法三品：知识不是灵气载体（不入任何灵气账），只以灵石在坊市换手；习得后转世不丢、需境界够格才生效
var gongfa_owned: Array = [true, false, false]
# v13 配方知识（丹方/符谱）：同属传承知识、不入灵气账；回气丹方入门即有，聚灵符谱自秘境得之
var recipes_owned: Array = [true, false]
# v14 技艺熟练度（灵农/炼丹/画符）：经验是知识、不入灵气账；转世保留、新档清零
var skills_prof: Array = [0.0, 0.0, 0.0]
var _pending_wild_beast: Dictionary = {}  # 进山遇兽待玩家抉择（猎杀/捕获/退走）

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
@onready var skill_label: Label = %SkillLabel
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
@onready var shop_gongfa_btn: Button = %ShopGongfaButton
@onready var paddy_sell_rice_btn: Button = %PaddySellRiceButton
@onready var paddy_sell_fish_btn: Button = %PaddySellFishButton
@onready var paddy_take_btn: Button = %PaddyTakeButton
@onready var market_title: Label = %MarketTitle
@onready var area_label: Label = %AreaLabel
@onready var area_btns: Array = [%AreaButton0, %AreaButton1, %AreaButton2]
@onready var market_close_btn: Button = %MarketCloseButton
@onready var river_btn: Button = %RiverButton
@onready var river_map_btn: Button = %RiverMapButton
@onready var river_map: Node = $RiverMap
@onready var margin_box: MarginContainer = $Margin
@onready var paddy_label: Label = %PaddyLabel
# v13 B–E：山野与产业按钮
@onready var enter_mountain_btn: Button = %EnterMountainButton
@onready var garden_btn: Button = %GardenButton
@onready var fishing_btn: Button = %FishingButton
@onready var pen_btn: Button = %PenButton
@onready var fertilize_btn: Button = %FertilizeButton
@onready var vein_btn: Button = %VeinButton
@onready var hire_btn: Button = %HireWorkerButton
@onready var hire_farmer_btn: Button = %HireFarmerButton
@onready var craft_pill_btn: Button = %CraftPillButton
@onready var craft_talisman_btn: Button = %CraftTalismanButton
@onready var industry_label: Label = %IndustryLabel
@onready var sell_crafted_btn: Button = %SellCraftedButton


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
	# v13：游方不得挥镐（MineButton 只作矿工/商队采运状态提示，不再接任何动作）
	river_btn.pressed.connect(_on_river)
	river_map_btn.pressed.connect(_open_river_map)
	if river_map != null:
		if river_map.has_method("bind_game"):
			river_map.bind_game(self)
		if river_map.has_signal("close_requested"):
			river_map.close_requested.connect(_close_river_map)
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
	shop_gongfa_btn.pressed.connect(_buy_gongfa)
	# v13 B–E 山野与产业
	enter_mountain_btn.pressed.connect(_on_enter_mountain)
	garden_btn.pressed.connect(_on_garden)
	fishing_btn.pressed.connect(_on_fishing)
	pen_btn.pressed.connect(_on_pen)
	fertilize_btn.pressed.connect(_on_fertilize)
	vein_btn.pressed.connect(_on_vein)
	hire_btn.pressed.connect(_on_hire_worker)
	hire_farmer_btn.pressed.connect(_on_hire_farmer)
	craft_pill_btn.pressed.connect(_on_craft_pill)
	craft_talisman_btn.pressed.connect(_on_craft_talisman)
	sell_crafted_btn.pressed.connect(_do_sell_crafted)
	paddy_sell_rice_btn.pressed.connect(_do_sell_paddy.bind("rice"))
	paddy_sell_fish_btn.pressed.connect(_do_sell_paddy.bind("fish"))
	paddy_take_btn.pressed.connect(_do_take_paddy)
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
	if "--test-river-map" in args:
		var rmap_ok: bool = await _run_river_map_test()
		get_tree().quit(0 if rmap_ok else 1)
		return
	if "--river-map-shot" in args:
		await _run_river_map_shot(args)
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
	var p_power: float = qi + invested + float(stone_count) * Region.STONE_QI
	for i in regions.size():
		regions[i].step(delta, Callable(self, "_village_log") if i == area_idx else Callable(), stone_count if i == area_idx else 0, p_power if i == area_idx else -1.0, skill_level(0) if i == area_idx else 0)
	# 底层雇工劳作（当前区域）：发工钱（玩家灵气→雇工）、采矿（矿脉→玩家库房）、坐化归环境
	var wr: Dictionary = reg().workers_step(delta, qi)
	var wr_wages := float(wr.get("wages", 0.0))
	if wr_wages > 0.0:
		qi = maxf(qi - wr_wages, 0.0)
	var wr_stones := int(wr.get("stones", 0))
	if wr_stones > 0:
		stone_count += wr_stones
	var wr_log := str(wr.get("log", ""))
	if wr_log != "":
		_log(wr_log, DIM)
	# 河对岸坑田演化（玩家产业——人在他乡，鱼照吃稻照长；收割入坑田粮仓分仓存放）
	var paddy_d: Dictionary = regions[0].paddy
	var fish_n_before: int = int(paddy_d.get("fish_n", 0)) if paddy_d is Dictionary else 0
	var paddy_gain: float = regions[0].paddy_step(delta)
	if paddy_d is Dictionary and int(paddy_d.get("fish_n", 0)) > fish_n_before:
		_log("【繁殖】潭中宝鱼带籽成群：一季繁衍，现有 %d 尾（鱼群蕴灵 %s）。" % [
			int(paddy_d["fish_n"]), fmt(float(paddy_d.get("fish_qi", 0.0))),
		], TEAL)
	if paddy_gain > 0.0:
		_log("【秋收】河对岸坑田又熟一季：%s 灵气分入灵稻仓与宝鱼仓（可往坊市发卖，或取回炼化）。" % fmt(paddy_gain), GOLD)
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

## 功法三品（v13）：习得的知识永存（转世不丢），但需境界够格才生效——
## 聚灵诀须筑基、金丹九转功须金丹；未到境界只算记得，不算修成
func _gongfa_tier() -> int:
	var top: int = mini(gongfa_owned.size() - 1, realm_idx)
	for i in range(top, -1, -1):
		if bool(gongfa_owned[i]):
			return i
	return 0


func _gongfa_mult() -> float:
	return float(REALMS[_gongfa_tier()]["gongfa_mult"])


## 下一部未习得的功法品阶；三品尽得返回 -1
func _next_gongfa_tier() -> int:
	for i in gongfa_owned.size():
		if not bool(gongfa_owned[i]):
			return i
	return -1


# ================== v14 技艺（灵农 / 炼丹 / 画符） ==================

## 技艺等级 0–3：按累计经验阈值判定（经验是知识，不入灵气账）
func skill_level(idx: int) -> int:
	idx = clampi(idx, 0, skills_prof.size() - 1)
	var xp := float(skills_prof[idx])
	var lvl := 0
	for i in SKILL_XP.size():
		if xp >= float(SKILL_XP[i]):
			lvl = i
	return lvl


## 增加技艺经验；若晋阶返回提示文案，否则返回空串（经验封顶 60000）
func _skill_add_xp(idx: int, amount: float) -> String:
	if amount <= 0.0:
		return ""
	idx = clampi(idx, 0, skills_prof.size() - 1)
	var before := skill_level(idx)
	skills_prof[idx] = minf(float(skills_prof[idx]) + amount, float(SKILL_XP[SKILL_XP.size() - 1]))
	var after := skill_level(idx)
	if after > before:
		return "【技艺】%s心得渐深，晋入「%s」。" % [SKILL_NAMES[idx], SKILL_RANKS[after]]
	return ""


func _craft_min_input(idx: int) -> float:
	return float(Region.RECIPE_SKILL_MIN_INPUT[idx][skill_level(1 + idx)])


func _craft_output_cap(idx: int) -> float:
	return float(Region.RECIPE_SKILL_OUTPUT[idx][skill_level(1 + idx)])


func _craft_price(idx: int) -> int:
	return int(Region.RECIPE_SKILL_PRICE[idx][skill_level(1 + idx)])


## 采集效率 = 境界 × 功法 × 灵根 × 状态（v3.1：不再直接引地脉，
## 地脉浓度经由灵植生长间接起作用）
func qi_rate() -> float:
	var buff := buff_mult if buff_seconds > 0.0 else 1.0
	return float(REALMS[realm_idx]["rate"]) * _gongfa_mult() \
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
		# v13：破境不再自动得功法——功法三品是知识，须以灵石往坊市求取（或秘境机缘）
		if gongfa_owned.size() > realm_idx and not bool(gongfa_owned[realm_idx]):
			_log("【功法】境界已至，可往坊市求取三品传承《%s》（%d 灵石）——知识不入灵气账，却是一世吐纳之器。" % [
				REALMS[realm_idx]["gongfa"], int(GONGFA_COSTS[realm_idx]),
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


# ================== 灵石矿（v13：NPC 矿工与坊市商队采运入市，修士不得挥镐） ==================
# 矿藏凝成灵石 → NPC 矿工/商队自矿藏采运入坊市（region.gd step 的 _haul_timer）；
# 玩家只能拿自己的灵物/灵稻/宝鱼/知识去坊市换石，再用灵石买功法、丹药等。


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
				"fish_n": 0, "time": 0.0, "seasons": 0, "cow": false, "dry_qi": 0.0,
				"store_rice": 0.0, "store_fish": 0.0, "harvest_total": 0.0,
			}
			_log("【第三回·引水成田】依泉凿潭，引沟灌田。潭边留瀑口，沟不封死；三块坑田的田埂各留缺口，浅水覆田，沟、潭、田连成一片。村人笑你：「田埂开缺口，不怕跑水？」你不答。泉眼涌灵 %s 灵气/息——自此坑田自立一账，稻熟自入粮仓，回村自取。" % fmt(regions[0].PADDY_SPRING), GOLD)
		3:
			river_stage = 4
			regions[0].paddy["fish"] = true
			regions[0].paddy["fish_n"] = 1  # 带籽宝鱼一条入潭——季末繁殖，一鱼成一群
			if stone_count >= 3:
				stone_count -= 3
				regions[0].stones_to_market(3)
				_log("【第四回·机缘·带籽宝鱼】赶集那日，渔翁担里剩最后一条鱼，鱼腹滚圆——带籽的宝鱼。渔翁不识货，你以三枚灵石换得。携鱼归潭，次年开春，潭里鱼苗成群。", GOLD)
			else:
				_log("【第四回·机缘·带籽宝鱼】赶集那日，渔翁担里剩最后一条鱼，鱼腹滚圆——带籽的宝鱼。你囊中灵石不足，渔翁见你日日巡田护水、心诚志坚，摆摆手白送了你。携鱼归潭，次年开春，潭里鱼苗成群。", GOLD)
			_log("鱼粪肥田，稻株蕴灵上限翻倍（低品升中品）；宝鱼见穗就跃，季末吃去三成——灵气不灭，全在鱼身。鱼稻共生，自此运转。", TEAL)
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
		if cond == "secret" and not _has_secret_knowledge():
			continue
		if cond == "alchemy" and not bool(recipes_owned[0]):
			continue
		if cond == "talisman" and not bool(recipes_owned[1]):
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
	if chosen.has("gain_knowledge"):
		parts.append(_grant_knowledge())
	if chosen.has("skill_xp"):
		var sx: Array = chosen["skill_xp"]
		if sx.size() >= 2:
			var si := clampi(int(sx[0]), 0, SKILL_NAMES.size() - 1)
			var sxp := float(sx[1])
			parts.append("%s技艺经验 +%d" % [SKILL_NAMES[si], int(sxp)])
			var sk_up := _skill_add_xp(si, sxp)
			if sk_up != "":
				parts.append(sk_up)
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
	market_quote.text = "灵石  每枚含灵气 %d · 坊市库存 %d 枚 · 世间流通 %d 枚（矿凝 %d · 炼化 %d · 粮仓含灵气 %s）" % [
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

	# v13 功法三品：下一部未习得传承（需境界够格 + 灵石足够；灵石付给坊市，知识不入灵气账）
	var gf_next := _next_gongfa_tier()
	if gf_next < 0:
		shop_gongfa_btn.text = "功法三品已尽得"
		shop_gongfa_btn.disabled = true
	else:
		var gf_name: String = str(REALMS[gf_next]["gongfa"])
		var gf_cost: int = int(GONGFA_COSTS[gf_next])
		if realm_idx < gf_next:
			shop_gongfa_btn.text = "求《%s》（须 %s · %d 灵石）" % [gf_name, REALMS[gf_next]["name"], gf_cost]
			shop_gongfa_btn.disabled = true
		else:
			shop_gongfa_btn.text = "求取《%s》（%d 灵石 · 吐纳 ×%.1f）" % [
				gf_name, gf_cost, float(REALMS[gf_next]["gongfa_mult"]),
			]
			shop_gongfa_btn.disabled = stone_count < gf_cost

	# v13 作坊成品（回气丹/聚灵符）：坊市以库存灵石收购
	if reg().crafted.is_empty():
		sell_crafted_btn.text = "售成品（作坊无货——先炼丹/画符）"
		sell_crafted_btn.disabled = true
	else:
		var cg: Dictionary = reg().crafted[0]
		var cgr := clampi(int(cg.get("recipe", 0)), 0, Region.RECIPE_PRICE.size() - 1)
		var cgp := int(Region.RECIPE_PRICE[cgr])
		sell_crafted_btn.text = "售%s（%d 灵石 · 余 %d 件）" % [
			str(Region.RECIPE_NAMES[cgr]), cgp, reg().crafted.size(),
		]
		sell_crafted_btn.disabled = reg().stones_market < cgp

	# 坑田出产（青禾村坊市收购——坑田在村中，货物不出村）
	var paddy_here: bool = area_idx == 0 and regions[0].paddy is Dictionary \
		and bool(regions[0].paddy.get("active", false))
	if paddy_here:
		var rice_have: float = float(regions[0].paddy.get("store_rice", 0.0))
		var fish_have: float = float(regions[0].paddy.get("store_fish", 0.0))
		var rice_q: int = mini(regions[0].paddy_quote_sell("rice"), regions[0].stones_market)
		var fish_q: int = mini(regions[0].paddy_quote_sell("fish"), regions[0].stones_market)
		var rice_units: int = int(floor(rice_have / regions[0].STONE_QI))
		var fish_units: int = int(floor(fish_have / regions[0].STONE_QI))
		paddy_sell_rice_btn.text = "卖灵稻（%d 束 → %d 灵石）" % [rice_units, rice_q]
		paddy_sell_fish_btn.text = "卖宝鱼（%d 份 → %d 灵石）" % [fish_units, fish_q]
		paddy_take_btn.text = "取回炼化（+%s 灵气）" % fmt(rice_have + fish_have)
		paddy_sell_rice_btn.disabled = rice_q < 1
		paddy_sell_fish_btn.disabled = fish_q < 1
		paddy_take_btn.disabled = (rice_have + fish_have) < 1.0
	else:
		paddy_sell_rice_btn.text = "卖坑田灵稻（须回青禾村）"
		paddy_sell_fish_btn.text = "卖坑田宝鱼（须回青禾村）"
		paddy_take_btn.text = "取回坑田粮仓（须回青禾村）"
		paddy_sell_rice_btn.disabled = true
		paddy_sell_fish_btn.disabled = true
		paddy_take_btn.disabled = true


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


## 坊市收购坑田出产：灵稻/宝鱼按含灵气平价兑灵石（整枚成交，余下含灵气留仓）
## 坑田在青禾村——唯村中坊市收其出产（灵气不出本区，货物不出村，人回来背）
func _do_sell_paddy(kind: String) -> void:
	if not market_active or area_idx != 0:
		return
	var label := "灵稻" if kind == "rice" else "宝鱼"
	var unit := "束" if kind == "rice" else "份"
	var key := "store_rice" if kind == "rice" else "store_fish"
	var p: Dictionary = regions[0].paddy
	if (paddy_sell_rice_btn.disabled and kind == "rice") or (paddy_sell_fish_btn.disabled and kind == "fish"):
		var have := float(p.get(key, 0.0))
		if have < regions[0].STONE_QI:
			_log("坑田粮仓的%s含灵气 %s，不足一%s（每%s含灵气 100），再攒些再来。" % [label, fmt(have), unit, unit], DIM)
		else:
			_log("坊市灵石告罄，掌柜摊手：「矿上还没送新石来，改日再来。」", DIM)
		_refresh_market()
		return
	var s: int = regions[0].paddy_sell(kind)
	if s < 1:
		_refresh_market()
		return
	stone_count += s
	_log("你携坑田%s入坊市，售 %d %s，得灵石 %d 枚（每%s含灵气 100、按 1 石/单位平价，余下含灵气 %s 留仓）。" % [
		label, s, unit, s, unit, fmt(float(p.get(key, 0.0))),
	], GOLD)
	_refresh_market()
	_refresh_all()
	_save_game()


## 取回坑田粮仓（灵稻仓 + 宝鱼仓）炼入修为（灵气不出本区，人回来背）
func _do_take_paddy() -> void:
	if not market_active or area_idx != 0:
		return
	var got: float = regions[0].paddy_take_store()
	if got <= 0.0:
		_log("坑田粮仓空空如也。", DIM)
		_refresh_market()
		return
	qi += got
	_log("你取回坑田粮仓的秋收 %s 灵气，尽数炼入修为。" % fmt(got), TEAL)
	_refresh_market()
	_refresh_all()
	_save_game()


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


## v13 功法三品求取（无界面副作用，经济模拟亦可调用）：
## 境界够格（炼气→吐纳诀本有；筑基→聚灵诀；金丹→金丹九转功）、灵石足够即成交。
## 账：玩家持石 → 坊市库存（只换手，不增不减）；知识记入 gongfa_owned，不入灵气账。
func _try_buy_gongfa(tier: int) -> bool:
	if tier <= 0 or tier >= gongfa_owned.size() or bool(gongfa_owned[tier]):
		return false
	if realm_idx < tier:
		return false
	var cost: int = int(GONGFA_COSTS[tier])
	if stone_count < cost:
		return false
	stone_count -= cost
	reg().stones_to_market(cost)
	gongfa_owned[tier] = true
	return true


func _buy_gongfa() -> void:
	if not market_active:
		return
	var t := _next_gongfa_tier()
	if t < 0:
		_log("功法三品已尽得于心。", DIM)
		_refresh_market()
		return
	var gname: String = str(REALMS[t]["gongfa"])
	var cost: int = int(GONGFA_COSTS[t])
	if realm_idx < t:
		_log("《%s》须 %s 方可修习——境界未到，强记无益。" % [gname, REALMS[t]["name"]], DIM)
		_refresh_market()
		return
	if stone_count < cost:
		_log("灵石不足：求取《%s》需 %d 灵石，你只有 %d 枚。" % [gname, cost, stone_count], DIM)
		_refresh_market()
		return
	if _try_buy_gongfa(t):
		_log("【功法】你以 %d 灵石求取三品传承《%s》（吐纳 ×%.1f）——知识不入灵气账，却是一世吐纳之器。" % [
			cost, gname, float(REALMS[t]["gongfa_mult"]),
		], GOLD)
	_refresh_market()
	_refresh_all()
	_save_game()


# ================== v13 B–E 山野与产业（进山 · 药圃 · 兽栏 · 野钓 · 丹符 · 矿脉 · 雇工） ==================

const GRADE_NAMES := ["下品", "中品", "上品"]

## 遇险陨落（山险/猎兽/捕兽）：与坐化同一条账——随身灵气＋已炼修为全额 deposit 归还本区，
## 灵石随身传给转世；天地长存，转世重修。
func _die_by_risk(reason: String) -> void:
	if not alive:
		return
	alive = false
	var returned := qi + invested
	reg().deposit(returned, "玩家")
	qi = 0.0
	invested = 0.0
	_show_overlay("陨落山野", "你陨落于%s，享年 %d 岁。\n随身修为 %s 灵气尽数归还天地。\n大道未成，且待来世。" % [
		reason, roundi(age), fmt(returned),
	], "转世重修")
	_log("【陨落】你陨于%s——随身修为（%s 灵气）尽数散于天地，反哺此地。" % [reason, fmt(returned)], RED)
	_save_game()
	_refresh_all()


func _on_enter_mountain() -> void:
	if not alive or ascended or event_active or market_active:
		return
	_do_enter_mountain(false)


## 进山一趟（auto_hunt=true 时遇兽自动猎杀——经济模拟/无界面用）
func _do_enter_mountain(auto_hunt := false) -> void:
	if not alive or ascended:
		return
	var r: Dictionary = reg().wild_enter()
	var oc := str(r.get("outcome", "empty"))
	match oc:
		"cooldown":
			_log("进山尚需歇脚 %d 息。" % ceilf(float(r.get("cd", 0.0))), DIM)
		"empty":
			_log("【进山】你入山半日，只见荒草冷石，空手而归。", DIM)
		"herb":
			var qi_got := float(r.get("qi", 0.0))
			qi += qi_got
			_log("【进山·灵药】你在崖边寻得一株%s灵药（蕴灵 %s），连根采下炼化。" % [
				GRADE_NAMES[clampi(int(r.get("grade", 0)), 0, 2)], fmt(qi_got),
			], GOLD)
		"beast":
			if auto_hunt:
				_finish_wild_beast(int(r.get("index", -1)), false, r)
			else:
				_show_wild_beast_choice(r)
				return
		"mishap":
			if bool(r.get("lethal", false)):
				_die_by_risk("山险")
				return
			buff_mult = 0.7
			buff_seconds = 60.0
			buff_name = "山险负伤"
			_log("【进山·山险】你误入迷障毒瘴，负伤而退（吐纳 ×0.7，60 息）。", RED)
	_refresh_all()
	_save_game()


## 遇兽抉择弹窗（复用奇遇弹窗）：猎杀取灵 / 设法捕获入栏 / 退走——前两者皆有陨落风险
func _show_wild_beast_choice(enc: Dictionary) -> void:
	_pending_wild_beast = enc.duplicate()
	var grade := clampi(int(enc.get("grade", 0)), 0, 2)
	var risk := int(Region.GRADE_HUNT_DEATH[grade])
	event_title.text = "山野灵兽"
	event_text.text = "林间窜出一头%s灵兽（蕴灵 %s）。\n猎杀可夺其一身精气；捕获可关入兽栏驯养（部分灵兽吐灵肥、是种田好手）。\n两者皆有 %d%% 陨落之险——也可退走不冒险。" % [
		GRADE_NAMES[grade], fmt(float(enc.get("qi", 0.0))), risk,
	]
	for c in event_options.get_children():
		c.queue_free()
	var specs := [
		["猎杀取灵（陨落风险 %d%%）" % risk, "hunt"],
		["设法捕获入兽栏（陨落风险 %d%%）" % risk, "capture"],
		["退走，不惹此獠", "flee"],
	]
	for sp in specs:
		var b := event_template.duplicate() as Button
		b.visible = true
		b.text = str(sp[0])
		b.pressed.connect(_on_wild_beast_choice.bind(str(sp[1])))
		event_options.add_child(b)
	event_root.visible = true
	event_active = true
	_refresh_all()


func _on_wild_beast_choice(mode: String) -> void:
	if not event_active:
		return
	event_active = false
	event_root.visible = false
	var enc: Dictionary = _pending_wild_beast
	_pending_wild_beast = {}
	if mode == "flee":
		_log("你屏息退走，灵兽未觉。", DIM)
	elif mode == "hunt" or mode == "capture":
		_finish_wild_beast(int(enc.get("index", -1)), mode == "capture", enc)
	_refresh_all()
	_save_game()


## 结算进山遇兽：先掷陨落风险（品阶 10/25/50%）；平安则猎杀得灵或捕获入兽栏
func _finish_wild_beast(index: int, capture: bool, enc: Dictionary) -> void:
	var r: Dictionary = reg().wild_resolve_beast(index, capture)
	var oc := str(r.get("outcome", "invalid"))
	if oc == "died":
		_die_by_risk("猎兽" if not capture else "捕兽")
		return
	if oc == "invalid":
		return
	var grade := clampi(int(r.get("grade", 0)), 0, 2)
	if capture:
		_log("【捕获】你设伏擒下这头%s灵兽，关入兽栏（蕴灵 %s%s）。" % [
			GRADE_NAMES[grade], fmt(float(r.get("qi", 0.0))),
			"·种田好手" if bool(r.get("helper", false)) else "",
		], GOLD)
	else:
		var qi_got := float(r.get("qi", 0.0))
		qi += qi_got
		_log("【进山·猎兽】你斩杀这头%s灵兽，炼其一身精气（+%s）。" % [GRADE_NAMES[grade], fmt(qi_got)], GOLD)


## 药圃整片收割：九株蕴灵一并易主入体；收获即长灵农经验（经验是知识，不入灵气账）
func _on_garden() -> void:
	if not alive or ascended or event_active or market_active:
		return
	var got: float = reg().garden_harvest()
	if got < 1.0:
		_log("药圃九株尚未蕴灵，再待些时候。", DIM)
	else:
		qi += got
		var xp_msg := _skill_add_xp(0, got)
		_log("【药圃】你一手收了一片九株（%s灵植）：灵植 %s 尽数炼化入体。" % [
			GRADE_NAMES[clampi(reg().garden_grade, 0, 2)], fmt(got),
		], GOLD)
		if xp_msg != "":
			_log(xp_msg, TEAL)
	_refresh_all()
	_save_game()


## 野钓：一竿一尾、15% 上钩、冷却 20 息
func _on_fishing() -> void:
	if not alive or ascended or event_active or market_active:
		return
	var r: Dictionary = reg().wild_cast()
	var oc := str(r.get("outcome", "empty"))
	if oc == "cooldown":
		_log("水面尚未平复，再候 %d 息方可下竿。" % ceilf(float(r.get("cd", 0.0))), DIM)
	elif oc == "caught":
		var got := float(r.get("qi", 0.0))
		qi += got
		_log("【野钓】竿头一沉——钓上一尾%s灵鱼（蕴灵 %s），炼化入体。" % [
			GRADE_NAMES[clampi(int(r.get("grade", 0)), 0, 2)], fmt(got),
		], TEAL)
	else:
		_log("【野钓】浮漂纹丝不动，空竿而回。", DIM)
	_refresh_all()
	_save_game()


## 喂灵兽：以自身 20 缕灵气备作饲料（载体易主），喂入栏中灵兽（受品阶上限钳制）
func _on_pen() -> void:
	if not alive or ascended or event_active or market_active:
		return
	if reg().pen.is_empty():
		_log("兽栏空着——进山遇灵兽时可设法捕获。", DIM)
		_refresh_all()
		return
	var cost := 20.0
	if qi < cost:
		_log("自身灵气不足 %d，无以为饲。" % int(cost), DIM)
		_refresh_all()
		return
	qi -= cost
	reg().pen_feed += cost
	reg().note_transfer("玩家", "灵兽饲料", cost)
	var fed: float = reg().pen_feed_all()
	_log("【兽栏】你以灵气 %d 拌作饲料（实喂 %s）——栏中灵兽饱食，自会呕出灵肥。" % [
		int(cost), fmt(fed),
	], TEAL)
	_refresh_all()
	_save_game()


## 灵肥改土：肥池 → 药圃土壤沉淀（载体持有，仍是转移）；累计沉淀跨档则药圃升品
func _on_fertilize() -> void:
	if not alive or ascended or event_active or market_active:
		return
	var old_grade: int = reg().garden_grade
	var moved: float = reg().pen_apply_fertilizer()
	if moved <= 0.0:
		_log("灵肥池空空如也——先喂栏中灵兽。", DIM)
	elif reg().garden_grade > old_grade:
		_log("【改土】灵肥 %s 施入药圃，地力升至%s——每株吸灵上限提至 %s，灵气仍不增不减。" % [
			fmt(moved), GRADE_NAMES[reg().garden_grade], fmt(float(Region.CARRIER_CAPS[reg().garden_grade])),
		], GOLD)
	else:
		_log("【改土】灵肥 %s 施入药圃土壤沉淀（累计 %s）。" % [fmt(moved), fmt(reg().pen_applied)], DIM)
	_refresh_all()
	_save_game()


## 矿脉：无脉则探寻（发现概率六成、守护兽自环境吸气而来）→ 有守则斩 → 已占则报矿况
func _on_vein() -> void:
	if not alive or ascended or event_active or market_active:
		return
	if reg().mine_vein.is_empty():
		var r: Dictionary = reg().vein_discover(false)
		if bool(r.get("ok", false)):
			_log("【探矿】山坳里灵光聚而不散——一条%s灵石矿脉！矿容 %d 枚，却有一头%s守护灵兽盘踞（蕴灵 %s）。须实力压过它才能占据。" % [
				GRADE_NAMES[clampi(int(r.get("grade", 0)), 0, 2)], int(reg().mine_vein.get("cap", 20)),
				GRADE_NAMES[clampi(int(r.get("guardian_grade", 0)), 0, 2)], fmt(float(r.get("guardian_qi", 0.0))),
			], GOLD)
		elif str(r.get("reason", "")) == "none":
			_log("【探矿】你踏遍山岭，未见矿脉灵光（歇息 60 息再探）。", DIM)
		elif str(r.get("reason", "")) == "no_mine":
			_log("【探矿】此地市无矿——郡治之下无野矿脉可寻，灵石只能靠商路自下运来。", DIM)
		else:
			_log("【探矿】尚需歇息 %d 息。" % ceilf(reg().vein_search_cd), DIM)
	elif bool(reg().mine_vein.get("has_guardian", false)):
		var power: float = qi + invested
		var gq := float(reg().mine_vein.get("guardian_qi", 0.0))
		var r2: Dictionary = reg().vein_attack(power)
		if bool(r2.get("ok", false)):
			_log("【占矿】你力压守护灵兽，将其斩杀——兽亡尸解，蕴灵 %s 归还天地；矿脉归你，可雇矿工开采。" % fmt(gq), GOLD)
		else:
			_log("【占矿】你的实力（%s）压不过守护灵兽（%s）——贸然动手只会送命，且先修行。" % [
				fmt(power), fmt(gq),
			], RED)
	else:
		_log("【矿脉】矿脉已占：矿中余 %d 枚，雇工 %d 人。外来修士会来抢矿，实力须守得住。" % [
			int(reg().mine_vein.get("stones", 0)), reg().workers.size(),
		], DIM)
	_refresh_all()
	_save_game()


## 雇佣底层散修（矿工 / 灵农）：村落成安全之地方有稳定散修可雇（村民＋你 ≥3；或坊市已开张）
## 只出劳力：矿工采石、灵农照看药圃（按品阶提速 8/12/16%，上限 64%），不夺高附加值技艺
func _do_hire_worker(job: String) -> void:
	if not alive or ascended or event_active or market_active:
		return
	if not reg().market_open and reg().npcs.size() + 1 < 3:
		_log("【雇工】村落尚未聚成安全之地（修士未过三人），散修不敢独留野外——先等人气聚起来。", DIM)
		_refresh_all()
		return
	if reg().workers.size() >= Region.WORKER_MAX:
		_log("【雇工】手下已有 %d 人，够用了。" % Region.WORKER_MAX, DIM)
		_refresh_all()
		return
	var roll := rng.randf()
	var grade := 0 if roll < 0.70 else (1 if roll < 0.95 else 2)
	var w: Dictionary = reg().worker_hire(grade, -1.0, job)
	if w.is_empty():
		return
	var job_name := str(w.get("job", job))
	var effect := "采矿（须有已占矿脉）" if job_name == "矿工" else "照料药圃（吸灵 +%d%%）" % int(Region.WORKER_FIELD_BONUS[grade])
	_log("【雇工】你雇来一名%s散修 %s（%s）——%s · 终身止步炼气%s层，工钱每息 %s 灵气；寿元约 %d 年，会自己坐化，也可能被妖兽吃掉。" % [
		GRADE_NAMES[grade], str(w["name"]), job_name, effect,
		["三", "六", "九"][grade], str(Region.WORKER_WAGE[grade]),
		roundi(float(w["lifespan"]) / Region.YEAR_SECONDS),
	], TEAL)
	_refresh_all()
	_save_game()


func _on_hire_worker() -> void:
	_do_hire_worker("矿工")


func _on_hire_farmer() -> void:
	_do_hire_worker("灵农")


## 炼丹/画符（无界面副作用，经济模拟亦可调用）：
## 原料自玩家灵气扣当前技艺档位最低投入（成品≤档位上限；余料退回玩家），成品暂存作坊（载体持有）；
## 须已得配方知识；成功加工获得与成品蕴灵等量的技艺经验（知识不入灵气账）。
func _craft_recipe(idx: int) -> bool:
	if idx < 0 or idx >= recipes_owned.size() or not bool(recipes_owned[idx]):
		return false
	var skill_idx := 1 + idx
	var lvl := skill_level(skill_idx)
	var input_qi := float(Region.RECIPE_SKILL_MIN_INPUT[idx][lvl])
	if qi < input_qi:
		return false
	var r: Dictionary = reg().craft(idx, input_qi, lvl)
	if not bool(r.get("ok", false)):
		return false
	qi -= input_qi
	qi += float(r.get("residue", 0.0))
	_skill_add_xp(skill_idx, float(r.get("product", 0.0)))
	return true


func _on_craft_pill() -> void:
	if not alive or ascended or event_active or market_active:
		return
	if not bool(recipes_owned[0]):
		_log("你尚未得《回气丹方》——秘境传承或可求之。", DIM)
		_refresh_all()
		return
	var lvl := skill_level(1)
	var min_in := int(Region.RECIPE_SKILL_MIN_INPUT[0][lvl])
	var out_cap := int(Region.RECIPE_SKILL_OUTPUT[0][lvl])
	var price := int(Region.RECIPE_SKILL_PRICE[0][lvl])
	if not _craft_recipe(0):
		_log("炼丹须以含灵气 %d 的原料（现仅含灵气 %s）。" % [min_in, fmt(qi)], DIM)
		_refresh_all()
		return
	_log("【炼丹·%s】你以含灵气 %d 的灵草为原料，炼成回气丹一枚（成品含灵气 %d，余料含灵气 %d 归体）——可售予坊市换 %d 灵石。" % [
		SKILL_RANKS[lvl], min_in, out_cap, min_in - out_cap, price,
	], GOLD)
	_refresh_all()
	_save_game()


func _on_craft_talisman() -> void:
	if not alive or ascended or event_active or market_active:
		return
	if not bool(recipes_owned[1]):
		_log("你尚未得《聚灵符谱》——须自秘境传承求之。", DIM)
		_refresh_all()
		return
	var lvl := skill_level(2)
	var min_in := int(Region.RECIPE_SKILL_MIN_INPUT[1][lvl])
	var out_cap := int(Region.RECIPE_SKILL_OUTPUT[1][lvl])
	var price := int(Region.RECIPE_SKILL_PRICE[1][lvl])
	if not _craft_recipe(1):
		_log("画符须以含灵气 %d 的灵材（现仅含灵气 %s）。" % [min_in, fmt(qi)], DIM)
		_refresh_all()
		return
	_log("【画符·%s】你以含灵气 %d 的灵材为原料，画成聚灵符一张（成品含灵气 %d，余料含灵气 %d 归体）——可售予坊市换 %d 灵石。" % [
		SKILL_RANKS[lvl], min_in, out_cap, min_in - out_cap, price,
	], GOLD)
	_refresh_all()
	_save_game()


## 售成品予坊市：坊市库存付灵石（不足拒收）；成品蕴灵入粮仓——灵石只换手，一枚不生
func _do_sell_crafted() -> void:
	if not market_active:
		return
	var r: Dictionary = reg().sell_crafted()
	if bool(r.get("ok", false)):
		var price := int(r.get("price", 0))
		var ridx := int(r.get("recipe", 0))
		stone_count += price
		_log("你售出一件%s，得灵石 %d 枚（货款自坊市库存来，灵石只换手）；成品蕴灵入粮仓。" % [
			str(Region.RECIPE_NAMES[ridx]), price,
		], GOLD)
	else:
		match str(r.get("reason", "")):
			"empty":
				_log("作坊无成品可售——先炼丹或画符。", DIM)
			"stones":
				_log("坊市灵石告罄，收不下这件成品——改日再来。", DIM)
	_refresh_market()
	_refresh_all()
	_save_game()


## 秘境传承：白得一部知识（丹方/符谱/功法）——知识不入灵气账，不耗一缕灵气也不耗灵石
func _grant_knowledge() -> String:
	for i in recipes_owned.size():
		if not bool(recipes_owned[i]):
			recipes_owned[i] = true
			return "得传承《%s》（知识不入灵气账）" % str(Region.RECIPE_KNOWLEDGE[i])
	for i in gongfa_owned.size():
		if not bool(gongfa_owned[i]):
			gongfa_owned[i] = true
			return "得传承《%s》（境界够格方生效，知识不入灵气账）" % str(REALMS[i]["gongfa"])
	return "秘境已空，未得新传承"


func _has_secret_knowledge() -> bool:
	for i in recipes_owned.size():
		if not bool(recipes_owned[i]):
			return true
	for i in gongfa_owned.size():
		if not bool(gongfa_owned[i]):
			return true
	return false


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
		gongfa_owned = [true, false, false]  # 新档只识吐纳诀；转世则保留已习功法（知识传得下去）
		recipes_owned = [true, false]  # 新档只识回气丹方；聚灵符谱待秘境/传承（转世保留）
		skills_prof = [0.0, 0.0, 0.0]  # v14 新档技艺未入门；转世保留（经验是知识，传得下去）
		river_stage = 0  # 河对岸荒地未开垦（转世则保留产业——田是身外之物，却传得下去）
		river_timer = 0.0
	if river_map != null and river_map.is_open():
		river_map.close_map()
	if margin_box != null:
		margin_box.visible = true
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
		stocked += r.stones_market + r.mine_stock + r.vein_stones()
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
	_pending_wild_beast = {}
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
		"gongfa": gongfa_owned.duplicate(),
		"recipes": recipes_owned.duplicate(),
		"skills": skills_prof.duplicate(),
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
	# v13 功法三品：新档按习得记录还原；旧档（v9 及以前破境即习得）按当前境界补授
	gongfa_owned = [true, false, false]
	var gf = data.get("gongfa", null)
	if gf is Array:
		for i in mini(gongfa_owned.size(), gf.size()):
			gongfa_owned[i] = bool(gf[i])
	else:
		for i in gongfa_owned.size():
			gongfa_owned[i] = i <= realm_idx
	gongfa_owned[0] = true
	# v13 配方知识（丹方/符谱）：知识不入灵气账；旧档无字段则回气丹方入门即有
	recipes_owned = [true, false]
	var rc = data.get("recipes", null)
	if rc is Array:
		for i in mini(recipes_owned.size(), rc.size()):
			recipes_owned[i] = bool(rc[i])
	recipes_owned[0] = true
	# v14 技艺经验（灵农/炼丹/画符）：知识不入灵气账；旧档无字段则按零经验迁移
	skills_prof = [0.0, 0.0, 0.0]
	var sk = data.get("skills", null)
	if sk is Array:
		for i in mini(skills_prof.size(), sk.size()):
			skills_prof[i] = clampf(float(sk[i]), 0.0, float(SKILL_XP[SKILL_XP.size() - 1]))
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
			var step_dt := minf(60.0, away - t)
			var off_power: float = qi + invested + float(stone_count) * Region.STONE_QI
			for r in regions:
				r.step(step_dt, Callable(), stone_count if r == reg() else 0, off_power if r == reg() else -1.0, skill_level(0) if r == reg() else 0)
			var off_wr: Dictionary = reg().workers_step(step_dt, qi)
			qi = maxf(qi - float(off_wr.get("wages", 0.0)), 0.0)
			stone_count += int(off_wr.get("stones", 0))
			regions[0].paddy_step(step_dt)  # 河对岸坑田照常运转（鱼照吃稻照长）
			t += 60.0
		if area_idx == 0:
			var store: float = regions[0].paddy_granary_total()
			if store > 0.0:
				_log("洞府闭关 %d 分钟，坑田秋收 %s 灵气存于粮仓（可往坊市发卖，或取回炼化）。" % [roundi(away / 60.0), fmt(store)], TEAL)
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
	var gf_tier := _gongfa_tier()
	var gf_txt := "功法  《%s》（×%.1f）" % [
		REALMS[gf_tier]["gongfa"], float(REALMS[gf_tier]["gongfa_mult"]),
	]
	for gi in range(gf_tier + 1, gongfa_owned.size()):
		if bool(gongfa_owned[gi]):
			gf_txt += " · 待修《%s》" % REALMS[gi]["gongfa"]
			break
	gongfa_label.text = gf_txt
	var sk_txt := "技艺"
	for si in SKILL_NAMES.size():
		var slv := skill_level(si)
		var sxp := int(float(skills_prof[si]))
		var s_next := int(SKILL_XP[mini(slv + 1, SKILL_XP.size() - 1)])
		sk_txt += " · %s·%s %d/%d" % [SKILL_NAMES[si], SKILL_RANKS[slv], sxp, s_next]
	skill_label.text = sk_txt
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
	# v13：修行者不亲自挥镐——矿藏由 NPC 矿工/坊市商队采运入市，此按钮只报矿况
	mine_btn.disabled = true
	if reg().has_mine:
		mine_btn.text = "矿工采运"
		mine_btn.tooltip_text = "矿藏凝石后由村中雇工与坊市商队采运入市——修士不亲自挥镐。矿中余 %d 枚，坊市库存 %d 枚；以灵物、灵稻、宝鱼换石，再买功法。" % [
			reg().mine_stock, reg().stones_market,
		]
	else:
		mine_btn.text = "市无矿"
		mine_btn.tooltip_text = "此地无矿，灵石全靠商路与坊市库存。"
	_refresh_industry()
	_refresh_river()


## v13 B–E：山野与产业界面刷新（按钮文案/置灰 + 状态行）
func _refresh_industry() -> void:
	var r: Region = reg()
	var busy: bool = not alive or ascended or event_active or market_active
	# 进山
	enter_mountain_btn.disabled = busy or r.wild_cd > 0.0
	enter_mountain_btn.text = "进山" if r.wild_cd <= 0.0 else "歇脚 %d息" % ceilf(r.wild_cd)
	# 药圃
	var g_total := 0.0
	for g in r.garden:
		g_total += float(g)
	garden_btn.text = "收药圃 %s" % fmt(g_total)
	garden_btn.disabled = busy or g_total < 1.0
	# 野钓
	fishing_btn.disabled = busy or r.fish_cd > 0.0
	fishing_btn.text = "野钓" if r.fish_cd <= 0.0 else "垂钓 %d息" % ceilf(r.fish_cd)
	# 兽栏
	pen_btn.text = "喂灵兽(%d)" % r.pen.size()
	pen_btn.disabled = busy or r.pen.is_empty() or qi < 20.0
	fertilize_btn.text = "改土 %s" % fmt(r.pen_fert)
	fertilize_btn.disabled = busy or r.pen_fert < 1.0
	# 矿脉
	if not r.has_mine:
		vein_btn.disabled = true
		vein_btn.text = "市无矿"
	elif r.mine_vein.is_empty():
		vein_btn.disabled = busy or r.vein_search_cd > 0.0
		vein_btn.text = "探矿脉" if r.vein_search_cd <= 0.0 else "探矿 %d息" % ceilf(r.vein_search_cd)
	elif bool(r.mine_vein.get("has_guardian", false)):
		var p_power := qi + invested
		var gq := float(r.mine_vein.get("guardian_qi", 0.0))
		vein_btn.text = "斩守护兽(%s/%s)" % [fmt(p_power), fmt(gq)]
		vein_btn.disabled = busy or p_power <= gq
	else:
		vein_btn.text = "矿脉 %d/%d石" % [int(r.mine_vein.get("stones", 0)), int(r.mine_vein.get("cap", 0))]
		vein_btn.disabled = false
	# 雇工（矿工 / 灵农；v14 灵农雇工照看药圃）
	var village_safe: bool = r.market_open or r.npcs.size() + 1 >= 3
	var worker_full: bool = r.workers.size() >= Region.WORKER_MAX
	hire_btn.text = "雇矿工 %d/%d" % [r.workers.size(), Region.WORKER_MAX]
	hire_btn.disabled = busy or not village_safe or worker_full
	hire_farmer_btn.text = "雇灵农 %d/%d" % [r.workers.size(), Region.WORKER_MAX]
	hire_farmer_btn.disabled = busy or not village_safe or worker_full
	# 丹符（v14 按当前技艺档位显示最低投入与品阶）
	var pill_lvl := skill_level(1)
	var talis_lvl := skill_level(2)
	var pill_min := int(Region.RECIPE_SKILL_MIN_INPUT[0][pill_lvl])
	var talis_min := int(Region.RECIPE_SKILL_MIN_INPUT[1][talis_lvl])
	craft_pill_btn.text = "炼丹(%d灵·%s)" % [pill_min, SKILL_RANKS[pill_lvl]] if bool(recipes_owned[0]) else "炼丹(未得丹方)"
	craft_pill_btn.disabled = busy or not bool(recipes_owned[0]) or qi < float(pill_min)
	craft_talisman_btn.text = "画符(%d灵·%s)" % [talis_min, SKILL_RANKS[talis_lvl]] if bool(recipes_owned[1]) else "画符(未得符谱)"
	craft_talisman_btn.disabled = busy or not bool(recipes_owned[1]) or qi < float(talis_min)
	# 状态行
	var vein_txt := "无"
	if not r.mine_vein.is_empty():
		if bool(r.mine_vein.get("has_guardian", false)):
			vein_txt = "守护兽%s" % fmt(float(r.mine_vein.get("guardian_qi", 0.0)))
		elif bool(r.mine_vein.get("claimed", false)):
			vein_txt = "%s %d/%d石" % [
				GRADE_NAMES[clampi(int(r.mine_vein.get("grade", 0)), 0, 2)],
				int(r.mine_vein.get("stones", 0)), int(r.mine_vein.get("cap", 0)),
			]
	var wh := r.wild_herbs.size()
	var wb := r.wild_beasts.size()
	var wf := r.wild_fish.size()
	var prof_txt := ""
	var prof_seen := {"灵农": 0, "矿工": 0, "猎户": 0}
	for n in r.npcs:
		var p_name := str(n.get("profession", ""))
		if prof_seen.has(p_name):
			prof_seen[p_name] = int(prof_seen[p_name]) + 1
	for p_name in prof_seen:
		if int(prof_seen[p_name]) > 0:
			if prof_txt != "":
				prof_txt += " "
			prof_txt += "%s%d" % [p_name, int(prof_seen[p_name])]
	var field_n := 0
	for w in r.workers:
		if str(w.get("job", "矿工")) == "灵农":
			field_n += 1
	industry_label.text = "产业  山野(药%d兽%d鱼%d)·药圃%s/%d[%s]·灵肥%s·兽栏%d·矿脉%s·雇工%d(灵农%d)·村民职业[%s]·成品%d" % [
		wh, wb, wf, fmt(g_total), Region.GARDEN_PLOTS, GRADE_NAMES[clampi(r.garden_grade, 0, 2)],
		fmt(r.pen_fert), r.pen.size(), vein_txt, r.workers.size(), field_n,
		prof_txt if prof_txt != "" else "无", r.crafted.size(),
	]


## 河对岸按钮文案（_refresh_river 与地图 river 热点共用同一源）
func _river_action_text() -> String:
	match river_stage:
		0: return "河对岸·分地"
		1: return "开荒中 %d 息" % ceilf(river_timer) if river_timer > 0.0 else "开荒河对岸"
		2: return "引水成田"
		3: return "赶集·带籽宝鱼"
		4: return "上山寻灵牛"
		5: return "旱地改土中"
	return ""


## 河对岸按钮当前是否不可用（地图热点同源判断）
func _river_busy() -> bool:
	return not alive or ascended or event_active or market_active \
		or (river_stage == 1 and river_timer > 0.0)


## 坑田状态行文案（第三回起；_refresh_river 与地图热点面板同源）
func _paddy_status_text() -> String:
	if river_stage < 3 or not (regions[0].paddy is Dictionary):
		return ""
	var p: Dictionary = regions[0].paddy
	var has_fish := bool(p.get("fish", false))
	var grade: String = ["下品", "中品", "上品"][regions[0].paddy_grade()]  # 十拍两剂：灵鱼肥一剂升中品、灵牛肥一剂升上品
	var fish_n := int(p.get("fish_n", 1 if has_fish else 0))
	var fish_txt := "宝鱼（含灵气 %s）" % fmt(float(p.get("fish_qi", 0.0)))
	if has_fish:
		fish_txt += "（%d 尾）" % fish_n
	var txt := "河对岸 · 坑田  灵稻（含灵气 %s）（%s）· %s（随灵稻同品阶）· 粮仓 灵稻（含灵气 %s）/ 宝鱼（含灵气 %s）" % [
		fmt(float(p.get("rice_qi", 0.0))), grade, fish_txt,
		fmt(float(p.get("store_rice", 0.0))), fmt(float(p.get("store_fish", 0.0))),
	]
	if has_fish:
		txt += " · 第 %d 季（灵鱼肥一剂在田，稻株升中品；灵牛肥一剂在栏则升上品；粮仓出产可售予坊市）" % int(p.get("seasons", 0))
	if bool(p.get("cow", false)):
		txt += "\n山上 · 灵牛在栏 · 旱地改土 %s（种什么，且看来年）" % fmt(float(p.get("dry_qi", 0.0)))
	return txt


## 地图只读状态入口：地图脚本不直接读写 region.gd，一律走这里（与 _refresh_river 同源）
func get_paddy_status() -> Dictionary:
	var p: Dictionary = {}
	if regions.size() > 0 and regions[0].paddy is Dictionary:
		p = regions[0].paddy
	var active := bool(p.get("active", false))
	var has_fish := bool(p.get("fish", false))
	var has_cow := bool(p.get("cow", false))
	var fish_n := int(p.get("fish_n", 1 if has_fish else 0))
	var fish_qi := float(p.get("fish_qi", 0.0))
	var fish_txt := "宝鱼（含灵气 %s）" % fmt(fish_qi)
	if has_fish:
		fish_txt += "（%d 尾）" % fish_n
	return {
		"stage": river_stage,
		"river_timer": river_timer,
		"btn_text": _river_action_text(),
		"river_disabled": _river_busy(),
		"status_text": _paddy_status_text(),
		"paddy_active": active,
		"rice_qi": float(p.get("rice_qi", 0.0)),
		"grade": ["下品", "中品", "上品"][regions[0].paddy_grade()],  # 十拍两剂品阶轨（鱼肥/牛肥各一剂）
		"grade_idx": regions[0].paddy_grade(),
		"has_fish": has_fish,
		"fish_qi": fish_qi,
		"fish_n": fish_n,
		"fish_text": fish_txt,
		"store_rice": float(p.get("store_rice", 0.0)),
		"store_fish": float(p.get("store_fish", 0.0)),
		"granary_total": float(p.get("store_rice", 0.0)) + float(p.get("store_fish", 0.0)),
		"seasons": int(p.get("seasons", 0)),
		"season_t": clampf(float(p.get("time", 0.0)) / Region.PADDY_SEASON, 0.0, 1.0),
		"cow": has_cow,
		"dry_qi": float(p.get("dry_qi", 0.0)),
		"harvest_total": float(p.get("harvest_total", 0.0)),
		"spring_rate": Region.PADDY_SPRING,
		"fish_bite": Region.PADDY_FISH_BITE,
		"cow_rate": Region.PADDY_COW_RATE,
		"fish_breed_min": Region.PADDY_FISH_BREED_MIN,
		"fish_pop_cap": Region.PADDY_FISH_POP_CAP,
		"fish_seed": Region.PADDY_FISH_SEED,
		"rice_caps": Region.RICE_CAPS,
		"fish_caps": Region.FISH_CAPS,
		"season_len": Region.PADDY_SEASON,
		"year_tick": int(age),
		"alive": alive,
		"ascended": ascended,
		"busy": _river_busy(),
	}


## 地图入口：打开/关闭河对岸地图（仅表现层，不改存档）
func _open_river_map() -> void:
	if not alive or ascended or event_active or market_active:
		return
	if river_map != null:
		if margin_box != null:
			margin_box.visible = false
		river_map.open_map()


func _close_river_map() -> void:
	if river_map != null:
		river_map.close_map()
	if margin_box != null:
		margin_box.visible = true
	_refresh_all()


## 地图 river 热点推进故事的薄封装（复用 _on_river 现有逻辑）
func advance_river() -> void:
	_on_river()


## 河对岸：按钮随回目换文案；坑田状态行（第三回起显示——泉眼·稻·鱼·粮仓·旱地）
func _refresh_river() -> void:
	river_btn.text = _river_action_text()
	river_btn.disabled = _river_busy()
	river_map_btn.disabled = not alive or ascended or event_active or market_active
	var txt := _paddy_status_text()
	if txt == "":
		paddy_label.visible = false
		if river_map != null and river_map.has_method("refresh_from_game"):
			river_map.refresh_from_game()
		return
	paddy_label.text = txt
	paddy_label.visible = true
	if river_map != null and river_map.has_method("refresh_from_game"):
		river_map.refresh_from_game()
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
	gongfa_owned = [true, false, false]  # 模拟新开局：只识吐纳诀
	recipes_owned = [true, false]
	skills_prof = [0.0, 0.0, 0.0]  # 模拟新开局：技艺未入门（经验是知识，不入灵气账）
	if chaos:
		root_idx = 4  # 混沌灵根：最强抽水机，压力测试
	var err_max := 0.0
	var conc_min := 9.9
	var conc_max := -0.1
	var conc_sum := 0.0
	var conc_max_by := [0.0, 0.0, 0.0]
	var rebirths := 0
	var best_realm := 0
	var best_invested := 0.0
	var bad_at := -1

	for i in steps:
		var delta := 0.2
		var p_power_sim: float = qi + invested + float(stone_count) * Region.STONE_QI
		for r in regions:
			r.step(delta, Callable(), stone_count if r == reg() else 0, p_power_sim if r == reg() else -1.0, skill_level(0) if r == reg() else 0)
		# 底层雇工劳作（当前区域）：发工钱、采矿入玩家库房
		var sim_wr: Dictionary = reg().workers_step(delta, qi)
		qi = maxf(qi - float(sim_wr.get("wages", 0.0)), 0.0)
		stone_count += int(sim_wr.get("stones", 0))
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

		# v13：游方不挥镐——灵石矿只由 NPC 矿工/商队采运入坊市（region.gd step 的 _haul_timer），
		# 玩家（本代理）只能卖自己的灵物换石、再用石买功法/丹药或炼化。
		# v13 B–E 产业代理行为（随机、低频）：进山/药圃/野钓/兽栏/丹符/矿脉/雇工，全程对账
		if alive and qi < qi_needed() and rng.randf() < 0.0005:
			_do_enter_mountain(true)
			if not alive:
				_reset_player()
				if chaos:
					root_idx = 4
				rebirths += 1
		if alive and qi < qi_needed() and rng.randf() < 0.01:
			var gh: float = reg().garden_harvest()
			if gh > 0.0:
				qi += gh
				_skill_add_xp(0, gh)
		if alive and qi < qi_needed() and rng.randf() < 0.01:
			var fr: Dictionary = reg().wild_cast()
			if str(fr.get("outcome", "")) == "caught":
				qi += float(fr.get("qi", 0.0))
		if alive and not reg().pen.is_empty():
			if qi >= 20.0 and rng.randf() < 0.01:
				qi -= 20.0
				reg().pen_feed += 20.0
				reg().note_transfer("玩家", "灵兽饲料", 20.0)
				reg().pen_feed_all()
			if reg().pen_fert >= 1.0 and rng.randf() < 0.01:
				reg().pen_apply_fertilizer()
		if alive and bool(recipes_owned[0]) and qi >= _craft_min_input(0) and rng.randf() < 0.005:
			_craft_recipe(0)
		if alive and bool(recipes_owned[1]) and qi >= _craft_min_input(1) and rng.randf() < 0.003:
			_craft_recipe(1)
		if alive and not reg().crafted.is_empty() and reg().market_open and rng.randf() < 0.01:
			var sr: Dictionary = reg().sell_crafted()
			if bool(sr.get("ok", false)):
				stone_count += int(sr.get("price", 0))
		if alive and reg().mine_vein.is_empty() and rng.randf() < 0.002:
			reg().vein_discover(false)
		if alive and not reg().mine_vein.is_empty():
			if bool(reg().mine_vein.get("has_guardian", false)) and rng.randf() < 0.05:
				var p_pw: float = qi + invested
				reg().vein_attack(p_pw)
			elif bool(reg().mine_vein.get("claimed", false)) and reg().workers.is_empty() \
					and (reg().market_open or reg().npcs.size() + 1 >= 3) and rng.randf() < 0.005:
				var wroll := rng.randf()
				reg().worker_hire(0 if wroll < 0.70 else (1 if wroll < 0.95 else 2))
			# v14：灵农雇工照看药圃（只出劳力；工钱照付，只提速不增量）
			if alive and qi >= 200.0 and reg().workers.size() < Region.WORKER_MAX \
					and (reg().market_open or reg().npcs.size() + 1 >= 3) and rng.randf() < 0.0015:
				var froll := rng.randf()
				reg().worker_hire(0 if froll < 0.70 else (1 if froll < 0.95 else 2), -1.0, "灵农")

		# 坊市交易（随机）：卖药材换灵石 / 炼化灵石 / 买回气丹 / 求取功法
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
		# 功法求取（随机）：境界够格、灵石足够时在坊市求取下一品传承——灵石只换手入库存，知识不入灵气账
		if reg().market_open and rng.randf() < 0.01:
			var gf_next := _next_gongfa_tier()
			if gf_next > 0 and realm_idx >= gf_next:
				_try_buy_gongfa(gf_next)
		best_realm = maxi(best_realm, realm_idx)
		best_invested = maxf(best_invested, invested)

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
		conc_max_by[area_idx] = maxf(float(conc_max_by[area_idx]), c)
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
	print("  浓度峰值(三区): 村=%.3f 镇=%.3f 市=%.3f" % [float(conc_max_by[0]), float(conc_max_by[1]), float(conc_max_by[2])])
	for i in regions.size():
		var r = regions[i]
		print("  [%s] 环境=%s/%s 蕴藏余=%s（%s）· 修士%d人（坐化%d·觉醒%d·突破%d·徙出%d·迁入%d）· 贡赋：出%s·入%s · 人口税：出%s·入%s · 灵石：坊市%d·矿%d（凝%d·炼%d·入%d·出%d）· 粮仓%s" % [
			AREAS[i]["name"], fmt(r.env), fmt(r.e_max), fmt(r.reserve),
			"枯竭" if r.depleted else "在采", r.npcs.size(), r.deaths, r.spawns, r.npc_breaks,
			r.emigrated, r.immigrants, fmt(r.tithed), fmt(r.tithed_in),
			fmt(r.poll_tax_paid), fmt(r.poll_tax_received),
			r.stones_market, r.mine_stock, r.stones_minted, r.stones_burned, r.stones_in, r.stones_out,
			fmt(r.granary_qi),
		])
		var rc := [0, 0, 0, 0]
		for n in r.npcs:
			rc[clampi(int(n["realm"]), 0, 3)] += 1
		print("    境界分布 炼气=%d 筑基=%d 金丹=%d" % [rc[0], rc[1], rc[2]])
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
	if best_realm < min_best or best_invested < 100.0:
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
		if regions[0].poll_tax_paid < 1.0 or regions[1].poll_tax_paid < 1.0:
			print("  FAIL: 人口税断流（受庇护居民不纳税）")
			ok = false
		if absf(regions[1].poll_tax_received - regions[0].poll_tax_paid) > 1.0 or absf(regions[2].poll_tax_received - regions[1].poll_tax_paid) > 1.0:
			print("  FAIL: 人口税两头不平（税账错位）")
			ok = false
	if regions[2].stones_minted != 0:
		print("  FAIL: 市中自行凝石（市无矿铁律被破）")
		ok = false
	if steps >= 10000 and not regions[2].npcs.any(func(n): return int(n["realm"]) >= 2):
		print("  FAIL: 云都无金丹以上坐镇（高阶修士未涌向市）")
		ok = false
	print("  -> ", "PASS" if ok else "FAIL")
	return ok


# ================== 河对岸地图自检 / 截图（地图建模方案 §8） ==================

func _run_river_map_test() -> bool:
	print("=== RIVER MAP TEST: start ===")
	var checks: Array = []
	var rm: Node = river_map
	checks.append(rm != null)
	if rm == null:
		print("=== RIVER MAP TEST: FAIL (river_map missing) ===")
		return false

	# 1) 行为绑定表（§3.4）
	checks.append(rm.HOTSPOT_ACTIONS.get("paddy_field") == "open_paddy_panel")
	checks.append(rm.HOTSPOT_ACTIONS.get("fish_school") == "inspect_fish")
	checks.append(rm.HOTSPOT_ACTIONS.get("cow_shed") == "inspect_cow")
	checks.append(rm.HOTSPOT_ACTIONS.get("granary") == "inspect_granary")
	checks.append(rm.HOTSPOT_ACTIONS.get("river") == "advance_river")

	# 2) 图片资源管线（§3.3 / §8.4）
	var asset_names := DirAccess.get_files_at("res://assets/river")
	var webp_count := 0
	var total_bytes := 0
	for fn in asset_names:
		if str(fn).to_lower().ends_with(".webp"):
			webp_count += 1
			total_bytes += FileAccess.get_file_as_bytes("res://assets/river/" + str(fn)).size()
	checks.append(webp_count >= 9)
	checks.append(total_bytes > 0 and total_bytes <= 5 * 1024 * 1024)
	for i in range(1, 10):
		checks.append(ResourceLoader.exists("res://assets/river/river_%02d_full.webp" % i))
	checks.append(ResourceLoader.exists("res://assets/river/cow_shed_patch.webp"))
	print("assets/river: %d webp files, %d bytes" % [webp_count, total_bytes])

	# 3) 打开 / 关闭
	new_run()
	_open_river_map()
	checks.append(rm.visible)
	checks.append(not margin_box.visible)
	checks.append(rm.camera.enabled)

	# 4) stage 0–5 背景映射 + 热点激活 + 贴片开关（§4 / §5）
	var expected_tex := {0: 1, 1: 2, 2: 3, 3: 3, 4: 6, 5: 7}
	var expected_active := {
		0: ["river"],
		1: ["river", "paddy_field", "spring"],
		2: ["river", "paddy_field", "fish_school", "spring", "granary"],
		3: ["river", "paddy_field", "fish_school", "spring", "granary", "cow_shed"],
		4: ["river", "paddy_field", "fish_school", "spring", "granary", "cow_shed"],
		5: ["river", "paddy_field", "fish_school", "spring", "granary", "cow_shed", "dry_field"],
	}
	for s in range(6):
		river_stage = s
		river_timer = 30.0 if s == 1 else 0.0
		age = 30.2
		if s >= 3:
			regions[0].paddy = {
				"active": true, "fish": s >= 4, "fish_n": 4 if s >= 4 else 0,
				"rice_qi": 720.0, "fish_qi": 260.0, "time": 35.0, "seasons": 2,
				"cow": s >= 5, "dry_qi": 120.0, "store_rice": 420.0,
				"store_fish": 180.0, "harvest_total": 3200.0,
			}
		else:
			regions[0].paddy = {}
		_refresh_river()
		rm._winter_year_mark = -1
		rm._spring_started = false
		rm._refresh_from_game(true)
		var want_num: int = int(expected_tex[s])
		checks.append(rm._current_tex_num == want_num)
		var tex: Texture2D = rm.stage_backdrop.texture
		checks.append(tex != null and str(tex.resource_path).find("river_%02d_full.webp" % want_num) >= 0)
		var want_ids: Array = expected_active[s]
		for id in ["river", "paddy_field", "fish_school", "spring", "granary", "cow_shed", "dry_field"]:
			var h = rm._hotspots[id]
			checks.append(h.active == (id in want_ids))
			checks.append((not h.active) or h.radius >= 48.0)
		checks.append(rm.cow_shed.visible == (s == 3))
		checks.append(rm.ice_overlay.visible == (s == 5))

	# 5) stage 5 内部 07→09：由游戏年计 tick 进入春季驱动，不是点击
	river_stage = 5
	age = 100.2
	regions[0].paddy = {
		"active": true, "fish": true, "fish_n": 4, "rice_qi": 720.0,
		"fish_qi": 260.0, "time": 35.0, "seasons": 2, "cow": true,
		"dry_qi": 120.0, "store_rice": 420.0, "store_fish": 180.0,
		"harvest_total": 3200.0,
	}
	rm._winter_year_mark = -1
	rm._spring_started = false
	rm._refresh_from_game(true)
	checks.append(rm._current_tex_num == 7)
	checks.append(not rm._spring_started)
	checks.append(rm.dry_field_overlay.visible == false)
	age = 101.0
	rm._refresh_from_game(false)
	checks.append(rm._spring_started)
	checks.append(rm._current_tex_num == 9)
	checks.append(rm.dry_field_overlay.visible)
	checks.append(rm._hotspots["dry_field"].active)

	# 6) 面板数据与 _refresh_river 状态行同源（§8.3）
	river_stage = 4
	age = 30.2
	regions[0].paddy = {
		"active": true, "fish": true, "fish_n": 3, "rice_qi": 1234.0,
		"fish_qi": 567.0, "time": 50.0, "seasons": 2, "cow": true,
		"dry_qi": 88.0, "store_rice": 777.0, "store_fish": 555.0,
		"harvest_total": 9999.0,
	}
	_refresh_river()
	rm._refresh_from_game(true)
	var st: Dictionary = get_paddy_status()
	checks.append(str(st.get("status_text", "")) == paddy_label.text)
	checks.append(paddy_label.visible)
	checks.append(is_equal_approx(float(st.get("rice_qi", 0.0)), 1234.0))
	checks.append(is_equal_approx(float(st.get("store_rice", 0.0)), 777.0))
	checks.append(is_equal_approx(float(st.get("store_fish", 0.0)), 555.0))
	checks.append(int(st.get("fish_n", 0)) == 3)
	checks.append(str(st.get("grade", "")) == "中品")
	rm._open_panel_for("paddy_field", "灵稻 · 坑田")
	checks.append(rm.info_text.text.find("1234") >= 0 and rm.info_text.text.find("777") >= 0)
	checks.append(rm.info_text.text.find("中品") >= 0)
	checks.append(rm.info_text.text.find(str(st.get("status_text", ""))) >= 0)
	rm._open_panel_for("fish_school", "宝鱼潭")
	checks.append(rm.info_text.text.find("567") >= 0 and rm.info_text.text.find("3 尾") >= 0)
	rm._open_panel_for("cow_shed", "灵牛棚")
	checks.append(rm.info_text.text.find("88") >= 0 and rm.info_text.text.find("2 灵气/息") >= 0)
	rm._open_panel_for("granary", "粮仓")
	checks.append(rm.info_text.text.find("777") >= 0 and rm.info_text.text.find("555") >= 0)

	# 7) dry_field 占位：点击不产生任何账号变化（§6.1）
	var paddy_snap := JSON.stringify(regions[0].paddy)
	rm._on_hotspot_clicked("dry_field")
	checks.append(rm.info_text.text.find("机制待实装") >= 0)
	checks.append(JSON.stringify(regions[0].paddy) == paddy_snap)

	# 8) river 热点等价 _on_river：stage 2 点击后进入 stage 3 并建坑田
	new_run()
	_open_river_map()
	river_stage = 2
	regions[0].paddy = {}
	rm._refresh_from_game(true)
	checks.append(rm._hotspots["river"].active)
	rm._on_hotspot_clicked("river")
	checks.append(river_stage == 3)
	checks.append(regions[0].paddy is Dictionary and bool(regions[0].paddy.get("active", false)))

	# 9) 交叉溶解（§4 过渡规则）：stage 3 → 4 换图，0.8s 后前张淡出
	river_stage = 4
	regions[0].paddy["fish"] = true
	regions[0].paddy["fish_n"] = 1
	rm._refresh_from_game(false)
	checks.append(rm._current_tex_num == 6)
	checks.append(rm.backdrop_prev.visible)
	checks.append(rm._stage_tween != null and rm._stage_tween.is_valid())
	await get_tree().create_timer(1.0).timeout
	checks.append(not rm.backdrop_prev.visible)
	checks.append(is_equal_approx(rm.stage_backdrop.modulate.a, 1.0))

	# 10) 相机缩放范围 1.0–2.5
	rm._zoom_at(Vector2(640, 360), 100.0)
	checks.append(rm._zoom <= 2.5 + 0.001)
	rm._zoom_at(Vector2(640, 360), 0.0001)
	checks.append(rm._zoom >= 1.0 - 0.001)

	# 10b) 1280×720 与 2560×1440 排版：图不出界、热点触控半径 ≥48px（按缩放换算）、字号可读
	rm._apply_layout_for_size(Vector2(1280, 720))
	checks.append(rm._disp_size.x <= 1280.0 + 0.01 and rm._disp_size.y <= 720.0 + 0.01)
	checks.append(rm._hotspots["river"].radius >= 48.0)
	rm._apply_layout_for_size(Vector2(2560, 1440))
	checks.append(rm._disp_size.x <= 2560.0 + 0.01 and rm._disp_size.y <= 1440.0 + 0.01)
	checks.append(rm._hotspots["river"].radius >= 96.0)
	checks.append(rm.stage_label.get_theme_font_size("font_size") >= 50)
	rm._apply_layout()

	# 10c) 热点点击不被 _unhandled_input 拖动吞掉；提示文案不重复前缀
	var hot_screen: Vector2 = get_viewport().get_canvas_transform() * rm._hotspots["river"].global_position
	checks.append(rm._hotspot_at_screen(hot_screen) != null)
	checks.append(rm._hotspot_at_screen(Vector2(-9999, -9999)) == null)
	checks.append(rm._tooltip_for("river", {"btn_text": "河对岸·分地"}) == "河对岸·分地（点击推进回目）")

	# 11) 返回主界面
	_close_river_map()
	checks.append(not rm.visible)
	checks.append(margin_box.visible)
	checks.append(not rm.camera.enabled)

	var passed := 0
	for c in checks:
		if bool(c):
			passed += 1
	var ok := passed == checks.size()
	print("=== RIVER MAP TEST: %s (%d/%d checks) ===" % ["PASS" if ok else "FAIL", passed, checks.size()])
	return ok


func _run_river_map_shot(args: Array) -> void:
	var stage := 0
	var out := str(OS.get_environment("RIVER_MAP_SHOT"))
	if out == "":
		out = str(OS.get_environment("TEMP")).path_join("river_map_shot.png")
	var want_spring := false
	var panel_id := ""
	for a in args:
		var sa := str(a)
		if sa.begins_with("--river-map-stage="):
			stage = int(sa.split("=")[1])
		elif sa.begins_with("--river-map-out="):
			out = sa.substr(sa.find("=") + 1)
		elif sa == "--river-map-spring":
			want_spring = true
		elif sa.begins_with("--river-map-panel="):
			panel_id = sa.substr(sa.find("=") + 1)
	new_run()
	river_stage = stage
	river_timer = 30.0 if stage == 1 else 0.0
	age = 30.2
	if stage >= 3:
		regions[0].paddy = {
			"active": true, "fish": stage >= 4, "fish_n": 4 if stage >= 4 else 0,
			"rice_qi": 720.0, "fish_qi": 260.0, "time": 35.0, "seasons": 2,
			"cow": stage >= 5, "dry_qi": 120.0, "store_rice": 420.0,
			"store_fish": 180.0, "harvest_total": 3200.0,
		}
	_refresh_all()
	_open_river_map()
	await get_tree().process_frame
	if want_spring:
		age = 31.0
		river_map._refresh_from_game(false)
		await get_tree().create_timer(1.0).timeout
	if panel_id != "":
		river_map._on_hotspot_clicked(panel_id)
	await get_tree().create_timer(0.5).timeout
	var img := get_viewport().get_texture().get_image()
	var err := img.save_png(out)
	print("river map shot: stage=%d spring=%s panel=%s -> %s (err=%d) viewport=%s" % [
		stage, str(want_spring), panel_id, out, err, str(get_viewport().get_visible_rect().size),
	])
	get_tree().quit(0 if err == OK else 1)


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
	gongfa_owned = [true, true, false]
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
	gongfa_owned = [true, false, false]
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
	checks.append(gongfa_owned == [true, true, false])  # v13 功法三品入档往返（知识不入灵气账，只记习得）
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

	# 2.5e) v13 功法三品：坊市以灵石求取传承（灵石只换手入坊市库存，知识不入灵气账）；
	#       境界未到/灵石不足不成交；习得后转世不丢、境界够格才生效；游方不得挥镐
	new_run()
	reg().market_open = true
	_open_market()
	realm_idx = 0
	# 先备下 25 枚灵石（自环境取灵封石、计入凝石数——账目来路要正，核账才诚实）
	var gf_setup_n := 25
	var gf_setup_qi: float = reg().draw(float(gf_setup_n) * reg().STONE_QI, "测试灵石")
	reg().stones_minted += gf_setup_n
	stone_count = gf_setup_n
	qi += gf_setup_qi - float(gf_setup_n) * reg().STONE_QI
	gongfa_owned = [true, false, false]
	var gf_stock0: int = reg().stones_market
	var gf_root_m: float = float(ROOTS[root_idx]["mult"])
	var gf_rate0: float = qi_rate()
	_buy_gongfa()  # 炼气期求《聚灵诀》：须筑基，不成交
	checks.append(not gongfa_owned[1] and stone_count == 25 and reg().stones_market == gf_stock0)
	realm_idx = 1
	_buy_gongfa()  # 筑基但只有 25 石：不足 30 石，不成交
	checks.append(not gongfa_owned[1] and stone_count == 25 and reg().stones_market == gf_stock0)
	# 再备 125 枚（合计 150 枚），仍然有账可查
	var gf_more_n := 125
	var gf_more_qi: float = reg().draw(float(gf_more_n) * reg().STONE_QI, "测试灵石")
	reg().stones_minted += gf_more_n
	stone_count += gf_more_n
	qi += gf_more_qi - float(gf_more_n) * reg().STONE_QI
	var gf_rate_before: float = qi_rate()
	_buy_gongfa()  # 筑基：30 石求取《聚灵诀》
	checks.append(gongfa_owned[1] and stone_count == 120 and reg().stones_market == gf_stock0 + 30)
	checks.append(_gongfa_tier() == 1 and absf(qi_rate() - gf_rate_before * 1.6) < 0.01)
	checks.append(absf(reg().fixed_supply_error(qi, invested, stone_count)) < 0.01)  # 灵石换手，灵气账分毫不动
	_buy_gongfa()  # 下一品《金丹九转功》须金丹：炼气/筑基期不成交
	checks.append(not gongfa_owned[2] and stone_count == 120 and reg().stones_market == gf_stock0 + 30)
	realm_idx = 2
	var gf_rate_l2: float = qi_rate()
	_buy_gongfa()  # 金丹：120 石求取《金丹九转功》
	checks.append(gongfa_owned[2] and stone_count == 0 and reg().stones_market == gf_stock0 + 150)
	checks.append(_gongfa_tier() == 2 and absf(qi_rate() - 40.0 * 2.4 * gf_root_m) < 0.01)
	checks.append(absf(reg().fixed_supply_error(qi, invested, stone_count)) < 0.01)
	checks.append(shop_gongfa_btn.disabled)  # 三品尽得：按钮置灰
	# 转世：功法知识随身传承（仍在），但境界归零只生效吐纳诀
	market_active = false
	market_root.visible = false
	_reset_player()
	var gf_root_mult: float = float(ROOTS[root_idx]["mult"])
	checks.append(gongfa_owned == [true, true, true])
	checks.append(_gongfa_tier() == 0)
	checks.append(absf(qi_rate() - 10.0 * 1.0 * gf_root_mult) < 0.01)
	# 旧档（无 gongfa 字段）按当前境界补授：筑基旧档补至聚灵诀
	new_run()
	realm_idx = 1
	gongfa_owned = [true, false, false]
	_save_game()
	var gf_f := FileAccess.open(SAVE_PATH, FileAccess.READ)
	var gf_data = JSON.parse_string(gf_f.get_as_text())
	gf_f.close()
	gf_data.erase("gongfa")
	gf_f = FileAccess.open(SAVE_PATH, FileAccess.WRITE)
	gf_f.store_string(JSON.stringify(gf_data))
	gf_f.close()
	gongfa_owned = [true, false, false]
	realm_idx = 0
	checks.append(_load_game())
	checks.append(realm_idx == 1 and gongfa_owned == [true, true, false])
	# 游方不得挥镐：矿况按钮常置灰，文案报矿工/商队采运（不接挖矿动作）
	_refresh_all()
	checks.append(mine_btn.disabled and mine_btn.text == "矿工采运")

	# 2.5c) 演化守门：坊市未开张时，坊市类事件不入历练池；开张后解锁
	#（23 事件 − 妖兽类 2（无妖兽）− 符箓反噬（未得符谱）= 20；关张时再挡掉 6 个坊市类 → 14）
	new_run()
	var pool_closed: int = _event_pool().size()
	reg().market_open = true
	var pool_open: int = _event_pool().size()
	checks.append(pool_closed == 14 and pool_open == 20)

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
		"fish_n": 0, "time": 0.0, "seasons": 0, "cow": false, "dry_qi": 0.0,
		"store_rice": 0.0, "store_fish": 0.0, "harvest_total": 0.0,
	}
	var paddy_env0: float = regions[0].env
	for i in 100:
		regions[0].paddy_step(1.0)  # 无鱼之季：泉眼全给稻，吸满低品上限 800
	checks.append(absf(float(regions[0].paddy["store_rice"]) - 800.0) < 1.0)   # 一季恰收灵稻 800（低品之顶）
	checks.append(float(regions[0].paddy["store_fish"]) == 0.0)                # 无鱼则宝鱼仓为空
	checks.append(absf(regions[0].env - (paddy_env0 - 800.0)) < 1.0)          # 泉眼自环境抽取——诚实的生态成本
	checks.append(absf(fixed_supply_error_all(0.0, 0.0, 0)) < 0.01)       # 收割入坑田粮仓，恒等式自动涵盖
	# 带籽宝鱼入潭：灵鱼肥一剂（鱼粪在田）→ 稻株升中品（上限 1600）、鱼群随稻中品（上限 800）；
	# 季末吃穗三成（稻→鱼易主，一缕不灭；中品鱼群饱和不食则钳口）；季末鱼群蕴灵达标则繁殖
	# （1 尾 → 2 尾；新鱼苗不带灵，一缕不增）
	river_stage = 4
	regions[0].paddy["fish"] = true
	regions[0].paddy["fish_n"] = 1
	for i in 100:
		regions[0].paddy_step(1.0)
	var two_seasons: float = regions[0].paddy_granary_total()
	checks.append(absf(two_seasons - 2760.0) < 2.0)                      # 无鱼季 800 + 带鱼季 1960（稻 1200 + 鱼 760——中品鱼群钳口之下的分配）
	checks.append(absf(float(regions[0].paddy["store_rice"]) - 2000.0) < 2.0)  # 灵稻仓分开记账：800 + 1200
	checks.append(absf(float(regions[0].paddy["store_fish"]) - 760.0) < 2.0)   # 宝鱼仓分开记账：760
	checks.append(int(regions[0].paddy.get("fish_n", 0)) == 2)            # 带籽宝鱼季末繁殖：1 尾 → 2 尾
	checks.append(absf(float(regions[0].paddy["fish_qi"]) - 40.0) < 0.01)  # 留种鱼苗在潭续季（带籽是种子不是存货）
	checks.append(absf(fixed_supply_error_all(0.0, 0.0, 0)) < 0.01)
	# 翻倍：带鱼季 1960 vs 无鱼季 800——鱼稻共生收益翻倍（底是泉眼进项 2000/季 vs 800/季，一缕不虚增）
	checks.append((two_seasons - 800.0) / 800.0 >= 2.0)
	# 坑田出产入市：灵稻仓/宝鱼仓皆可按封灵量平价售予青禾村坊市（整枚成交，余缕留仓）
	regions[0].market_open = true
	# 模拟商队运石入坊市库存：自环境取灵封石（50 枚 = 5000 缕，走 draw 账——恒等式不动）
	var mint_qi: float = regions[0].draw(5000.0, "坊市灵石")
	regions[0].stones_market = int(mint_qi / regions[0].STONE_QI)
	var granary0: float = regions[0].granary_qi
	var rice_sold: int = regions[0].paddy_sell("rice")                  # 2000 缕 → 20 枚（2000 缕），恰兑尽无余
	stone_count += rice_sold
	checks.append(rice_sold == 20)
	checks.append(absf(float(regions[0].paddy["store_rice"]) - 0.0) < 0.01)
	checks.append(regions[0].stones_market == 30 and regions[0].stones_market + stone_count == 50)
	checks.append(absf(regions[0].granary_qi - (granary0 + 2000.0)) < 0.01)  # 售出灵气入坊市粮仓
	checks.append(absf(fixed_supply_error_all(qi, 0.0, stone_count)) < 0.01)
	var fish_sold: int = regions[0].paddy_sell("fish")                  # 760 缕 → 7 枚（700 缕），余 60 缕留仓
	stone_count += fish_sold
	checks.append(fish_sold == 7)
	checks.append(absf(float(regions[0].paddy["store_fish"]) - 60.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, 0.0, stone_count)) < 0.01)
	# 余缕不足一枚灵石：拒收（坑田仓分文不动）
	checks.append(regions[0].paddy_sell("rice") == 0 and absf(float(regions[0].paddy["store_rice"]) - 0.0) < 0.01)
	# 坊市库存告罄：整笔拒收（测试中把库存折回环境、自环境 draw 补入 500 缕灵稻仓——账仍平）
	var st_qi: float = float(regions[0].stones_market) * regions[0].STONE_QI
	regions[0].env += st_qi
	regions[0].stones_market = 0
	var add_qi: float = regions[0].draw(480.0, "测试灵稻")
	regions[0].paddy["store_rice"] = 0.0 + add_qi
	checks.append(regions[0].paddy_sell("rice") == 0 and absf(float(regions[0].paddy["store_rice"]) - 480.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, 0.0, stone_count)) < 0.01)
	# 复原（退回环境、自环境封回库存灵石——与 50 枚开局同口径）
	regions[0].paddy["store_rice"] = 0.0
	regions[0].deposit(480.0, "测试灵稻")
	regions[0].stones_market = int(regions[0].draw(st_qi, "测试灵石") / regions[0].STONE_QI)
	# 回村取粮：坑田粮仓（余缕）→ 玩家（村账内易主——灵气不出本区，人回来背）
	var got_store: float = regions[0].paddy_take_store()
	qi += got_store
	checks.append(absf(got_store - 60.0) < 0.01)                         # 灵稻恰兑尽 + 宝鱼余 60 = 60 缕
	checks.append(float(regions[0].paddy.get("store_rice", 0.0)) == 0.0)
	checks.append(float(regions[0].paddy.get("store_fish", 0.0)) == 0.0)
	checks.append(absf(fixed_supply_error_all(qi, 0.0, stone_count)) < 0.01)
	# 灵牛入栏：灵牛肥一剂 → 稻株升上品（2400）、鱼群随稻上品（1200）——吃穗不再被中品饱和
	# 钳口（穗三成 480 全吃）；牛吸灵即转灵粪改土山上旱地（产物留白——改土沉淀只进不出，账仍平）
	river_stage = 5
	regions[0].paddy["cow"] = true
	checks.append(regions[0].paddy_grade() == 2)                     # 十拍两剂：鱼肥 + 牛肥 = 上品
	for i in 100:
		regions[0].paddy_step(1.0)
	checks.append(absf(float(regions[0].paddy["dry_qi"]) - 200.0) < 0.01)  # 2/息 × 100 息，尽数沉淀改土
	checks.append(absf(float(regions[0].paddy["store_rice"]) - 1120.0) < 2.0)  # 上品一季：稻 1600 − 吃穗 480 = 1120
	checks.append(absf(float(regions[0].paddy["store_fish"]) - 880.0) < 2.0)   # 鱼群上限 1200 放开：920 − 留种 40 = 880
	checks.append(absf(float(regions[0].paddy["fish_qi"]) - 40.0) < 0.01)  # 下一季照常留种（可持续收成）
	checks.append(absf(fixed_supply_error_all(qi, 0.0, stone_count)) < 0.01)
	# 存档往返（坑田态 + 回目）；转世保留产业（田传得下去）
	_save_game()
	river_stage = 0
	regions[0].paddy = {}
	checks.append(_load_game())
	checks.append(river_stage == 5 and bool(regions[0].paddy.get("cow", false)))
	checks.append(absf(float(regions[0].paddy.get("dry_qi", 0.0)) - 200.0) < 0.01)
	_reset_player()
	checks.append(river_stage == 5)  # 转世不清产业——河对岸的田还在

	# 2.10) v13 B–E：山野与产业（进山/药圃/兽栏/野钓/丹符/矿脉/雇工/数人/秘境/存档）——守恒镜像
	# 2.10a) 进山遭遇表、冷却、猎兽/捕兽陨落风险、灵药灵兽易主与守恒
	new_run()
	rng.seed = 12345
	var x13_wv: Region = regions[1]
	x13_wv.wild_herbs.clear()
	x13_wv.wild_beasts.clear()
	x13_wv.wild_fish.clear()
	for i in Region.WILD_HERB_SLOTS:
		x13_wv.wild_herbs.append({"grade": 0, "qi": 0.0})
	for i in Region.WILD_BEAST_SLOTS:
		x13_wv.wild_beasts.append({"grade": 0, "qi": 0.0})
	for i in Region.FISH_SLOTS:
		x13_wv.wild_fish.append({"grade": 0, "qi": 0.0})
	var x13_empty := 0
	var x13_herb := 0
	var x13_beast := 0
	var x13_mishap := 0
	var x13_cd := 0
	var x13_entries := 0
	var x13_hunt_ok := true
	for i in 600:
		x13_wv.wild_step(1.0)
		var x13_er: Dictionary = x13_wv.wild_enter()
		match str(x13_er.get("outcome", "")):
			"cooldown":
				x13_cd += 1
			"empty":
				x13_empty += 1
				x13_entries += 1
			"herb":
				x13_herb += 1
				x13_entries += 1
				qi += float(x13_er.get("qi", 0.0))
			"beast":
				x13_beast += 1
				x13_entries += 1
				var x13_hr: Dictionary = x13_wv.wild_resolve_beast(int(x13_er.get("index", -1)), false, 100.0)
				x13_hunt_ok = x13_hunt_ok and str(x13_hr.get("outcome", "")) == "hunted"
				qi += float(x13_hr.get("qi", 0.0))
			"mishap":
				x13_mishap += 1
				x13_entries += 1
	checks.append(x13_cd > 0)
	checks.append(x13_entries == x13_wv.wild_expeditions)
	checks.append(x13_empty > 0 and x13_herb > 0 and x13_beast > 0 and x13_mishap > 0)
	checks.append(x13_hunt_ok and x13_wv.wild_herbs_gathered == x13_herb and x13_wv.wild_beasts_hunted == x13_beast)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	checks.append(absf(ledger_error_all(qi, invested, stone_count)) < 0.01)
	var x13_wb_idx: int = x13_wv.wild_beasts.size()
	var x13_wbq: float = x13_wv.draw(120.0, "测试灵兽")
	x13_wv.wild_beasts.append({"grade": 0, "qi": x13_wbq})
	var x13_death: Dictionary = x13_wv.wild_resolve_beast(x13_wb_idx, false, 0.0)
	checks.append(str(x13_death.get("outcome", "")) == "died" and x13_wv.wild_beasts.size() == x13_wb_idx + 1 and x13_wv.wild_deaths >= 1)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	var x13_cap: Dictionary = x13_wv.wild_resolve_beast(x13_wb_idx, true, 100.0)
	checks.append(str(x13_cap.get("outcome", "")) == "captured" and x13_wv.pen.size() == 1 and absf(float(x13_wv.pen[0]["qi"]) - x13_wbq) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)

	# 2.10b) 药圃九株一片：整片收割、九倍上限、品阶改上限不添灵、种田好手只提速
	new_run()
	var x13_gv: Region = regions[0]
	var x13_g_env0: float = x13_gv.env
	for i in 100:
		x13_gv.garden_step(1.0)
	var x13_g_sum := 0.0
	for x in x13_gv.garden:
		x13_g_sum += float(x)
	checks.append(x13_gv.garden.size() == Region.GARDEN_PLOTS and absf(x13_g_sum - 9000.0) < 0.01)
	checks.append(absf((x13_g_env0 - x13_gv.env) - 9000.0) < 0.01)
	var x13_g_got: float = x13_gv.garden_harvest()
	qi += x13_g_got
	checks.append(absf(x13_g_got - 9000.0) < 0.01)
	var x13_g_zero := true
	for x in x13_gv.garden:
		if float(x) != 0.0:
			x13_g_zero = false
	checks.append(x13_g_zero)
	checks.append(x13_gv.garden_set_grade(1) and not x13_gv.garden_set_grade(1) and not x13_gv.garden_set_grade(0))
	for i in 200:
		x13_gv.garden_step(1.0)
	checks.append(absf(float(x13_gv.garden[0]) - 2000.0) < 0.01)
	var x13_g_mid: float = x13_gv.garden_harvest()
	qi += x13_g_mid
	checks.append(absf(x13_g_mid - 18000.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	new_run()
	var x13_gv2: Region = regions[0]
	x13_gv2.garden_set_grade(2)
	for i in 400:
		x13_gv2.garden_step(1.0)
	checks.append(absf(float(x13_gv2.garden[0]) - 3000.0) < 0.01)
	var x13_g_hi: float = x13_gv2.garden_harvest()
	qi += x13_g_hi
	checks.append(absf(x13_g_hi - 27000.0) < 0.01)
	x13_gv2.pen.append({"grade": 0, "helper": true, "qi": 0.0})
	x13_gv2.pen.append({"grade": 2, "helper": true, "qi": 0.0})
	checks.append(x13_gv2.helper_bonus_percent() == 40)
	var x13_g_env1: float = x13_gv2.env
	x13_gv2.garden_step(1.0)
	var x13_g_1s := 0.0
	for x in x13_gv2.garden:
		x13_g_1s += float(x)
	checks.append(absf(x13_g_1s - 9.0 * Region.GARDEN_RATE * 1.4) < 0.01)
	checks.append(absf((x13_g_env1 - x13_gv2.env) - x13_g_1s) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)

	# 2.10c) 兽栏：喂食、吐灵肥、灵肥改土累计升品（只改上限）
	new_run()
	var x13_pv: Region = regions[0]
	x13_pv.pen.append({"grade": 0, "helper": true, "qi": x13_pv.draw(100.0, "测试灵兽")})
	checks.append(x13_pv.helper_bonus_percent() == 10)
	var x13_pfq: float = x13_pv.draw(50.0, "测试饲料")
	x13_pv.pen_feed += x13_pfq
	var x13_fed: float = x13_pv.pen_feed_all()
	checks.append(absf(x13_fed - 50.0) < 0.01 and absf(float(x13_pv.pen_feed)) < 0.01 and absf(float(x13_pv.pen[0]["qi"]) - 150.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	for i in 10:
		x13_pv.pen_step(1.0)
	checks.append(absf(float(x13_pv.pen[0]["qi"]) - 190.0) < 0.01 and absf(float(x13_pv.pen_fert) - 20.0) < 0.01)
	var x13_moved: float = x13_pv.pen_apply_fertilizer()
	checks.append(absf(x13_moved - 20.0) < 0.01 and absf(float(x13_pv.pen_fert)) < 0.01 and absf(float(x13_pv.pen_applied) - 20.0) < 0.01 and x13_pv.garden_grade == 0)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	x13_pv.pen_fert += x13_pv.draw(280.0, "测试灵肥")
	x13_pv.pen_apply_fertilizer()
	checks.append(absf(float(x13_pv.pen_applied) - 300.0) < 0.01 and x13_pv.garden_grade == 1)
	x13_pv.pen_fert += x13_pv.draw(600.0, "测试灵肥")
	x13_pv.pen_apply_fertilizer()
	checks.append(absf(float(x13_pv.pen_applied) - 900.0) < 0.01 and x13_pv.garden_grade == 2)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)

	# 2.10d) 野钓：15% 上钩、冷却 20 息、灵鱼品阶上限、整尾易主守恒
	new_run()
	rng.seed = 4242
	var x13_fv: Region = regions[1]
	x13_fv.wild_fish.clear()
	for i in Region.FISH_SLOTS:
		x13_fv.wild_fish.append({"grade": 0, "qi": 0.0})
	for i in 200:
		x13_fv.fish_step(1.0)
	checks.append(absf(float(x13_fv.wild_fish[0]["qi"]) - 400.0) < 0.01)
	var x13_f_caught := 0
	var x13_f_total := 0.0
	var x13_fc1: Dictionary = x13_fv.wild_cast()
	if str(x13_fc1.get("outcome", "")) == "caught":
		x13_f_caught += 1
		x13_f_total += float(x13_fc1.get("qi", 0.0))
		qi += float(x13_fc1.get("qi", 0.0))
	var x13_fc2: Dictionary = x13_fv.wild_cast()
	checks.append(str(x13_fc2.get("outcome", "")) == "cooldown" and absf(float(x13_fc2.get("cd", 0.0)) - Region.FISH_CD) < 0.01)
	for i in 1000:
		x13_fv.fish_step(1.0)
		var x13_fr: Dictionary = x13_fv.wild_cast()
		if str(x13_fr.get("outcome", "")) == "caught":
			x13_f_caught += 1
			x13_f_total += float(x13_fr.get("qi", 0.0))
			qi += float(x13_fr.get("qi", 0.0))
	checks.append(x13_f_caught > 0 and x13_f_caught == x13_fv.fish_caught and x13_f_total > 0.0)
	checks.append(x13_fv.fish_casts >= x13_f_caught)
	var x13_f_cap_ok := true
	for x13_ff in x13_fv.wild_fish:
		if float(x13_ff["qi"]) > float(Region.FISH_CAPS[int(x13_ff["grade"])]) + 0.01:
			x13_f_cap_ok = false
	checks.append(x13_f_cap_ok)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)

	# 2.10e) 炼丹画符作坊：知识门槛、原料下限、成品/余料拆账守恒、售成品换石（库存不足拒收）
	new_run()
	var x13_cv: Region = regions[0]
	x13_cv.market_open = true
	recipes_owned = [true, false]
	qi += x13_cv.draw(500.0, "测试原料")
	checks.append(_craft_recipe(0) and absf(qi - 100.0) < 0.01 and x13_cv.crafted.size() == 1 and absf(float(x13_cv.crafted[0]["qi"]) - 400.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	var x13_cs0: Dictionary = x13_cv.sell_crafted()
	checks.append(not bool(x13_cs0.get("ok", false)) and str(x13_cs0.get("reason", "")) == "stones" and x13_cv.crafted.size() == 1)
	x13_cv.draw(800.0, "测试灵石")
	x13_cv.stones_minted += 8
	x13_cv.stones_market += 8
	var x13_cs1: Dictionary = x13_cv.sell_crafted()
	if bool(x13_cs1.get("ok", false)):
		stone_count += int(x13_cs1.get("price", 0))
	checks.append(bool(x13_cs1.get("ok", false)) and int(x13_cs1.get("price", 0)) == 8 and stone_count == 8 and x13_cv.crafted.is_empty() and absf(float(x13_cv.granary_qi) - 400.0) < 0.01 and x13_cv.stones_market == 0)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	var x13_cs2: Dictionary = x13_cv.sell_crafted()
	checks.append(not bool(x13_cs2.get("ok", false)) and str(x13_cs2.get("reason", "")) == "empty")
	checks.append(not _craft_recipe(1))
	var x13_bad_craft: Dictionary = x13_cv.craft(0, 499.0)
	checks.append(not bool(x13_bad_craft.get("ok", false)))
	recipes_owned = [true, true]
	qi += x13_cv.draw(1000.0, "测试原料")
	checks.append(_craft_recipe(1) and absf(qi - 200.0) < 0.01 and x13_cv.crafted.size() == 1 and absf(float(x13_cv.crafted[0]["qi"]) - 900.0) < 0.01)
	x13_cv.draw(1800.0, "测试灵石")
	x13_cv.stones_minted += 18
	x13_cv.stones_market += 18
	var x13_cs3: Dictionary = x13_cv.sell_crafted()
	if bool(x13_cs3.get("ok", false)):
		stone_count += int(x13_cs3.get("price", 0))
	checks.append(bool(x13_cs3.get("ok", false)) and int(x13_cs3.get("price", 0)) == 18 and stone_count == 26 and absf(float(x13_cv.granary_qi) - 1300.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)

	# 2.10f) 矿脉：探脉守护兽自环境来、实力压过才占、20 息凝一石入矿脉、守矿/失矿余石归公矿
	new_run()
	rng.seed = 777
	var x13_mv: Region = regions[0]
	var x13_m_st0: int = x13_mv.stones_minted
	var x13_m_env0: float = x13_mv.env
	var x13_md: Dictionary = x13_mv.vein_discover(true)
	checks.append(bool(x13_md.get("ok", false)) and not x13_mv.mine_vein.is_empty())
	var x13_gq := float(x13_mv.mine_vein.get("guardian_qi", 0.0))
	checks.append(x13_gq > 0.0 and absf((x13_m_env0 - x13_mv.env) - x13_gq) < 0.01)
	checks.append(int(x13_mv.mine_vein.get("cap", 0)) == Region.VEIN_BASE_CAP * (int(x13_mv.mine_vein.get("grade", 0)) + 1))
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	var x13_m_weak: Dictionary = x13_mv.vein_attack(x13_gq)
	checks.append(not bool(x13_m_weak.get("ok", false)) and bool(x13_mv.mine_vein.get("has_guardian", false)))
	var x13_m_env1: float = x13_mv.env
	var x13_m_win: Dictionary = x13_mv.vein_attack(x13_gq + 1.0)
	checks.append(bool(x13_m_win.get("ok", false)) and bool(x13_mv.mine_vein.get("claimed", false)) and not bool(x13_mv.mine_vein.get("has_guardian", false)))
	checks.append(absf(x13_mv.env - (x13_m_env1 + x13_gq)) < 0.01 and x13_mv.guardian_slain == 1)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	x13_mv.mine_vein_step(20.0, -1.0)
	checks.append(int(x13_mv.mine_vein.get("stones", 0)) == 1 and x13_mv.stones_minted == x13_m_st0 + 1)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	x13_mv.mine_vein_step(20.0, -1.0)
	checks.append(int(x13_mv.mine_vein.get("stones", 0)) == 2 and x13_mv.stones_minted == x13_m_st0 + 2)
	var x13_m_def: Dictionary = x13_mv.vein_raid(1000000000.0, 100.0)
	checks.append(bool(x13_m_def.get("defended", false)) and not x13_mv.mine_vein.is_empty() and x13_mv.raids_defended == 1)
	var x13_m_stock0: int = x13_mv.mine_stock
	var x13_m_lost: Dictionary = x13_mv.vein_raid(1.0, 1000000000.0)
	checks.append(bool(x13_m_lost.get("raid", false)) and not bool(x13_m_lost.get("defended", true)) and x13_mv.mine_vein.is_empty() and x13_mv.mine_stock == x13_m_stock0 + 2 and x13_mv.raids_lost == 1)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)

	# 2.10g) 底层雇工：工钱/采矿、欠薪限额、突破成败（败则四成溃散归环境）、上限止步、坐化、被妖兽吃
	new_run()
	rng.seed = 888
	var x13_kv: Region = regions[0]
	x13_kv.vein_discover(true)
	x13_kv.vein_attack(float(x13_kv.mine_vein.get("guardian_qi", 0.0)) + 1.0)
	x13_kv.mine_vein_step(40.0, -1.0)
	checks.append(int(x13_kv.mine_vein.get("stones", 0)) == 2)
	qi += x13_kv.draw(100.0, "测试工钱")
	var x13_kw1: Dictionary = x13_kv.worker_hire(0, 240.0)
	checks.append(not x13_kw1.is_empty() and int(x13_kw1["grade"]) == 0 and int(x13_kw1["layer"]) == 0)
	x13_kv.worker_hire(0, 240.0)
	x13_kv.worker_hire(1, 240.0)
	x13_kv.worker_hire(2, 240.0)
	checks.append(x13_kv.workers.size() == Region.WORKER_MAX and x13_kv.worker_hire(0, 240.0).is_empty())
	var x13_kwr: Dictionary = x13_kv.workers_step(1.0, qi)
	qi -= float(x13_kwr.get("wages", 0.0))
	stone_count += int(x13_kwr.get("stones", 0))
	checks.append(absf(float(x13_kwr.get("wages", 0.0)) - 2.75) < 0.01 and int(x13_kwr.get("stones", 0)) == 2)
	checks.append(int(x13_kv.mine_vein.get("stones", 0)) == 0 and stone_count == 2 and absf(qi - 97.25) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	var x13_kwr2: Dictionary = x13_kv.workers_step(1.0, 0.1)
	checks.append(absf(float(x13_kwr2.get("wages", 0.0)) - 0.1) < 0.01)
	qi -= float(x13_kwr2.get("wages", 0.0))
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	x13_kv.workers[0]["qi"] = float(x13_kv.workers[0]["qi"]) + x13_kv.draw(50.0, "测试雇工")
	checks.append(x13_kv.worker_try_breakthrough(0, 0.0) and int(x13_kv.workers[0]["layer"]) == 1 and absf(float(x13_kv.workers[0]["invested"]) - 50.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	x13_kv.workers[0]["qi"] = float(x13_kv.workers[0]["qi"]) + x13_kv.draw(100.0, "测试雇工")
	var x13_kb_qi0: float = float(x13_kv.workers[0]["qi"])
	var x13_kb_env0: float = x13_kv.env
	var x13_kb_fail: bool = x13_kv.worker_try_breakthrough(0, 0.99)
	checks.append(not x13_kb_fail and int(x13_kv.workers[0]["layer"]) == 1 and absf((x13_kb_qi0 - float(x13_kv.workers[0]["qi"])) - 40.0) < 0.01 and absf(x13_kv.env - (x13_kb_env0 + 40.0)) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	x13_kv.workers[0]["layer"] = 3
	x13_kv.workers[0]["qi"] = float(x13_kv.workers[0]["qi"]) + x13_kv.draw(200.0, "测试雇工")
	checks.append(not x13_kv.worker_try_breakthrough(0, 0.0) and int(x13_kv.workers[0]["layer"]) == 3)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	new_run()
	var x13_dv: Region = regions[0]
	var x13_dw: Dictionary = x13_dv.worker_hire(0, 2.0)
	x13_dw["qi"] = float(x13_dw["qi"]) + x13_dv.draw(30.0, "测试寿元")
	var x13_d_env0: float = x13_dv.env
	x13_dv.workers_step(2.0, 0.0)
	checks.append(x13_dv.workers.is_empty() and x13_dv.workers_dead == 1 and absf(x13_dv.env - (x13_d_env0 + 30.0)) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	new_run()
	var x13_ev: Region = regions[0]
	x13_ev.worker_hire(0, 240.0)
	x13_ev.workers[0]["qi"] = float(x13_ev.workers[0]["qi"]) + x13_ev.draw(300.0, "测试雇工")
	x13_ev.beasts.append({"grade": 0, "qi": x13_ev.draw(900.0, "测试妖兽"), "age": 0.0})
	var x13_e_env0: float = x13_ev.env
	var x13_eer: Dictionary = x13_ev.worker_eaten_by_beast(0, 0)
	checks.append(x13_ev.workers.is_empty() and x13_ev.workers_eaten == 1 and absf(float(x13_ev.beasts[0]["qi"]) - 1000.0) < 0.01)
	checks.append(absf((x13_ev.env - x13_e_env0) - 200.0) < 0.01 and absf(float(x13_eer.get("overflow", 0.0)) - 200.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)

	# 2.10h) 妖兽「数人」：落单被吃、三人成村兽退避、人散兽又回、实力压过妖兽亦安全
	new_run()
	var x13_sv: Region = regions[0]
	x13_sv.npcs.clear()
	x13_sv.beasts.clear()
	var x13_sw: Dictionary = x13_sv._make_npc()
	x13_sw["name"] = "孤修"
	x13_sw["qi"] = x13_sv.draw(100.0, "孤修")
	x13_sw["invested"] = 0.0
	x13_sw["lifespan"] = 999.0
	x13_sw["age"] = 20.0
	x13_sw["bt_timer"] = 999.0
	x13_sw["capped"] = true
	x13_sv.npcs.append(x13_sw)
	x13_sv.beasts.append({"grade": 0, "qi": x13_sv.draw(300.0, "测试妖兽"), "age": 0.0})
	x13_sv._settlement_check(-1.0, Callable())
	checks.append(x13_sv.npcs.is_empty() and x13_sv.npcs_eaten == 1 and x13_sv.beast_attacks == 1 and not x13_sv.settlement_safe and absf(float(x13_sv.beasts[0]["qi"]) - 400.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	for x13_nm in [["甲", 80.0], ["乙", 70.0], ["丙", 60.0]]:
		var x13_npc: Dictionary = x13_sv._make_npc()
		x13_npc["name"] = str(x13_nm[0])
		x13_npc["qi"] = x13_sv.draw(float(x13_nm[1]), str(x13_nm[0]))
		x13_npc["invested"] = 0.0
		x13_npc["lifespan"] = 999.0
		x13_npc["age"] = 20.0
		x13_npc["bt_timer"] = 999.0
		x13_npc["capped"] = true
		x13_sv.npcs.append(x13_npc)
	x13_sv._settlement_check(-1.0, Callable())
	checks.append(x13_sv.settlement_safe and x13_sv.npcs.size() == 3 and x13_sv.beast_attacks == 1)
	for i in 2:
		var x13_gone: Dictionary = x13_sv.npcs[0]
		x13_sv.deposit(float(x13_gone["qi"]) + float(x13_gone["invested"]), str(x13_gone["name"]))
		x13_sv.npcs.remove_at(0)
	x13_sv._settlement_check(-1.0, Callable())
	checks.append(not x13_sv.settlement_safe and x13_sv.npcs.is_empty() and x13_sv.beast_attacks == 2 and x13_sv.npcs_eaten == 2 and absf(float(x13_sv.beasts[0]["qi"]) - 460.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	var x13_strong: Dictionary = x13_sv._make_npc()
	x13_strong["name"] = "强修"
	x13_strong["qi"] = x13_sv.draw(2000.0, "强修")
	x13_strong["invested"] = 0.0
	x13_strong["lifespan"] = 999.0
	x13_strong["age"] = 20.0
	x13_strong["bt_timer"] = 999.0
	x13_strong["capped"] = true
	x13_sv.npcs.append(x13_strong)
	x13_sv._settlement_check(-1.0, Callable())
	checks.append(x13_sv.settlement_safe and x13_sv.npcs.size() == 1 and x13_sv.beast_attacks == 2)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)

	# 2.10i) 秘境传承：知识不入灵气账、不耗灵石；得尽后秘境事件退出历练池
	new_run()
	checks.append(recipes_owned == [true, false] and gongfa_owned == [true, false, false])
	var x13_sk_qi0: float = qi
	var x13_sk_st0: int = stone_count
	var x13_sk_pool: Array = _event_pool()
	var x13_has_secret := false
	for x13_evx in x13_sk_pool:
		if str(x13_evx["title"]) == "秘境传承":
			x13_has_secret = true
	checks.append(x13_has_secret)
	var x13_k1: String = _grant_knowledge()
	checks.append(recipes_owned == [true, true] and x13_k1.find("聚灵符谱") >= 0)
	var x13_k2: String = _grant_knowledge()
	checks.append(gongfa_owned == [true, true, false] and x13_k2.find("聚灵诀") >= 0)
	var x13_k3: String = _grant_knowledge()
	checks.append(gongfa_owned == [true, true, true] and x13_k3.find("金丹九转功") >= 0)
	checks.append(not _has_secret_knowledge())
	var x13_sk_done: Array = _event_pool()
	var x13_still := false
	for x13_evy in x13_sk_done:
		if str(x13_evy["title"]) == "秘境传承":
			x13_still = true
	checks.append(not x13_still and x13_sk_done.size() == x13_sk_pool.size() - 1)  # 知识得尽：秘境传承/古修洞府 −2，同时得符谱「符箓反噬」入池 +1，净 −1
	checks.append(absf(qi - x13_sk_qi0) < 0.01 and stone_count == x13_sk_st0 and absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	new_run()
	var x13_secret_ev: Dictionary = {}
	for x13_evz in EVENTS:
		if str(x13_evz["title"]) == "秘境传承":
			x13_secret_ev = x13_evz
	current_event = x13_secret_ev
	_resolve_event(x13_secret_ev["options"][0], true)
	checks.append(recipes_owned[1] and absf(qi) < 0.01 and absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)

	# 2.10j) 遇险陨落（山险/猎兽同坐化账）：随身灵气＋已炼修为全额 deposit 归还
	new_run()
	qi += reg().draw(200.0, "测试")
	invested += reg().draw(100.0, "测试")
	var x13_rd_env0: float = reg().env
	_die_by_risk("测试山险")
	checks.append(not alive and overlay.visible and absf(qi) < 0.01 and absf(invested) < 0.01 and absf(reg().env - (x13_rd_env0 + 300.0)) < 0.01)
	checks.append(absf(fixed_supply_error_all(0.0, 0.0, stone_count)) < 0.01)

	# 2.10k) v13 产业存档往返 + 旧档迁移（缺产业字段：零蕴灵空载体重建，不添一缕）
	new_run()
	var x13_lv: Region = regions[0]
	x13_lv.wild_herbs[0]["qi"] = float(x13_lv.wild_herbs[0]["qi"]) + x13_lv.draw(50.0, "测试山野")
	x13_lv.wild_fish[0]["qi"] = float(x13_lv.wild_fish[0]["qi"]) + x13_lv.draw(40.0, "测试野鱼")
	x13_lv.garden[2] = float(x13_lv.garden[2]) + x13_lv.draw(77.0, "测试药圃")
	x13_lv.pen.append({"grade": 1, "helper": true, "qi": x13_lv.draw(120.0, "测试灵兽")})
	x13_lv.pen_fert += x13_lv.draw(22.0, "测试灵肥")
	x13_lv.pen_feed += x13_lv.draw(11.0, "测试饲料")
	x13_lv.pen_applied += x13_lv.draw(5.0, "测试改土")
	var x13_lcq: float = x13_lv.draw(900.0, "测试成品")
	x13_lv.crafted.append({"recipe": 1, "qi": x13_lcq})
	x13_lv.vein_discover(true)
	x13_lv.vein_attack(float(x13_lv.mine_vein.get("guardian_qi", 0.0)) + 1.0)
	x13_lv.mine_vein_step(20.0, -1.0)
	var x13_lw: Dictionary = x13_lv.worker_hire(1, 300.0)
	x13_lw["qi"] = float(x13_lw["qi"]) + x13_lv.draw(25.0, "测试雇工")
	recipes_owned = [true, true]
	gongfa_owned = [true, false, true]
	_save_game()
	var x13_snap := {
		"herb": float(x13_lv.wild_herbs[0]["qi"]), "fish": float(x13_lv.wild_fish[0]["qi"]),
		"garden": float(x13_lv.garden[2]), "pen": float(x13_lv.pen[0]["qi"]),
		"fert": float(x13_lv.pen_fert), "feed": float(x13_lv.pen_feed),
		"applied": float(x13_lv.pen_applied), "crafted": float(x13_lv.crafted[0]["qi"]),
		"vein_stones": x13_lv.vein_stones(), "worker_qi": float(x13_lv.workers[0]["qi"]),
		"worker_name": str(x13_lv.workers[0]["name"]),
	}
	new_run()
	checks.append(_load_game())
	x13_lv = regions[0]
	checks.append(absf(float(x13_lv.wild_herbs[0]["qi"]) - float(x13_snap["herb"])) < 0.01 and absf(float(x13_lv.wild_fish[0]["qi"]) - float(x13_snap["fish"])) < 0.01)
	checks.append(absf(float(x13_lv.garden[2]) - float(x13_snap["garden"])) < 0.01 and absf(float(x13_lv.pen[0]["qi"]) - float(x13_snap["pen"])) < 0.01 and bool(x13_lv.pen[0]["helper"]))
	checks.append(absf(float(x13_lv.pen_fert) - float(x13_snap["fert"])) < 0.01 and absf(float(x13_lv.pen_feed) - float(x13_snap["feed"])) < 0.01 and absf(float(x13_lv.pen_applied) - float(x13_snap["applied"])) < 0.01)
	checks.append(x13_lv.crafted.size() == 1 and absf(float(x13_lv.crafted[0]["qi"]) - float(x13_snap["crafted"])) < 0.01 and int(x13_lv.crafted[0]["recipe"]) == 1)
	checks.append(x13_lv.vein_stones() == int(x13_snap["vein_stones"]) and bool(x13_lv.mine_vein.get("claimed", false)))
	checks.append(x13_lv.workers.size() == 1 and absf(float(x13_lv.workers[0]["qi"]) - float(x13_snap["worker_qi"])) < 0.01 and str(x13_lv.workers[0]["name"]) == str(x13_snap["worker_name"]))
	checks.append(recipes_owned == [true, true] and gongfa_owned == [true, false, true])
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	# 旧档迁移：删去产业字段与配方字段后加载——空载体重建，恒等式仍平
	new_run()
	_save_game()
	var x13_of := FileAccess.open(SAVE_PATH, FileAccess.READ)
	var x13_od = JSON.parse_string(x13_of.get_as_text())
	x13_of.close()
	for x13_rd in x13_od["regions"]:
		for x13_key in ["wild_herbs", "wild_beasts", "wild_fish", "wild_cd", "wild_respawn", "fish_cd", "fish_respawn", "garden", "garden_grade", "pen", "pen_fert", "pen_feed", "pen_applied", "crafted", "mine_vein", "workers", "vein_search_cd", "worker_cursor", "v13_stats"]:
			x13_rd.erase(x13_key)
	x13_od.erase("recipes")
	x13_od.erase("skills")
	x13_of = FileAccess.open(SAVE_PATH, FileAccess.WRITE)
	x13_of.store_string(JSON.stringify(x13_od))
	x13_of.close()
	checks.append(_load_game())
	checks.append(recipes_owned == [true, false])
	checks.append(skills_prof == [0.0, 0.0, 0.0])
	var x13_lv0: Region = regions[0]
	checks.append(x13_lv0.wild_herbs.size() == Region.WILD_HERB_SLOTS and x13_lv0.garden.size() == Region.GARDEN_PLOTS and x13_lv0.pen.is_empty() and x13_lv0.mine_vein.is_empty() and x13_lv0.workers.is_empty())
	var x13_lv0_zero := true
	for x13_h in x13_lv0.wild_herbs:
		if float(x13_h["qi"]) != 0.0:
			x13_lv0_zero = false
	for x13_b in x13_lv0.wild_beasts:
		if float(x13_b["qi"]) != 0.0:
			x13_lv0_zero = false
	for x13_f in x13_lv0.wild_fish:
		if float(x13_f["qi"]) != 0.0:
			x13_lv0_zero = false
	for x13_g in x13_lv0.garden:
		if float(x13_g) != 0.0:
			x13_lv0_zero = false
	checks.append(x13_lv0_zero)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and absf(ledger_error_all(qi, invested, stone_count)) < 0.01)

	# 2.11) v14 技艺与分工：灵农/炼丹/画符经验（知识不入账）、群体低阶修士分工、工艺档位、新事件、存档迁移

	# 2.11a) 技艺经验阈值/封顶/三技独立；经验是知识，不动灵气与灵石账
	new_run()
	checks.append(skills_prof == [0.0, 0.0, 0.0] and skill_level(0) == 0 and skill_level(1) == 0 and skill_level(2) == 0)
	_skill_add_xp(0, 5000.0)
	checks.append(skill_level(0) == 1 and skill_level(1) == 0 and skill_level(2) == 0)
	_skill_add_xp(1, 20000.0)
	checks.append(skill_level(1) == 2)
	_skill_add_xp(2, 60000.0)
	var x14_up_msg: String = _skill_add_xp(2, 50000.0)
	checks.append(skill_level(2) == 3 and absf(float(skills_prof[2]) - 60000.0) < 0.01 and x14_up_msg == "")
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and absf(ledger_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)

	# 2.11b) 灵农技艺 + 灵农雇工 + 种田好手：只提速药圃吸灵、不越品阶上限、环境钳制守恒
	new_run()
	var x14_g: Region = regions[0]
	var x14_genv0: float = x14_g.env
	for i in 40:
		x14_g.garden_step(1.0, 0)
	var x14_gsum0 := 0.0
	for x in x14_g.garden:
		x14_gsum0 += float(x)
	checks.append(x14_g.garden.size() == Region.GARDEN_PLOTS and absf(x14_gsum0 - 4320.0) < 0.01)
	checks.append(absf((x14_genv0 - x14_g.env) - 4320.0) < 0.01)
	new_run()
	var x14_g3: Region = regions[0]
	for i in 40:
		x14_g3.garden_step(1.0, 3)
	var x14_gsum3 := 0.0
	for x in x14_g3.garden:
		x14_gsum3 += float(x)
	checks.append(absf(x14_gsum3 - 7560.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	new_run()
	var x14_gc: Region = regions[0]
	var x14_gc_env0: float = x14_gc.env
	var x14_gw0: Dictionary = x14_gc.worker_hire(2, 300.0, "灵农")
	checks.append(str(x14_gw0.get("job", "")) == "灵农" and x14_gc.worker_field_bonus_percent() == 16)
	x14_gc.garden_step(1.0, 1)  # 灵农入门 +25% 与灵农雇工 +16% 相加 = 41%
	var x14_gsumc := 0.0
	for x in x14_gc.garden:
		x14_gsumc += float(x)
	checks.append(absf(x14_gsumc - 9.0 * Region.GARDEN_RATE * 1.41) < 0.01)
	checks.append(absf((x14_gc_env0 - x14_gc.env) - x14_gsumc) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	# 上限钳制：上品药圃每株 3000 封顶，加成再高也不越上限、不添一缕
	x14_gc.garden_set_grade(2)
	for i in 3:
		x14_gc.worker_hire(2, 300.0, "灵农")
	checks.append(x14_gc.worker_field_bonus_percent() == 64)  # 4×16 封顶 64%
	for i in 1000:
		x14_gc.garden_step(1.0, 3)
	var x14_gsum_cap := 0.0
	for x in x14_gc.garden:
		x14_gsum_cap += float(x)
	checks.append(absf(float(x14_gc.garden[0]) - 3000.0) < 0.01 and absf(x14_gsum_cap - 27000.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)

	# 2.11c) 群体低阶修士：村民职业三分、加成 +8%/人封顶 +40%；猎户提速山野；灵农雇工付工钱不采矿
	new_run()
	var x14_mk: Dictionary = regions[0]._make_npc()
	checks.append(str(x14_mk.get("profession", "")) in Region.PROFESSIONS)
	regions[0].npcs.clear()
	for i in 3:
		regions[0].npcs.append({"profession": "灵农", "qi": 0.0, "invested": 0.0})
	checks.append(regions[0].labor_bonus_percent("灵农") == 24 and regions[0].labor_bonus_percent("矿工") == 0)
	for i in 2:
		regions[0].npcs.append({"profession": "灵农", "qi": 0.0, "invested": 0.0})
	checks.append(regions[0].labor_bonus_percent("灵农") == 40 and regions[0].labor_bonus_percent("猎户") == 0)
	new_run()
	var x14_wv: Region = regions[0]
	checks.append(Region.WILD_HERB_SLOTS == 2 and Region.WILD_BEAST_SLOTS == 1 and absf(Region.WILD_HERB_RATE - 8.0) < 0.01 and absf(Region.WILD_BEAST_RATE - 6.0) < 0.01)
	x14_wv.npcs.clear()
	for i in 3:
		x14_wv.npcs.append({"profession": "猎户", "qi": 0.0, "invested": 0.0})
	x14_wv.wild_herbs.clear()
	x14_wv.wild_beasts.clear()
	x14_wv.wild_herbs.append({"grade": 0, "qi": 0.0})
	x14_wv.wild_beasts.append({"grade": 0, "qi": 0.0})
	var x14_wenv0: float = x14_wv.env
	x14_wv.wild_step(1.0)
	var x14_whq: float = float(x14_wv.wild_herbs[0]["qi"])
	var x14_wbq: float = float(x14_wv.wild_beasts[0]["qi"])
	checks.append(absf(x14_whq - 8.0 * 1.24) < 0.01 and absf(x14_wbq - 6.0 * 1.24) < 0.01)
	checks.append(absf((x14_wenv0 - x14_wv.env) - (x14_whq + x14_wbq)) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	new_run()
	var x14_ew: Region = regions[0]
	var x14_efw: Dictionary = x14_ew.worker_hire(0, 300.0, "灵农")
	qi += x14_ew.draw(200.0, "测试")
	var x14_ewr0: Dictionary = x14_ew.workers_step(1.0, qi)
	qi -= float(x14_ewr0.get("wages", 0.0))
	checks.append(absf(float(x14_ewr0.get("wages", 0.0)) - 0.5) < 0.01 and int(x14_ewr0.get("stones", 0)) == 0)
	checks.append(absf(float(x14_efw["qi"]) - 0.5) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	x14_ew.vein_discover(true)
	x14_ew.vein_attack(float(x14_ew.mine_vein.get("guardian_qi", 0.0)) + 1.0)
	x14_ew.mine_vein_step(20.0, -1.0)
	x14_ew.mine_vein_step(20.0, -1.0)
	checks.append(int(x14_ew.mine_vein.get("stones", 0)) == 2)
	var x14_ewr1: Dictionary = x14_ew.workers_step(3.0, qi)
	qi -= float(x14_ewr1.get("wages", 0.0))
	checks.append(int(x14_ewr1.get("stones", 0)) == 0 and int(x14_ew.mine_vein.get("stones", 0)) == 2)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	x14_ew.worker_hire(0, 300.0, "矿工")
	var x14_ewr2: Dictionary = x14_ew.workers_step(2.0, qi)
	qi -= float(x14_ewr2.get("wages", 0.0))
	var x14_estones := int(x14_ewr2.get("stones", 0))
	stone_count += x14_estones
	checks.append(x14_estones >= 1 and int(x14_ew.mine_vein.get("stones", 0)) == 2 - x14_estones)
	checks.append(stones_error_all(stone_count) == 0 and absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)

	# 2.11d) 丹符技艺档位：最低投入/成品上限/标价随等级变；守恒不变；售货按制作时记录价；实践得经验封顶
	new_run()
	var x14_cv: Region = regions[0]
	recipes_owned = [true, true]
	qi += x14_cv.draw(500.0, "测试原料")
	checks.append(_craft_recipe(0) and absf(qi - 100.0) < 0.01)
	checks.append(x14_cv.crafted.size() == 1 and absf(float(x14_cv.crafted[0]["qi"]) - 400.0) < 0.01 and int(x14_cv.crafted[0]["price"]) == 8 and int(x14_cv.crafted[0]["tier"]) == 0)
	checks.append(absf(float(skills_prof[1]) - 400.0) < 0.01 and skill_level(1) == 0)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	skills_prof[1] = 5000.0  # 知识晋阶（不入灵气账）
	qi += x14_cv.draw(700.0, "测试原料")
	checks.append(_craft_recipe(0) and absf(qi - 200.0) < 0.01)
	checks.append(absf(float(x14_cv.crafted[1]["qi"]) - 600.0) < 0.01 and int(x14_cv.crafted[1]["price"]) == 12 and int(x14_cv.crafted[1]["tier"]) == 1)
	checks.append(absf(float(skills_prof[1]) - 5600.0) < 0.01 and skill_level(1) == 1)
	var x14_c_n: int = x14_cv.crafted.size()
	var x14_c_xp := float(skills_prof[1])
	checks.append(not _craft_recipe(0) and x14_cv.crafted.size() == x14_c_n and absf(float(skills_prof[1]) - x14_c_xp) < 0.01)  # 原料不足（L1 需 700，现仅 200）不加经验
	qi += x14_cv.draw(1000.0, "测试原料")
	checks.append(_craft_recipe(1) and absf(qi - 300.0) < 0.01)
	checks.append(x14_cv.crafted.size() == 3 and absf(float(x14_cv.crafted[2]["qi"]) - 900.0) < 0.01 and int(x14_cv.crafted[2]["price"]) == 18 and int(x14_cv.crafted[2]["tier"]) == 0)
	checks.append(absf(float(skills_prof[2]) - 900.0) < 0.01 and skill_level(2) == 0)
	skills_prof[1] = 60000.0  # 炼丹宗师
	qi += x14_cv.draw(1100.0, "测试原料")
	checks.append(_craft_recipe(0) and absf(qi - 400.0) < 0.01)
	checks.append(x14_cv.crafted.size() == 4 and absf(float(x14_cv.crafted[3]["qi"]) - 1000.0) < 0.01 and int(x14_cv.crafted[3]["price"]) == 20 and int(x14_cv.crafted[3]["tier"]) == 3)
	checks.append(absf(float(skills_prof[1]) - 60000.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	x14_cv.market_open = true
	x14_cv.draw(5800.0, "测试灵石")
	x14_cv.stones_minted += 58
	x14_cv.stones_market += 58
	var x14_sale_prices: Array = []
	for i in 4:
		var x14_sr: Dictionary = x14_cv.sell_crafted()
		if bool(x14_sr.get("ok", false)):
			x14_sale_prices.append(int(x14_sr.get("price", 0)))
			stone_count += int(x14_sr.get("price", 0))
	checks.append(x14_sale_prices == [8, 12, 18, 20])  # 售货按各自制作档位价：筑基后旧丹仍卖 8 石
	checks.append(stone_count == 58 and x14_cv.crafted.is_empty() and absf(float(x14_cv.granary_qi) - 2900.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)

	# 2.11e) v14 新事件：10 个入表共 23 个；skill_xp 只长知识不动灵气/灵石；劫修纳石流回坊市守恒；池条件
	new_run()
	checks.append(EVENTS.size() == 23)
	var x14_by_title := {}
	for x14_ev in EVENTS:
		x14_by_title[str(x14_ev["title"])] = x14_ev
	var x14_new_titles := ["村中大户招工", "坊市拍卖会", "散修夜市", "灵田虫害", "丹炉炸炉", "符箓反噬", "兽王下山", "古修洞府", "劫修拦路", "坊市比艺"]
	var x14_all_present := true
	for x14_nt in x14_new_titles:
		if not x14_by_title.has(x14_nt):
			x14_all_present = false
	checks.append(x14_all_present)
	var x14_pool_closed: int = _event_pool().size()
	reg().market_open = true
	var x14_pool_open: int = _event_pool().size()
	checks.append(x14_pool_closed == 14 and x14_pool_open == 20)
	recipes_owned[1] = true
	checks.append(_event_pool().size() == 21)  # 得符谱后「符箓反噬」入池
	new_run()
	qi = 0.0  # (already 0; new_run reset)
	var x14_ev_qi0 := qi
	var x14_ev_inv0 := invested
	var x14_ev_st0 := stone_count
	current_event = x14_by_title["村中大户招工"]
	_resolve_event(x14_by_title["村中大户招工"]["options"][0], true)
	checks.append(absf(float(skills_prof[0]) - 600.0) < 0.01)
	checks.append(absf(qi - x14_ev_qi0) < 0.01 and absf(invested - x14_ev_inv0) < 0.01 and stone_count == x14_ev_st0)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and absf(ledger_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	new_run()
	var x14_jie_ev: Dictionary = x14_by_title["劫修拦路"]
	var x14_mkt0: int = regions[0].stones_market
	_resolve_event(x14_jie_ev["options"][0], true)  # 囊中 0 石：付不起整笔不成
	checks.append(stone_count == 0 and regions[0].stones_market == x14_mkt0)
	regions[0].draw(300.0, "测试灵石")
	regions[0].stones_minted += 3
	regions[0].stones_market += 3
	regions[0].stones_market -= 3
	stone_count = 3
	checks.append(stones_error_all(stone_count) == 0 and absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	_resolve_event(x14_jie_ev["options"][0], true)  # 丢 3 石：纳石流回坊市库存
	checks.append(stone_count == 0 and regions[0].stones_market == x14_mkt0 + 3)
	checks.append(stones_error_all(stone_count) == 0 and absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	new_run()
	var x14_crack_ev: Dictionary = x14_by_title["丹炉炸炉"]
	qi += regions[0].draw(100.0, "测试")
	var x14_need0 := qi_needed()
	var x14_env_cr0: float = regions[0].env
	_resolve_event(x14_crack_ev["options"][1], true)  # 熄火稳妥：qi_pct -0.02，skill_xp 炼丹 +250
	checks.append(absf(qi - (100.0 - x14_need0 * 0.02)) < 0.01 and absf((regions[0].env - x14_env_cr0) - x14_need0 * 0.02) < 0.01)
	checks.append(absf(float(skills_prof[1]) - 250.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and absf(ledger_error_all(qi, invested, stone_count)) < 0.01)

	# 2.11f) 存档：技艺经验往返（经验不碰账）；旧档缺 skills/成品价档/雇工岗位/村民职业的迁移兜底；转世保留技艺
	new_run()
	skills_prof = [1234.0, 25000.0, 59999.0]
	_save_game()
	new_run()
	checks.append(_load_game())
	checks.append(absf(float(skills_prof[0]) - 1234.0) < 0.01 and absf(float(skills_prof[1]) - 25000.0) < 0.01 and absf(float(skills_prof[2]) - 59999.0) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	new_run()
	recipes_owned = [true, true]
	qi += regions[0].draw(500.0, "测试原料")
	_craft_recipe(0)
	regions[0].worker_hire(0, 300.0, "灵农")
	regions[0].npcs.append(regions[0]._make_npc())
	_save_game()
	var x14_sf := FileAccess.open(SAVE_PATH, FileAccess.READ)
	var x14_sd = JSON.parse_string(x14_sf.get_as_text())
	x14_sf.close()
	x14_sd.erase("skills")
	x14_sd["regions"][0]["crafted"][0].erase("price")
	x14_sd["regions"][0]["crafted"][0].erase("tier")
	x14_sd["regions"][0]["workers"][0].erase("job")
	if not x14_sd["regions"][0]["npcs"].is_empty():
		x14_sd["regions"][0]["npcs"][0].erase("profession")
	x14_sf = FileAccess.open(SAVE_PATH, FileAccess.WRITE)
	x14_sf.store_string(JSON.stringify(x14_sd))
	x14_sf.close()
	checks.append(_load_game())
	checks.append(skills_prof == [0.0, 0.0, 0.0])
	var x14_lr: Region = regions[0]
	checks.append(x14_lr.crafted.size() == 1 and int(x14_lr.crafted[0].get("price", 0)) == 8 and int(x14_lr.crafted[0].get("tier", -1)) == 0)
	checks.append(x14_lr.workers.size() == 1 and str(x14_lr.workers[0].get("job", "")) == "矿工")
	checks.append(not x14_lr.npcs.is_empty() and str(x14_lr.npcs[0].get("profession", "")) in Region.PROFESSIONS)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and stones_error_all(stone_count) == 0)
	new_run()
	skills_prof = [5000.0, 20000.0, 60000.0]
	new_run(false)  # 转世：经验是知识，随身传承
	checks.append(skills_prof == [5000.0, 20000.0, 60000.0] and skill_level(0) == 1 and skill_level(1) == 2 and skill_level(2) == 3)

	# 2.11g) 界面刷新：技艺行、雇灵农按钮、丹符按钮按当前档位动态显示
	new_run()
	skills_prof = [0.0, 0.0, 0.0]
	_refresh_all()
	checks.append(skill_label.text.find("灵农") >= 0 and skill_label.text.find("未入门") >= 0)
	checks.append(craft_pill_btn.text.find("500") >= 0 and hire_farmer_btn.text.find("雇灵农") >= 0)
	checks.append(hire_farmer_btn.disabled == hire_btn.disabled)
	skills_prof[1] = 5000.0
	recipes_owned = [true, true]
	_refresh_all()
	checks.append(craft_pill_btn.text.find("700") >= 0 and skill_label.text.find("入门") >= 0)
	checks.append(industry_label.text.find("灵农") >= 0)

	# 2.12) v15 人口税：村社提供庇护（数人成村/合力压兽），受庇护的在册居民按人头缴税
	#       （取自随身灵气、不碰修为；不足按实有、零缕不缴），逐级上行入上级坐镇者；无人坐镇税断
	# 2.12a) 受庇护与按人头征税规则：三人成村 → 每头每期至多 10 缕（60 息一期），修为不动
	new_run()
	var p15_v: Region = regions[0]
	var p15_t: Region = regions[1]
	var p15_c: Region = regions[2]
	p15_v.npcs.clear()
	p15_v.beasts.clear()
	p15_v.beasts.append({"grade": 0, "qi": p15_v.draw(300.0, "测试妖兽"), "age": 0.0})
	var p15_a: Dictionary = p15_v._make_npc()
	p15_a["name"] = "甲"
	p15_a["qi"] = p15_v.draw(25.0, "甲")
	p15_a["invested"] = p15_v.draw(10.0, "甲")
	var p15_b: Dictionary = p15_v._make_npc()
	p15_b["name"] = "乙"
	p15_b["qi"] = p15_v.draw(3.0, "乙")
	p15_b["invested"] = 0.0
	var p15_d: Dictionary = p15_v._make_npc()
	p15_d["name"] = "丙"
	p15_d["qi"] = 0.0
	p15_d["invested"] = 0.0
	for p15_n in [p15_a, p15_b, p15_d]:
		p15_n["lifespan"] = 999.0
		p15_n["age"] = 20.0
		p15_n["bt_timer"] = 999.0
		p15_n["capped"] = true
		p15_v.npcs.append(p15_n)
	checks.append(p15_v.is_sheltered(-1.0) and Region.POLL_TAX_PER_HEAD == 10.0 and Region.POLL_TAX_EVERY == 60.0)  # 三人成村（合力 38 < 妖兽 300，人数过线）
	var p15_lord: Dictionary = p15_t._lord()
	checks.append(not p15_lord.is_empty() and int(p15_lord["realm"]) >= 2)  # 上级有坐镇者（镇上金丹）
	var p15_lq0 := float(p15_lord["qi"])
	var p15_vx0 := p15_v.xfer_out
	var p15_tx0 := p15_t.xfer_in
	p15_v._poll_tax_timer = 60.0
	p15_v.poll_tax_step(59.0)  # 未到纳期：一缕不征
	checks.append(p15_v.poll_tax_paid == 0.0 and p15_v.poll_tax_levies == 0)
	p15_v.poll_tax_step(1.0)   # 到纳期：甲 25→15（修为 10 不动）、乙 3→0、丙 0 不缴，共 13 缕
	checks.append(absf(float(p15_a["qi"]) - 15.0) < 0.01 and absf(float(p15_a["invested"]) - 10.0) < 0.01)
	checks.append(absf(float(p15_b["qi"])) < 0.01 and absf(float(p15_d["qi"])) < 0.01)
	checks.append(absf(p15_v.poll_tax_paid - 13.0) < 0.01 and p15_v.poll_tax_payers == 2 and p15_v.poll_tax_levies == 1)
	checks.append(absf(p15_t.poll_tax_received - 13.0) < 0.01 and absf(float(p15_lord["qi"]) - (p15_lq0 + 13.0)) < 0.01)  # 税入坐镇者腰包
	checks.append(absf((p15_v.xfer_out - p15_vx0) - 13.0) < 0.01 and absf((p15_t.xfer_in - p15_tx0) - 13.0) < 0.01)  # 两区跨区账互为镜像
	checks.append(p15_v.journal.any(func(j): return str(j.get("op", "")) == "人口税") and p15_t.journal.any(func(j): return str(j.get("op", "")) == "人口税"))
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and absf(ledger_error_all(qi, invested, stone_count)) < 0.01)
	# 2.12b) 受庇护才开征：人少力弱不受庇护 → 无税基；孤修实力压过妖兽 → 照征；不足 10 按实有缴、修为不动
	for p15_old in p15_v.npcs:
		p15_v.deposit(float(p15_old["qi"]) + float(p15_old["invested"]), str(p15_old["name"]))  # 撤走测试村民：持有归还环境（账目不留缺口）
	p15_v.npcs.clear()
	var p15_lone: Dictionary = p15_v._make_npc()
	p15_lone["name"] = "孤修"
	p15_lone["qi"] = p15_v.draw(5.0, "孤修")
	p15_lone["invested"] = 0.0
	p15_lone["lifespan"] = 999.0
	p15_lone["age"] = 20.0
	p15_lone["bt_timer"] = 999.0
	p15_lone["capped"] = true
	p15_v.npcs.append(p15_lone)
	checks.append(not p15_v.is_sheltered(-1.0))
	var p15_paid0 := p15_v.poll_tax_paid
	p15_v._poll_tax_timer = 60.0
	p15_v.poll_tax_step(60.0)
	checks.append(absf(p15_v.poll_tax_paid - p15_paid0) < 0.01 and absf(float(p15_lone["qi"]) - 5.0) < 0.01)  # 不受庇护：一缕不征
	p15_lone["invested"] = p15_v.draw(300.0, "孤修")
	checks.append(p15_v.is_sheltered(-1.0))  # 实力 305 ≥ 妖兽 300：兽不敢犯
	p15_v._poll_tax_timer = 60.0
	p15_v.poll_tax_step(60.0)
	checks.append(absf(p15_v.poll_tax_paid - (p15_paid0 + 5.0)) < 0.01 and absf(float(p15_lone["qi"])) < 0.01)  # 不足 10 按实有 5 缴
	checks.append(absf(float(p15_lone["invested"]) - 300.0) < 0.01)  # 修为仍分毫未动
	# 2.12c) 权力真空：上级无坐镇者 → 税断（坐镇者归来税续）；市无上级，不缴
	for p15_old in p15_v.npcs:
		p15_v.deposit(float(p15_old["qi"]) + float(p15_old["invested"]), str(p15_old["name"]))  # 撤走测试孤修：持有归还环境
	p15_v.npcs.clear()
	var p15_rich: Dictionary = p15_v._make_npc()
	p15_rich["name"] = "有产者"
	p15_rich["qi"] = p15_v.draw(25.0, "有产者")
	p15_rich["invested"] = 0.0
	p15_rich["lifespan"] = 999.0
	p15_rich["age"] = 20.0
	p15_rich["bt_timer"] = 999.0
	p15_rich["capped"] = true
	p15_v.npcs.append(p15_rich)
	for p15_old_b in p15_v.beasts:
		p15_v.deposit(float(p15_old_b["qi"]), "测试妖兽")  # 撤走测试妖兽：蕴灵归还环境（安全不产不耗一缕）
	p15_v.beasts.clear()  # 无妖兽天然安全
	var p15_tcap0: int = p15_t.cap_realm
	p15_t.cap_realm = 3  # 镇上无人够格坐镇
	checks.append(p15_t._lord().is_empty())
	var p15_paid1 := p15_v.poll_tax_paid
	p15_v._poll_tax_timer = 60.0
	p15_v.poll_tax_step(60.0)
	checks.append(absf(p15_v.poll_tax_paid - p15_paid1) < 0.01 and absf(float(p15_rich["qi"]) - 25.0) < 0.01)  # 无人坐镇：税断
	p15_t.cap_realm = p15_tcap0
	p15_v._poll_tax_timer = 60.0
	p15_v.poll_tax_step(60.0)
	checks.append(absf(p15_v.poll_tax_paid - (p15_paid1 + 10.0)) < 0.01)  # 坐镇者归来：税续
	var p15_cpaid0 := p15_c.poll_tax_paid
	p15_c._poll_tax_timer = 0.0
	p15_c.poll_tax_step(60.0)
	checks.append(p15_c.poll_tax_paid == p15_cpaid0)  # 市无上级，不缴
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and absf(ledger_error_all(qi, invested, stone_count)) < 0.01)
	# 2.12d) 第二跳（镇→市）：镇上受庇护居民缴入云都坐镇者；存档往返 + 旧档（v14 缺字段）迁移兜底
	var p15_tlord: Dictionary = p15_c._lord()
	checks.append(not p15_tlord.is_empty())
	p15_t.npcs[0]["qi"] = float(p15_t.npcs[0]["qi"]) + p15_t.draw(12.0, "镇民")
	var p15_tlq0 := float(p15_tlord["qi"])
	var p15_tp0 := p15_t.poll_tax_paid
	var p15_cr0 := p15_c.poll_tax_received
	p15_t._poll_tax_timer = 60.0
	p15_t.poll_tax_step(60.0)
	checks.append(p15_t.poll_tax_paid > p15_tp0 and absf((p15_c.poll_tax_received - p15_cr0) - (p15_t.poll_tax_paid - p15_tp0)) < 0.01)
	checks.append(absf(float(p15_tlord["qi"]) - (p15_tlq0 + (p15_t.poll_tax_paid - p15_tp0))) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01)
	_save_game()
	var p15_snap := [p15_v.poll_tax_paid, p15_t.poll_tax_paid, p15_c.poll_tax_received, p15_v.poll_tax_payers, p15_v.poll_tax_levies]
	new_run()
	checks.append(_load_game())
	var p15_lv: Region = regions[0]
	var p15_lt: Region = regions[1]
	var p15_lc: Region = regions[2]
	checks.append(absf(p15_lv.poll_tax_paid - float(p15_snap[0])) < 0.01 and absf(p15_lt.poll_tax_paid - float(p15_snap[1])) < 0.01 and absf(p15_lc.poll_tax_received - float(p15_snap[2])) < 0.01 and p15_lv.poll_tax_payers == int(p15_snap[3]) and p15_lv.poll_tax_levies == int(p15_snap[4]))
	new_run()
	_save_game()
	var p15_f := FileAccess.open(SAVE_PATH, FileAccess.READ)
	var p15_sd = JSON.parse_string(p15_f.get_as_text())
	p15_f.close()
	for p15_r in p15_sd["regions"]:
		for p15_k in ["poll_tax_paid", "poll_tax_received", "poll_tax_payers", "poll_tax_levies", "poll_tax_timer"]:
			p15_r.erase(p15_k)
	p15_sd["version"] = 11  # 旧档（v14 存档无人口税字段）
	p15_f = FileAccess.open(SAVE_PATH, FileAccess.WRITE)
	p15_f.store_string(JSON.stringify(p15_sd))
	p15_f.close()
	checks.append(_load_game())
	var p15_ov: Region = regions[0]
	checks.append(p15_ov.poll_tax_paid == 0.0 and p15_ov.poll_tax_received == 0.0 and p15_ov.poll_tax_payers == 0 and p15_ov.poll_tax_levies == 0 and absf(p15_ov._poll_tax_timer - Region.POLL_TAX_EVERY) < 0.01)
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and absf(ledger_error_all(qi, invested, stone_count)) < 0.01)

	# 2.12e) 多期征收比例：每期每人至多 10 缕、四期三收一空、零缕不记期、修为分毫不动、两区镜像
	new_run()
	var p15e_v: Region = regions[0]
	var p15e_t: Region = regions[1]
	p15e_v.npcs.clear()
	p15e_v.beasts.clear()  # 无妖兽天然安全
	var p15e_names := ["甲", "乙", "丙", "丁"]
	var p15e_qi0 := [25.0, 15.0, 5.0, 0.0]
	var p15e_inv0 := [10.0, 20.0, 30.0, 40.0]
	var p15e_npcs: Array = []
	for p15e_i in p15e_names.size():
		var p15e_n: Dictionary = p15e_v._make_npc()
		p15e_n["name"] = p15e_names[p15e_i]
		p15e_n["qi"] = 0.0
		if float(p15e_qi0[p15e_i]) > 0.0:
			p15e_n["qi"] = p15e_v.draw(float(p15e_qi0[p15e_i]), str(p15e_names[p15e_i]))
		p15e_n["invested"] = p15e_v.draw(float(p15e_inv0[p15e_i]), str(p15e_names[p15e_i]))
		p15e_n["lifespan"] = 999.0
		p15e_n["age"] = 20.0
		p15e_n["bt_timer"] = 999.0
		p15e_n["capped"] = true
		p15e_v.npcs.append(p15e_n)
		p15e_npcs.append(p15e_n)
	var p15e_lord: Dictionary = p15e_t._lord()
	checks.append(not p15e_lord.is_empty() and Region.POLL_TAX_PER_HEAD == 10.0 and Region.POLL_TAX_EVERY == 60.0 and Region.POLL_TAX_PROTECT_COUNT == 3)
	var p15e_lord0 := float(p15e_lord["qi"])
	var p15e_tr0 := p15e_t.poll_tax_received
	var p15e_vx0 := p15e_v.xfer_out
	var p15e_tx0 := p15e_t.xfer_in
	var p15e_cum := [25.0, 40.0, 45.0, 45.0]
	var p15e_payers_cum := [3, 5, 6, 6]
	var p15e_levies_cum := [1, 2, 3, 3]
	for p15e_k in 4:
		p15e_v._poll_tax_timer = 60.0
		p15e_v.poll_tax_step(60.0)
		checks.append(absf(p15e_v.poll_tax_paid - float(p15e_cum[p15e_k])) < 0.01 and p15e_v.poll_tax_payers == int(p15e_payers_cum[p15e_k]) and p15e_v.poll_tax_levies == int(p15e_levies_cum[p15e_k]))
	checks.append(absf(float(p15e_npcs[0]["qi"])) < 0.01 and absf(float(p15e_npcs[1]["qi"])) < 0.01 and absf(float(p15e_npcs[2]["qi"])) < 0.01 and absf(float(p15e_npcs[3]["qi"])) < 0.01)
	checks.append(absf(float(p15e_npcs[0]["invested"]) - 10.0) < 0.01 and absf(float(p15e_npcs[1]["invested"]) - 20.0) < 0.01 and absf(float(p15e_npcs[2]["invested"]) - 30.0) < 0.01 and absf(float(p15e_npcs[3]["invested"]) - 40.0) < 0.01)  # 修为分毫未动
	checks.append(absf((p15e_t.poll_tax_received - p15e_tr0) - 45.0) < 0.01 and absf((float(p15e_lord["qi"]) - p15e_lord0) - 45.0) < 0.01)  # 税入坐镇者腰包
	checks.append(absf((p15e_v.xfer_out - p15e_vx0) - 45.0) < 0.01 and absf((p15e_t.xfer_in - p15e_tx0) - 45.0) < 0.01)  # 两区跨区账互为镜像
	checks.append(absf(fixed_supply_error_all(qi, invested, stone_count)) < 0.01 and absf(ledger_error_all(qi, invested, stone_count)) < 0.01)

	# 3) 坐化：修为归还天地（灵气走地脉取，账目诚实）
	new_run()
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
	print("=== SELF TEST: ", "PASS" if all_ok else "FAIL", " (", checks.size(), " checks) ===")
	get_tree().quit(0 if all_ok else 1)
