class_name Region
extends RefCounted
## 一方天地：环境灵气池 + 村中修士（NPC）
##
## 守恒律（经济不崩的根本保证）：
##   环境灵气 + 所有修士持有(灵气+已炼修为) == 初始灵气 + 灵脉累计产出
##   固定总量：环境灵气 + 灵脉蕴藏 + 全体持有 == 总盘子 M（永不变）
##
## 任何灵气转移都必须走 draw / deposit 两个入口，账目始终闭合：
## - draw：环境 → 修士（环境不足则按实际可得打折）
## - deposit：修士 → 环境（坐化返还、突破失败溃散、飞升归还）
## 飞升不是销毁：修为尽数归还此界，人去彼方——此界灵气永不减损。

const LAYER_GROWTH := 1.35
const YEAR_SECONDS := 12.0
const MAX_POP := 8                # 缺省人口上限（村规格：小庙容不下大菩萨）；都会另设 pop_max
const POP_FLOOR := 3              # 生态保底线：村中修士低于此数，下一个觉醒的少年必然入道（村庄不灭）
const SPAWN_INTERVAL := 60.0      # 每隔多少息检查是否有凡人觉醒
const SPAWN_CHANCE := 0.5
const NPC_BASE_RATE := 6.0        # NPC 基础吐纳（灵气/息）——v3.0 起村民改为采灵植炼化

# ---------- 灵植与妖兽（采集驱动经济） ----------
# 铁律（沙盘 v0.2）：修士无一例外不直接引天地灵气，只能炼化载体。
# 灵田 = 生态电池：灵植把地脉灵气吸进植株（活账户），修士从植株上割取。
# 12 株 × 12/息 吸灵 ≈ 匹配灵脉 120/息——底层产能约束上层规模。
const PLANT_MAX := 12             # 田间灵植上限
const PLANT_SPAWN_EVERY := 12.0   # 平均多少息滋发一株（低于上限时）
const PLANT_RATE := 12.0          # 灵植吸灵速率（灵气/息 ×浓度）
const PLANT_CAP := 3000.0         # 单株蕴灵上限（到了就生长冻结——挖走≠消失）
const PLANT_MATURE := 100.0       # 值得下手的植株蕴灵下限
const BEAST_MAX := 2
const BEAST_SPAWN_EVERY := 90.0
const BEAST_RATE := 10.0          # 妖兽吸灵速率
const BEAST_CAP := 3000.0
const NPC_CAP_REALM := 1          # 默认 NPC 境界封顶（新手村撑不起金丹：至多筑基圆满）
const NPC_BREAK_CHANCE := 0.9     # NPC 突破成功率系数（乘境界表）

# ---------- 灵石与坊市（实物货币 · 平价易货） ----------
# 灵石与灵药同族：灵石矿从环境中凝灵而出，每枚封存 STONE_QI 灵气，可被修士直接炼化——
# 因成色稳定，修仙界默认以它为货币——本质仍是物物交换（按封灵量平价折算）。
# 凝进去的灵气稳定存储，被人类当成货币（坊市以物易物：药换石）。
# 动态平衡：流通量（坊市库存+修士持有）低于软上限时矿脉凝结；修士炼化消耗。
const STONE_QI := 100.0           # 每枚灵石封存的灵气（标准成色）
const STONE_TARGET := 600.0       # 流通软上限（矿脉凝结的开关）
const MINE_INTERVAL := 20.0       # 平均多少息凝出一枚（环境有灵可凝时）
const MINE_CAP := 40              # 矿内待挖存量上限（矿道就那么深）
const MARKET_HAUL_EVERY := 30.0   # 坊市商队平均多少息来运走一枚
const MARKET_STOCK_SOFT := 300    # 坊市运货的库存软线（够了就不来抢矿）
const MARKET_LEGACY_INIT := 200   # 旧档迁移：无坊市字段的 v2 存档按此折算开业库存
const MARKET_OPEN_NPC := 2        # 村中另有几名觉醒修士后坊市自然开张——集市是修士攒出来的，不是天地设的
const MINE_SEED := 5              # 天地初开时矿中天然灵石（环境→矿藏，走账）
const GRANARY_GULP := 200.0       # 田荒时坊市粮仓回流的单次上限
# —— 从属关系（村→镇→市）：一张总账的三个层级，人才与原料皆自下而上 ——
const EMIGRATE_AFTER := 90.0      # 封顶修士在本地再盘桓多少息——地方困不住大道，人往高处走
const EMIGRATE_RETRY := 60.0      # 上级人满时再候几年（老家窝着老修士）
const CARAVAN_EVERY := 60.0       # 镇/市坊市商队平均多少息下乡一趟（收原料上行）
const CARAVAN_PLANT_QI := 300.0   # 单趟收购药材灵气上限（只割熟药，田里留青）
const CARAVAN_STONES := 2         # 单趟收购灵石上限
const CARAVAN_STONE_FLOOR := 10   # 下级坊市库存低于此数不收——不给乡下留空货架
const TITHE_RATE := 0.10          # 保护钱——高阶修士的地盘上收的租：上级坐镇者向下级抽十税其一
# 税是修士搞出来的东西，收税的是人（坐镇修士本人，税入其腰包），不是天地，也不是集市
# 上级无人镇得住场子（无坐镇者）则无人来收，税断（权力真空）；蕴藏采尽涌停，税随涌停
# （省略处诸村诸镇同理，唯不入此账——账本只录呈现的这一个村、这一个镇；市之九百三十五万，便是那省略处亿万年上贡的沉淀）
# —— v15 人口税（实验室 PollTaxRules 同源镜像）：村社提供庇护（数人成村/合力压过妖兽），
# 受庇护的在册居民每 60 息一期按人头至多缴 10 缕随身灵气（不碰修为，不足按实有、零缕不缴），
# 逐级上行入上级坐镇者腰包；无人坐镇则税断。税只是一笔转移——下级记跨区出项、上级记入项。
const POLL_TAX_PER_HEAD := 10.0   # 每人每期至多缴多少缕（取自随身灵气）
const POLL_TAX_EVERY := 60.0      # 人口税纳期（息/期；60 息 = 5 年）
const POLL_TAX_PROTECT_COUNT := 3 # 受庇护门槛：在册人数（＋在场玩家）达此数，与 POP_FLOOR/数人成村同源
# ---------- 河对岸坑田（玩家产业·鱼稻共生——《修仙录·河对岸篇：泉眼坑田》） ----------
# 数值与实验室 QiCycle·FishRiceField 同源镜像（同一套规格的两份实现，改一处须两处同改）：
# 泉眼是环境灵气的隐藏导管（坑田总进项 20/息——约当半条村灵脉，诚实的生态成本）；
# 灵稻与宝鱼分食泉眼（稻 16/息 / 鱼 4/息）；两剂品阶轨（十拍拍板「灵稻 默认是下品，
# 加一次灵鱼肥变成中品，再加一次灵牛肥变成上品。灵鱼同理，默认是下品。鱼稻共生，
# 随灵稻，一起涨品阶」）：灵鱼肥一剂（鱼粪在田）升中品、灵牛肥一剂（牛在栏）升上品——
# 一剂一档、封顶上品；稻株/鱼群上限皆照三品总表 RICE_CAPS/FISH_CAPS（稻 800/1600/2400、
# 鱼 400/800/1200——品阶的账上实义是吸灵上限，不是价格魔法；灵鱼随稻同品阶）；
# 季末鱼吃三成穗（稻→鱼易主，一缕不灭；鱼群饱和不食则钳口）；秋收稻全割、鱼捞大留小
# （留种 40 续季——带籽是种子不是存货）；灵牛吸灵即转灵粪，改土山上旱地（旱地产物留白——
# 设计待定项）。收割入「坑田粮仓」，玩家回村自取（灵气不出本区——货物不出村，人回来背）。
# 一切走 draw 流水，恒等式自动涵盖。
const PADDY_SPRING := 20.0        # 泉眼涌灵（灵气/息——坑田总进项）
const PADDY_RICE_SHARE := 0.8     # 稻份额（余者为鱼；无鱼之季泉眼全给稻，低品上限）
const PADDY_SEASON := 100.0       # 一季之长（息；季满吃穗·秋收·留种）
const PADDY_FISH_BITE := 0.3      # 季末吃穗份额（三成）
const PADDY_FISH_SEED := 40.0     # 留种鱼苗（缕——季末鱼群留此续田，可持续收成）
const PADDY_FISH_POP_CAP := 16    # 潭中宝鱼繁殖上限（条）
const PADDY_FISH_BREED_MIN := 200.0  # 季末鱼群蕴灵达此数方繁殖（带籽成群——新鱼苗不带灵，一缕不增）
const PADDY_COW_RATE := 2.0       # 灵牛吐纳（灵气/息——经牛转灵粪，改土山上旱地）
# ---------- v13 灵气争夺（DESIGN.md 2.11 · 与实验室 QiCycle 同源镜像） ----------
# 三品总表：品阶的账上实义＝吸灵上限（下/中/上 ×1/×2/×3），不是价格魔法
const CARRIER_CAPS := [1000.0, 2000.0, 3000.0]   # 灵植 / 灵兽 / 妖兽 / 药圃每株
const RICE_CAPS := [800.0, 1600.0, 2400.0]       # 灵稻（坑田沿用低/中品）
const FISH_CAPS := [400.0, 800.0, 1200.0]        # 灵鱼
const GRADE_HUNT_DEATH := [10.0, 25.0, 50.0]     # 狩猎/捕兽陨落风险（%）
# 进山：一趟占脚力（冷却），去了才知道遇到什么——空手25/灵药35/灵兽25/山险15
# v14 技艺与分工：个人野采降权，只作补充（实验室 WildernessRules.Standard 同源镜像）
const WILD_HERB_SLOTS := 2
const WILD_BEAST_SLOTS := 1
const WILD_HERB_RATE := 8.0
const WILD_BEAST_RATE := 6.0
const WILD_RESPAWN_EVERY := 30.0
const WILD_CD := 10.0
const WILD_EMPTY_WEIGHT := 25
const WILD_HERB_WEIGHT := 35
const WILD_BEAST_WEIGHT := 25
const WILD_MISHAP_WEIGHT := 15
const WILD_MISHAP_LETHAL := 30.0                 # 山险三成陨落，否则负伤
# 药圃：一片九株，整片收割（野采一株一颗，种植一片一片）
const GARDEN_PLOTS := 9
const GARDEN_RATE := 12.0
# v14 技艺与分工：玩家技艺档位（实验室 SkillRules 同源镜像）；技艺经验是知识，不入灵气账
const SKILL_FARM_BONUS := [0.0, 25.0, 50.0, 75.0]   # 灵农 L0–L3：药圃吸灵提速百分比
const RECIPE_SKILL_OUTPUT := [[400.0, 600.0, 800.0, 1000.0], [900.0, 1200.0, 1600.0, 2000.0]]
const RECIPE_SKILL_MIN_INPUT := [[500.0, 700.0, 900.0, 1100.0], [1000.0, 1300.0, 1700.0, 2200.0]]
const RECIPE_SKILL_PRICE := [[8, 12, 16, 20], [18, 24, 32, 40]]
# 群体低阶修士分工：村民职业 灵农/矿工/猎户 各 +8%/人、封顶 +40%；只提速不增量
const PROFESSIONS := ["灵农", "矿工", "猎户"]
const LABOR_BONUS_PER_NPC := 8
const LABOR_BONUS_CAP := 40
# 底层雇工岗位：矿工（占矿采石）/ 灵农（照料药圃）；灵农雇工按品阶提速药圃 8/12/16%，封顶 64%
const WORKER_JOBS := ["矿工", "灵农"]
const WORKER_FIELD_BONUS := [8, 12, 16]
const WORKER_FIELD_BONUS_CAP := 64
# 兽栏：灵兽自环境吸灵、转灵肥（转移不是产出）；种田好手给农事加成
const PEN_INTAKE := 6.0
const PEN_FERT_RATE := 2.0
const PEN_HELPER_CHANCE := 0.35
const SOIL_GRADE_COST := [0.0, 300.0, 900.0]     # 改土沉淀累计达此数，药圃升中/上品（只改上限）
# 野钓：一竿一次、冷却20息、15%上钩——零散外快，不是主粮
const FISH_SLOTS := 3
const FISH_RATE := 8.0
const FISH_RESPAWN := 40.0
const FISH_CD := 20.0
const FISH_SUCCESS := 15.0
# 丹符：加工守恒（成品≤原料、余料归原料），配方知识不入灵气账
const RECIPE_NAMES := ["回气丹", "聚灵符"]
const RECIPE_OUTPUT := [400.0, 900.0]
const RECIPE_MIN_INPUT := [500.0, 1000.0]
const RECIPE_PRICE := [8, 18]                    # 成品坊市价（灵石）——溢价来自买家/坊市已有灵石
const RECIPE_KNOWLEDGE := ["回气丹方", "聚灵符谱"]
# 野矿脉：品阶定矿容 ×1/×2/×3；斩守护兽方可占据；矿主不挥镐、雇底层散修开采；外来修士会来抢
const VEIN_BASE_CAP := 20
const VEIN_CONDENSE_EVERY := 20.0
const VEIN_SEARCH_CD := 60.0
const VEIN_RAID_EVERY := 90.0
# 底层雇工：止步炼气三/六/九层，短寿，工钱微薄（灵气/息），被妖兽吃掉转入兽腹溢出归环境
const WORKER_MAX := 4
const WORKER_WAGE := [0.5, 0.75, 1.0]
const WORKER_MAX_LAYER := [3, 6, 9]
const WORKER_BREAK_CHANCE := 0.8
# ---------- 村民性情（12 人各一套台词：join入村/harvest采药/advance精进/realmup破境/cap封顶/die坐化） ----------
const PERSONAS: Array = [
	{
		"name": "李青山", "trait": "憨厚老农",
		"join": "{n}放下锄头入了道：「先种好田，再谈成仙。」",
		"harvest": "{n}边采药边嘀咕：这草比麦子金贵多了。",
		"advance": "{n}憨憨一笑：又进一层，今晚加个菜。",
		"realmup": "【村中大事】{n}突破了！他念叨着：俺也有今天。",
		"cap": "{n}筑基圆满，说要守着这片田过完这辈子。",
		"die": "{n}像收完最后一茬庄稼那样，安详地走了。",
	},
	{
		"name": "王铁柱", "trait": "莽直壮汉",
		"join": "{n}拍着胸脯入道：「铁柱天赋异禀，必将成仙！」",
		"harvest": "{n}薅起一把灵草：小东西，跟俺回家！",
		"advance": "{n}大吼一声：痛快！再来一层！",
		"realmup": "【村中大事】{n}突破成功，笑声震得房梁掉灰。",
		"cap": "{n}筑基圆满，把村口的石碾子当哑铃天天举。",
		"die": "{n}大笑三声，溘然长逝——这条汉子到头都是响的。",
	},
	{
		"name": "赵灵溪", "trait": "温婉药女",
		"join": "{n}采药出身，觉醒灵根后轻声道：原来草木真会说话。",
		"harvest": "{n}指尖轻拢，只取所需：「留三分，草木才肯再来。」",
		"advance": "{n}浅浅一笑：又近了一步。",
		"realmup": "【村中大事】{n}破境了，全村的姑娘都来道贺。",
		"cap": "{n}筑基圆满，在田边搭了间药庐，药香整年不散。",
		"die": "{n}化作风前一片药香，村里人念了她很多年。",
	},
	{
		"name": "陈守拙", "trait": "惜字如金",
		"join": "{n}入道，只说了两个字：「修行。」",
		"harvest": "{n}采药。不多拿一株。",
		"advance": "{n}：「嗯。」",
		"realmup": "【村中大事】{n}突破了。他点了一下头，算庆祝。",
		"cap": "{n}筑基圆满，继续下田，仿佛无事发生。",
		"die": "{n}坐化了。田里那行脚印，是他留的话。",
	},
	{
		"name": "周不器", "trait": "话痨少年",
		"join": "{n}觉醒灵根，滔滔不绝讲了半个时辰成仙大计，村里人听睡着仨。",
		"harvest": "{n}边采边讲：你知道吗这株草其实大有来头我跟你说……",
		"advance": "{n}逢人就讲：我又突破了你们听说了吗！",
		"realmup": "【村中大事】{n}突破了！他的感言一直讲到后半夜。",
		"cap": "{n}筑基圆满，安静了三天——第四天又开始讲。",
		"die": "{n}坐化前拉着人说完最后一炷香的话，才肯闭眼。",
	},
	{
		"name": "吴幼薇", "trait": "娇气小姐",
		"join": "{n}入道第一天就抱怨：洞府连个梳妆台都没有。",
		"harvest": "{n}捏着鼻子采药：这草怎么碰哪儿哪儿痒！",
		"advance": "{n}哼着小曲：本小姐果然天资过人。",
		"realmup": "【村中大事】{n}破境了，转头就去坊市买了支灵钗。",
		"cap": "{n}筑基圆满，说山下凡人的胭脂铺终究配不上她了。",
		"die": "{n}坐化时妆容整齐，像赴一场早就备好的宴。",
	},
	{
		"name": "郑孤鹤", "trait": "孤傲剑客",
		"join": "{n}入道那天没人看见他来，只知道田里多了三分剑气。",
		"harvest": "{n}剑挑灵草，一株不多。",
		"advance": "{n}收剑入鞘：还不够。",
		"realmup": "【村中大事】{n}破境无喜无悲，当夜独自饮酒。",
		"cap": "{n}筑基圆满，仍每日闻鸡起舞，剑光比晨光还早。",
		"die": "{n}坐化如剑归鞘。村口老树上留了一道新剑痕。",
	},
	{
		"name": "孙采薇", "trait": "热心媒婆",
		"join": "{n}入道头一天，就把全村修士的家底盘了三遍。",
		"harvest": "{n}采药时顺路打听：你家孩子觉醒灵根了没呀？",
		"advance": "{n}突破后逢人便讲：我就说嘛，这丫头有仙缘！",
		"realmup": "【村中大事】{n}破境了！全村的红事白事据说要重新排位。",
		"cap": "{n}筑基圆满，身价看涨，说媒的门槛都快被踏破。",
		"die": "{n}坐化了。她经手说成的姻缘，比她的修为还多。",
	},
	{
		"name": "柳惊鸿", "trait": "潇洒浪子",
		"join": "{n}揣着半壶酒入道：修行嘛，图个自在。",
		"harvest": "{n}随手薅药，顺手给旁边的草浇了口酒。",
		"advance": "{n}晃着酒壶：又进一步，今晚这壶算庆祝。",
		"realmup": "【村中大事】{n}破境了，他只朝众人举了举酒壶。",
		"cap": "{n}筑基圆满，说哪儿也不去了——村里的酒好。",
		"die": "{n}饮尽最后一口酒，乘风去了。酒壶留在田埂上。",
	},
	{
		"name": "石敢当", "trait": "沉默壮汉",
		"join": "{n}入道。他没说话，把村口那棵歪脖子树扶正了。",
		"harvest": "{n}一巴掌拍碎土块，灵草完好无损地到了手里。",
		"advance": "{n}搓了搓拳，没说话。拳上的老茧厚了一层。",
		"realmup": "【村中大事】{n}突破了，声音不大，地晃了一下。",
		"cap": "{n}筑基圆满，如今一个人能搬走半条田埂。",
		"die": "{n}坐化了，像一座山安安静静地睡着了。",
	},
	{
		"name": "孟小楼", "trait": "精明账房",
		"join": "{n}入道当晚就算清了：修仙这行，回本最快。",
		"harvest": "{n}采药前先估价：这株三成利，那株五成。",
		"advance": "{n}拨着算盘：又一层，市值再涨两成。",
		"realmup": "【村中大事】{n}破境了——他先去坊市打听了灵石行情。",
		"cap": "{n}筑基圆满，账本上写着：此生回本，余皆利润。",
		"die": "{n}坐化前把账本理得整整齐齐，一笔不差。",
	},
	{
		"name": "钱多福", "trait": "抠门老汉",
		"join": "{n}入道第一句：仙长，修仙要自己带干粮吗？",
		"harvest": "{n}连根带土挖起灵草：土里兴许还有养分，不亏。",
		"advance": "{n}心疼地拍拍丹田：这一层花的灵气，值多少灵石？",
		"realmup": "【村中大事】{n}破境了！他先确认了没花一枚灵石。",
		"cap": "{n}筑基圆满，逢人便说：省着点修，能多活好些年。",
		"die": "{n}坐化了。枕头下藏着一枚他一直舍不得花的灵石。",
	},
]

var realms: Array = []
var rng: RandomNumberGenerator = null

var env := 0.0          # 环境灵气
var e_max: float = 1.0  # 环境容量（灵脉在此之上停止产出；坐化返还可短暂超出）
var vein := 0.0         # 灵脉产出（灵气/息）
var initial := 0.0      # 账本：初始环境灵气
var produced := 0.0     # 账本：灵脉累计产出
var npcs: Array = []
var stones_market := 0     # 坊市灵石库存（每枚封灵 STONE_QI，计入 holdings）
var market_open := false   # 坊市是否开张（演化：修士渐多方成集市；未开张则商队不来、无处买卖）
var cap_realm := NPC_CAP_REALM  # 本区 NPC 境界封顶（村筑基 / 镇金丹 / 市金丹——三境到金丹封顶；元婴为未来第四境、尚未入局）
# —— 从属关系（村→镇→市）：全图 1045 万即一个「郡」的总灵气，三地是郡内三级 ——
var area_name := ""          # 本区名（跨区流水的记账落款）
var parent: Region = null    # 上级区：本区封顶修士迁往之地（市无上级——金丹即全郡之巅）
var child: Region = null     # 下级区：本区坊市商队下乡收货之地（村无下级）
var plant_max := PLANT_MAX   # 灵田规模（灵气入田是唯一导管，三地皆有田；都会另有郡治规格）
var pop_max := MAX_POP       # 人口上限（每区一值：村是小庙，郡治修士如云）
var beast_max := BEAST_MAX   # 妖兽林规模（妖兽栖于乡野——唯村有）
var has_mine := true         # 矿脉（市无矿：城里的灵石全靠商路自下运来）
var xfer_out := 0.0          # 账本：跨区携出灵气（修士之身 + 商货）
var xfer_in := 0.0           # 账本：跨区携入灵气
var stones_out := 0          # 账本：商队运出灵石（枚）
var stones_in := 0           # 账本：商队运入灵石（枚）
var emigrated := 0           # 统计：迁出修士（人）
var immigrants := 0          # 统计：迁入修士（人）
var tithed := 0.0            # 统计：累计解上级贡赋灵气（村税于镇、镇税于市）
var tithed_in := 0.0         # 统计：累计自下级收讫贡赋灵气
var _tithe_acc := 0.0        # 本解运期已积贡赋（流水按趟批结）
var _tribute_timer := 45.0   # 解运报数计时
# v15 人口税（受庇护居民按人头缴，逐级上行入坐镇者腰包——纯转移，不添一缕灵气）
var poll_tax_paid := 0.0     # 统计：本区居民累计缴出人口税（计入跨区出项）
var poll_tax_received := 0.0 # 统计：本区坐镇者累计收讫人口税（计入跨区入项）
var poll_tax_payers := 0     # 统计：本区累计纳税人数（人次）
var poll_tax_levies := 0     # 统计：本区累计实收期数
var _poll_tax_timer := 60.0  # 人口税纳期计时
var _caravan_timer := 30.0   # 商队下乡计时
var mine_stock := 0        # 矿内待挖灵石（挖矿与采药同模型：世界养载体，修士来取）
var granary_qi := 0.0      # 坊市库房：收购的药材灵气（田荒时作为存药回流村民）
var stones_minted := 0     # 统计：矿脉累计凝出
var stones_burned := 0     # 统计：修士累计炼化
var _mine_timer := 10.0
var _haul_timer := 15.0
var plants: Array = []  # 灵植（活账户：{qi, age}）
var beasts: Array = []  # 妖兽（活账户：{qi, age}）
var _plant_timer := 8.0
var _beast_timer := 60.0
# 河对岸坑田（玩家产业活账户；{} = 未开垦）：{active, fish, rice_qi, fish_qi, time, seasons, cow, dry_qi, store, harvest_total}
var paddy := {}
# —— v13 山野与产业（本区玩家产业；全部计入 holdings——守恒账自动涵盖）——
var wild_herbs: Array = []    # 山野散生灵药（一株一颗）：{grade, qi}
var wild_beasts: Array = []   # 山野灵兽：{grade, qi}
var wild_fish: Array = []     # 水泽野鱼：{grade, qi}
var wild_cd := 0.0            # 进山脚力冷却（息）
var _wild_respawn := 0.0
var fish_cd := 0.0            # 野钓冷却（息）
var _fish_respawn := 0.0
var garden: Array = []        # 药圃九株各株蕴灵（一片一畦，整片收割）
var garden_grade := 0         # 药圃地力品阶（0下/1中/2上——灵肥改土提升吸灵上限）
var pen: Array = []           # 兽栏灵兽：{grade, helper, qi}
var pen_fert := 0.0           # 灵肥池（从灵兽蕴灵转出——转移不是产出）
var pen_feed := 0.0           # 兽栏饲料（玩家灵气转入）
var pen_applied := 0.0        # 已施入药圃的灵肥（改土沉淀，仍是持有）
var crafted: Array = []       # 作坊成品：{recipe, qi}（回气丹/聚灵符）
var mine_vein: Dictionary = {}  # 野矿脉：{} 无；{grade, cap, stones, has_guardian, guardian_grade, guardian_qi, claimed, condense_t, raid_t}
var workers: Array = []       # 底层雇工：{name, grade, layer, qi, invested, age, lifespan, work_carry, wage_carry}
var vein_search_cd := 0.0
var settlement_cd := 0.0
var settlement_safe := true   # 妖兽数人：本区修士是否过线（人口≥3或总实力压过最强妖兽）
var _worker_name_cursor := 0
# v13 统计（观测，不参与账目）
var wild_expeditions := 0
var wild_deaths := 0
var wild_herbs_gathered := 0
var wild_beasts_hunted := 0
var fish_casts := 0
var fish_caught := 0
var workers_dead := 0
var workers_eaten := 0
var vein_extracted := 0
var guardian_slain := 0
var raids_defended := 0
var raids_lost := 0
var crafted_sold := 0
var beast_attacks := 0
var npcs_eaten := 0
var beasts_slain_by_village := 0

# 统计（不参与账目，仅观测）
var deaths := 0
var spawns := 0
var npc_breaks := 0

var _spawn_timer := 0.0
var _name_cursor := 0

# ---------- 灵脉蕴藏（固定总量） ----------
# 总盘子 M = 初始环境灵气 + 灵脉蕴藏，永不再增。
# 蕴藏采尽 → 灵脉枯竭（depleted）→ 此界再无涌出，只剩零和相争。
const DEFAULT_RESERVE := 10000000.0
var reserve := 0.0        # 灵脉蕴藏余量
var total := 0.0          # 固定总盘子
var depleted := false     # 灵脉是否已枯竭

# ---------- 交易流水（通证账本） ----------
# 灵气即通证：涌出（灵脉把蕴藏划入流通）→ 转账（环境↔修士）→ 归还（坐化/溃散）
# 恒等式：初始灵量 + 累计涌出(produced) == 环境存量 + 修士持有（此界永不减损）
const LEDGER_KEEP := 256
var journal: Array = []        # 最近若干笔交易（环形缓冲）
var drawn_total := 0.0        # 累计转账（环境→修士）
var deposited_total := 0.0    # 累计归还（修士→环境）


func _record(op: String, from: String, to: String, amount: float) -> void:
	journal.append({"op": op, "from": from, "to": to, "amount": amount})
	if journal.size() > LEDGER_KEEP:
		journal.pop_front()


## 账本摘要（链上浏览器风格）
func audit_line() -> String:
	return "涌出 %s · 转账 %s · 归还 %s · 环境 %s · 蕴藏 %s · 灵石 %d枚（凝%d·炼%d·入%d·出%d）· 粮仓 %s · 徙出%d·迁入%d · 贡出%s·贡入%s · 人口税 出%s·入%s" % [
		fmt(produced), fmt(drawn_total), fmt(deposited_total), fmt(env), fmt(reserve),
		stones_market, stones_minted, stones_burned, stones_in, stones_out, fmt(granary_qi),
		emigrated, immigrants, fmt(tithed), fmt(tithed_in),
		fmt(poll_tax_paid), fmt(poll_tax_received),
	]


## v9 结构迁移：妖兽绝迹于市镇（妖兽栖乡野）——存量精气归还环境，走账
func fold_beasts() -> void:
	for b in beasts:
		deposit(float(b["qi"]), "妖兽绝迹")
	beasts.clear()


## v9 结构迁移：市无矿——存量矿藏视作早已采运入坊市（内部转账，账目不动总量）
func fold_mine() -> void:
	if mine_stock > 0:
		stones_market += mine_stock
		note_transfer("灵石矿", "坊市", float(mine_stock) * STONE_QI)
		mine_stock = 0


## 野外品阶：下品为主、中品渐少、上品偶见（70% / 25% / 5%）
func _roll_grade() -> int:
	var roll := rng.randi_range(1, 100)
	return 0 if roll <= 70 else (1 if roll <= 95 else 2)


## 野鱼品阶：下品为主、中品偶见、上品稀少（75% / 20% / 5%）
func _roll_fish_grade() -> int:
	var roll := rng.randi_range(1, 100)
	return 0 if roll <= 75 else (1 if roll <= 95 else 2)


func _carrier_cap(grade: int) -> float:
	return float(CARRIER_CAPS[clampi(grade, 0, 2)])


func _fish_cap(grade: int) -> float:
	return float(FISH_CAPS[clampi(grade, 0, 2)])


## v13 山野与产业初始化（全为零蕴灵载体：此后逐息自环境 draw 吸灵——开局不多吸一缕）
func _init_industry() -> void:
	wild_herbs.clear()
	for i in WILD_HERB_SLOTS:
		wild_herbs.append({"grade": _roll_grade(), "qi": 0.0})
	wild_beasts.clear()
	for i in WILD_BEAST_SLOTS:
		wild_beasts.append({"grade": _roll_grade(), "qi": 0.0})
	wild_fish.clear()
	for i in FISH_SLOTS:
		wild_fish.append({"grade": _roll_fish_grade(), "qi": 0.0})
	wild_cd = 0.0
	_wild_respawn = WILD_RESPAWN_EVERY
	fish_cd = 0.0
	_fish_respawn = FISH_RESPAWN
	garden.clear()
	for i in GARDEN_PLOTS:
		garden.append(0.0)
	garden_grade = 0
	pen.clear()
	pen_fert = 0.0
	pen_feed = 0.0
	pen_applied = 0.0
	crafted.clear()
	mine_vein = {}
	workers.clear()
	vein_search_cd = 0.0
	settlement_cd = 0.0
	settlement_safe = true
	_worker_name_cursor = 0
	wild_expeditions = 0
	wild_deaths = 0
	wild_herbs_gathered = 0
	wild_beasts_hunted = 0
	fish_casts = 0
	fish_caught = 0
	workers_dead = 0
	workers_eaten = 0
	vein_extracted = 0
	guardian_slain = 0
	raids_defended = 0
	raids_lost = 0
	crafted_sold = 0
	beast_attacks = 0
	npcs_eaten = 0
	beasts_slain_by_village = 0


func reset(p_env: float, p_e_max: float, p_vein: float, p_pop: int, p_reserve: float = DEFAULT_RESERVE) -> void:
	# 演化开局：坊市是修士文明的中间产物，天地不发开业库存——
	# 开张要等修士渐多，货要从零攒（商队运矿而来）。坊市无直接引天地灵气之权。
	market_open = false
	stones_market = 0
	stones_minted = 0
	stones_burned = 0
	granary_qi = 0.0
	mine_stock = 0
	_mine_timer = 10.0
	_haul_timer = 15.0
	env = p_env
	e_max = p_e_max
	vein = p_vein
	initial = p_env
	reserve = p_reserve
	total = p_env + p_reserve
	depleted = p_reserve <= 0.0
	produced = 0.0
	npcs.clear()
	deaths = 0
	spawns = 0
	npc_breaks = 0
	xfer_out = 0.0
	xfer_in = 0.0
	stones_out = 0
	stones_in = 0
	emigrated = 0
	immigrants = 0
	tithed = 0.0
	tithed_in = 0.0
	_tithe_acc = 0.0
	_tribute_timer = 45.0
	poll_tax_paid = 0.0
	poll_tax_received = 0.0
	poll_tax_payers = 0
	poll_tax_levies = 0
	_poll_tax_timer = POLL_TAX_EVERY
	_caravan_timer = 30.0
	plants.clear()
	beasts.clear()
	_plant_timer = 8.0
	_beast_timer = 60.0
	paddy = {}  # 河对岸荒地未开垦（玩家推进「河对岸」六回后方可激活）
	_init_industry()
	# 天地初开：矿中已有露头的天然灵石（环境→矿藏，走账；此后矿脉按 MINE_INTERVAL 再凝）
	# （市无矿——郡治之地矿脉早绝，城里灵石全靠商路自下运来）
	if has_mine:
		for i in MINE_SEED:
			if draw(STONE_QI, "灵石矿") >= STONE_QI:
				mine_stock += 1
				stones_minted += 1
	# 开局灵田：自环境划转灵气入田（走账）——品阶开局自下品为主
	for i in 4:
		plants.append({
			"qi": draw(rng.randf_range(120.0, 240.0), "灵植"),
			"age": float(rng.randi_range(1, 5)),
			"grade": _roll_grade(),
		})
	journal.clear()
	drawn_total = 0.0
	deposited_total = 0.0
	_spawn_timer = SPAWN_INTERVAL
	_name_cursor = rng.randi_range(0, PERSONAS.size() - 1)
	for i in p_pop:
		npcs.append(_make_npc())


# ================== 灵气转移（账本唯一入口） ==================

func concentration() -> float:
	return env / e_max if e_max > 0.0 else 0.0


## 浓度对吐纳效率的影响：枯竭时 ×0.2，浓郁时最高 ×1.5
func intake_mult() -> float:
	return 0.2 + 1.3 * concentration()


## 环境 → 修士：返回实际转移量（环境不足则打折）
func draw(amount: float, who: String = "?") -> float:
	var actual := minf(amount, env)
	if actual <= 0.0:
		return 0.0
	env -= actual
	drawn_total += actual
	_record("转账", "环境", who, actual)
	return actual


## 修士 → 环境（坐化返还、突破失败溃散、飞升归还）
func deposit(amount: float, who: String = "?") -> void:
	if amount > 0.0:
		env += amount
		deposited_total += amount
		_record("归还", who, "环境", amount)


## 灵脉涌出：环境未满且蕴藏有余时按流速注入（钱包内部划转：蕴藏→流通，只计一次账）
## 从属贡赋（保护钱）：上级是高阶修士的地盘——坐镇者（本地登顶者）向下级收租，十税其一入其腰包
## 无人坐镇则无人来收（权力真空，税断）；蕴藏采尽涌停，税随涌停
## 账上即时分账（区账 xfer_out / 上级 xfer_in 逐笔精确）；流水与报数按趟批结（_tithe_acc 累积，60 息一解）
func vein_step(delta: float) -> void:
	if env < e_max and reserve > 0.0:
		var made := minf(minf(vein * delta, e_max - env), reserve)
		reserve -= made
		produced += made
		var tithe := 0.0
		var lord := parent._lord() if parent != null else {}
		if not lord.is_empty():
			tithe = made * TITHE_RATE
			lord["qi"] = float(lord["qi"]) + tithe
			xfer_out += tithe
			tithed += tithe
			parent.xfer_in += tithe
			parent.tithed_in += tithe
			_tithe_acc += tithe
		env += made - tithe
		_record("涌出", "灵脉", "环境", made - tithe)


## 坐镇者（本地登顶者）：修为至本地封顶的现存最强修士——地盘的主人，保护钱的收租人
## 空字典 = 无人坐镇（权力真空：镇不住场子，也就收不了下级的税）
func _lord() -> Dictionary:
	var best := {}
	for n in npcs:
		if int(n["realm"]) < cap_realm:
			continue
		if best.is_empty() or int(n["realm"]) > int(best["realm"]) \
				or (int(n["realm"]) == int(best["realm"]) and float(n["invested"]) > float(best["invested"])):
			best = n
	return best


# ================== 账本核验 ==================

## 全体账户持有：坊市（灵石封灵 + 粮仓） + 矿藏 + 灵植妖兽 + 村民（灵气 + 已炼修为）
## 灵石是灵气载体：每枚封 STONE_QI，计入账本（矿里的、坊市的、修士兜里的都算）
func holdings() -> float:
	var s := float(stones_market + mine_stock) * STONE_QI + granary_qi
	for p in plants:
		s += float(p["qi"])
	for b in beasts:
		s += float(b["qi"])
	for n in npcs:
		s += float(n["qi"]) + float(n["invested"])
	s += paddy_holdings()  # 河对岸坑田（玩家产业——守恒账自动涵盖）
	s += industry_holdings()  # v13 山野/药圃/兽栏/野钓/丹符/矿脉/雇工（全部载体持有）
	return s


## v13 产业持有（缕）：山野载体 + 药圃九株 + 兽栏灵兽/灵肥/饲料/改土 + 作坊成品
## + 矿脉守护兽与矿中未采灵石 + 雇工随身灵气与修为
func industry_holdings() -> float:
	var s := 0.0
	for h in wild_herbs:
		s += float(h["qi"])
	for b in wild_beasts:
		s += float(b["qi"])
	for f in wild_fish:
		s += float(f["qi"])
	for g in garden:
		s += float(g)
	for b in pen:
		s += float(b["qi"])
	s += pen_fert + pen_feed + pen_applied
	for c in crafted:
		s += float(c["qi"])
	if not mine_vein.is_empty():
		s += float(mine_vein.get("guardian_qi", 0.0))
		s += float(int(mine_vein.get("stones", 0))) * STONE_QI
	for w in workers:
		s += float(w["qi"]) + float(w["invested"])
	return s


## 矿脉中未采出的灵石枚数（灵石枚数守恒全图核账用）
func vein_stones() -> int:
	if mine_vein.is_empty():
		return 0
	return int(mine_vein.get("stones", 0))


## 守恒核验：传入玩家灵气、已炼修为与持有的灵石（灵石按封灵量计）
## 从属口径：跨区携出（修士之身/商货）计入本区流出，携入计入流入——区账自平，全图恒等
func ledger_error(player_qi: float, player_invested: float, player_stones := 0) -> float:
	var tracked := env + holdings() + xfer_out + player_qi + player_invested + float(player_stones) * STONE_QI
	return tracked - (initial + produced + xfer_in)


func fixed_supply_error(player_qi: float, player_invested: float, player_stones := 0) -> float:
	var tracked := env + reserve + holdings() + xfer_out - xfer_in + player_qi + player_invested + float(player_stones) * STONE_QI
	return tracked - total


## 村民采集：按需浅采·植株存续（真·割所需——只割长得过本层需求的株，余株续长）
## 吸满冻结的熟株（至 PLANT_CAP 不再生长）整株可收——田里的「熟庄稼」，挖走≠消失
## 乡里不杀株：田是全村的活命本钱，养肥了才有得割（灵田=生态电池由此真正充上电）
## 田荒无熟可收时，村民取坊市粮仓所存灵药炼化（粮仓来自玩家售药入仓）
func _npc_harvest(n: Dictionary, log_cb: Callable) -> void:
	var room: float = need_of(n) - float(n["qi"])
	if room < 1.0:
		return
	for idx in plants.size():
		var p: Dictionary = plants[idx]
		var avail := float(p["qi"])
		if avail > room:
			var take := room
			if avail - take < 1.0:
				take = avail  # 恰好割平——残株不足 1 连根收走（账目不留碎屑）
				plants.remove_at(idx)
			p["qi"] = avail - take
			n["qi"] = float(n["qi"]) + take
			note_transfer("灵植", str(n["name"]), take)
			if rng.randf() < 0.25:
				_log_cb(log_cb, _persona_line(n, "harvest") + "（+%s）" % fmt(take))
			return
	# 熟株放电：冻结在品阶吸灵上限的存量（灵田电池的收成）
	for idx in plants.size():
		var p: Dictionary = plants[idx]
		var avail := float(p["qi"])
		if avail >= _carrier_cap(int(p.get("grade", 0))):
			var take := minf(avail, room)
			p["qi"] = avail - take
			if float(p["qi"]) < 1.0:
				plants.remove_at(idx)
			n["qi"] = float(n["qi"]) + take
			note_transfer("灵植", str(n["name"]), take)
			if rng.randf() < 0.2:
				_log_cb(log_cb, "%s 收了一株吸饱灵气的熟药（+%s）。" % [str(n["name"]), fmt(take)])
			return
	# 田荒：坊市粮仓存药回流（粮仓 → 村民；静默走账）
	if granary_qi >= 1.0:
		var refund: float = minf(minf(granary_qi, room), GRANARY_GULP)
		if refund >= 1.0:
			granary_qi -= refund
			n["qi"] = float(n["qi"]) + refund
			note_transfer("坊市粮仓", str(n["name"]), refund)
			rng.randf()  # 保持随机流序列稳定（原 30% 播报掷骰位）


## 账户间内部转账记账（不动环境，只记流水）
func note_transfer(from_who: String, to_who: String, amount: float) -> void:
	if amount > 0.0:
		_record("转账", from_who, to_who, amount)


## 玩家采集（被动/打坐/丹药共用）：从最肥的灵植被上按量割取
## 部分收割，植株存续；残株不足 1 时连根收走（余额精确归零再移除，账目不留碎屑）
func drain_plants(amount: float) -> float:
	if amount <= 0.0 or plants.is_empty():
		return 0.0
	var remaining := amount
	var got := 0.0
	var order: Array = plants.duplicate()
	order.sort_custom(func(a, b) -> bool: return float(a["qi"]) > float(b["qi"]))
	for p in order:
		if remaining <= 0.0:
			break
		var avail: float = float(p["qi"])
		if avail <= 0.0:
			continue
		var take: float = minf(avail, remaining)
		if avail - take < 1.0:
			take = avail
		p["qi"] = avail - take
		remaining -= take
		got += take
	for i in range(plants.size() - 1, -1, -1):
		if float(plants[i]["qi"]) <= 0.0:
			plants.remove_at(i)
	if got > 0.0:
		note_transfer("灵植", "玩家", got)
	return got


## 奇遇载体：环境灵气先凝入遗宝（载体账户），再由玩家收取
## ——修士不直接引天地灵气，奇遇所得也是「采集物」
func collect_windfall(amount: float) -> float:
	if amount <= 0.0:
		return 0.0
	var got := draw(amount, "奇遇")
	if got <= 0.0:
		return 0.0
	note_transfer("奇遇", "玩家", got)
	return got


## 玩家采集（事件用）：取蕴灵最足的一株（整株转移，可采未熟之株——挖走≠消失）
func harvest_best_plant() -> float:
	var best := -1
	var best_qi := 0.0
	for i in plants.size():
		if float(plants[i]["qi"]) > best_qi:
			best_qi = float(plants[i]["qi"])
			best = i
	if best < 0 or best_qi < 1.0:
		return 0.0
	plants.remove_at(best)
	note_transfer("灵植", "玩家", best_qi)
	return best_qi


## 玩家狩猎：挑最弱的一头妖兽下手（整头精气转移）
func hunt_weakest_beast() -> float:
	var weak := -1
	var weak_qi := 1e18
	for i in beasts.size():
		if float(beasts[i]["qi"]) < weak_qi:
			weak_qi = float(beasts[i]["qi"])
			weak = i
	if weak < 0 or weak_qi < 1.0:
		return 0.0
	beasts.remove_at(weak)
	note_transfer("妖兽", "玩家", weak_qi)
	return weak_qi


func mature_plant_count() -> int:
	var c := 0
	for p in plants:
		if float(p["qi"]) >= PLANT_MATURE:
			c += 1
	return c


func total_plant_qi() -> float:
	var s := 0.0
	for p in plants:
		s += float(p["qi"])
	return s


# ================== 河对岸坑田（玩家产业·鱼稻共生） ==================

## 坑田演化一息（零随机——速率全确定，账只走 draw/note_transfer）：
##   ① 灵稻吐纳（泉眼经水系入稻；鱼粪在田 → 中品上限）；
##   ② 宝鱼吐纳（泉眼分流直入鱼身——带籽宝鱼开局为零，全凭潭中自吸长大）；
##   ③ 灵牛吐纳（牛是过手管道：吸多少先改土多少——灵粪即旱地改土的沉淀）；
##   ④ 季满结算：鱼吃三成穗（稻→鱼易主）→ 宝鱼繁殖（带籽成群，条数翻倍至潭容上限；
##       新鱼苗不带灵，一缕不增）→ 秋收（稻全割入灵稻仓、鱼捞大留小入宝鱼仓）→
##       留种鱼苗在潭续季，稻籽无蕴灵、来春从零再吸。
## 收割所得入坑田粮仓（灵稻仓/宝鱼仓分开记账，计入本区持有）——可售予村中坊市
## （paddy_sell）或由玩家取回炼化（paddy_take_store）；灵气不出本区。
## 坑田品阶（十拍两剂）：灵稻默认下品；灵鱼肥一剂（鱼粪在田）升中品、灵牛肥一剂（牛在栏）
## 升上品——一剂一档、封顶上品（无鱼之田，牛粪亦是肥）。稻/鱼上限照三品总表索引此档。
func paddy_grade() -> int:
	if not (paddy is Dictionary) or not bool(paddy.get("active", false)):
		return 0
	var g := (1 if bool(paddy.get("fish", false)) else 0) + (1 if bool(paddy.get("cow", false)) else 0)
	return clampi(g, 0, 2)


func paddy_step(delta: float) -> float:
	if not (paddy is Dictionary) or not bool(paddy.get("active", false)):
		return 0.0
	var has_fish := bool(paddy.get("fish", false))
	var grade := paddy_grade()
	# ① 灵稻吐纳（泉眼分流·稻：两剂品阶轨——灵鱼肥升中品、灵牛肥升上品，
	# 稻株蕴灵上限照三品总表 800/1600/2400）
	var cap: float = RICE_CAPS[grade]
	var rice_rate: float = PADDY_SPRING * (PADDY_RICE_SHARE if has_fish else 1.0)
	var give_rice: float = minf(minf(rice_rate * delta, cap - float(paddy["rice_qi"])), env)
	if give_rice > 0.0:
		draw(give_rice, "泉眼·灵稻")
		paddy["rice_qi"] = float(paddy["rice_qi"]) + give_rice
	# ② 宝鱼吐纳（泉眼分流·鱼：灵鱼随稻同品阶——鱼群蕴灵上限照三品总表 400/800/1200）
	if has_fish:
		var give_fish: float = minf(minf((PADDY_SPRING - rice_rate) * delta, FISH_CAPS[grade] - float(paddy["fish_qi"])), env)
		if give_fish > 0.0:
			draw(give_fish, "泉眼·宝鱼")
			paddy["fish_qi"] = float(paddy["fish_qi"]) + give_fish
	# ③ 灵牛吐纳（吸即转灵粪——改土山上旱地，产物留白）
	if bool(paddy.get("cow", false)):
		var give_cow: float = minf(PADDY_COW_RATE * delta, env)
		if give_cow > 0.0:
			draw(give_cow, "泉眼·灵牛")
			paddy["dry_qi"] = float(paddy.get("dry_qi", 0.0)) + give_cow
			note_transfer("灵牛", "旱地改土", give_cow)
	# ④ 季满结算：吃穗 → 繁殖 → 秋收分仓 → 留种 → 来春重播
	paddy["time"] = float(paddy.get("time", 0.0)) + delta
	if float(paddy["time"]) >= PADDY_SEASON:
		paddy["time"] = float(paddy["time"]) - PADDY_SEASON
		paddy["seasons"] = int(paddy.get("seasons", 0)) + 1
		if has_fish:
			# 鱼吃穗：三成稻穗入鱼腹（载体间易主——灵气一缕不灭，只挪了地方；
			# 鱼群随稻同品阶，饱和不食则钳口——升上品后鱼群上限放开，三成吃得下）
			var bite: float = minf(float(paddy["rice_qi"]) * PADDY_FISH_BITE, FISH_CAPS[grade] - float(paddy["fish_qi"]))
			if bite > 0.0:
				paddy["rice_qi"] = float(paddy["rice_qi"]) - bite
				paddy["fish_qi"] = float(paddy["fish_qi"]) + bite
				note_transfer("灵稻", "宝鱼", bite)
			# 宝鱼繁殖（带籽成群）：鱼群蕴灵足够则季末翻倍，至多潭容 16 尾——
			# 新鱼苗是零蕴灵的载体（多几张嘴分食泉眼鱼份，不凭空添一缕灵气）
			var fish_n: int = maxi(int(paddy.get("fish_n", 1)), 1)
			if float(paddy["fish_qi"]) >= PADDY_FISH_BREED_MIN and fish_n < PADDY_FISH_POP_CAP:
				paddy["fish_n"] = mini(fish_n * 2, PADDY_FISH_POP_CAP)
			else:
				paddy["fish_n"] = fish_n
		# 秋收：稻全割入灵稻仓、鱼捞大留小入宝鱼仓（分仓记账——灵稻与宝鱼皆可售予坊市）
		var rice_gained: float = float(paddy["rice_qi"])
		paddy["rice_qi"] = 0.0
		var fish_gained := 0.0
		if has_fish and float(paddy["fish_qi"]) > PADDY_FISH_SEED:
			fish_gained = float(paddy["fish_qi"]) - PADDY_FISH_SEED
			paddy["fish_qi"] = PADDY_FISH_SEED
		if rice_gained > 0.0:
			paddy["store_rice"] = float(paddy.get("store_rice", 0.0)) + rice_gained
			note_transfer("坑田灵稻", "坑田灵稻仓", rice_gained)
		if fish_gained > 0.0:
			paddy["store_fish"] = float(paddy.get("store_fish", 0.0)) + fish_gained
			note_transfer("坑田宝鱼", "坑田宝鱼仓", fish_gained)
		var gained: float = rice_gained + fish_gained
		if gained > 0.0:
			paddy["harvest_total"] = float(paddy.get("harvest_total", 0.0)) + gained
			return gained
	return 0.0


## 坑田粮仓（灵稻仓 + 宝鱼仓合计，缕）
func paddy_granary_total() -> float:
	if not (paddy is Dictionary):
		return 0.0
	return float(paddy.get("store_rice", 0.0)) + float(paddy.get("store_fish", 0.0))


## 坑田出产报价：灵稻仓/宝鱼仓可兑多少灵石（整枚成交，余缕留仓——不动账户）
func paddy_quote_sell(kind: String) -> int:
	if not (paddy is Dictionary) or not bool(paddy.get("active", false)):
		return 0
	var key := "store_rice" if kind == "rice" else "store_fish"
	return int(float(paddy.get(key, 0.0)) / STONE_QI)


## 坑田出产售予坊市：灵稻/宝鱼按封灵量平价兑灵石（整枚成交，余缕留仓；
## 坊市库存不足时按现有库存量成交，售罄则拒收）。与 market_sell_plants 同一套平价账：
## 出产灵气入坊市粮仓、灵石自坊市库存付出——两边账户都在村账内，恒等式不动分毫。
func paddy_sell(kind: String) -> int:
	if not (paddy is Dictionary) or not bool(paddy.get("active", false)):
		return 0
	var key := "store_rice" if kind == "rice" else "store_fish"
	var total_qi := float(paddy.get(key, 0.0))
	if total_qi < STONE_QI:
		return 0
	var want_stones := int(total_qi / STONE_QI)
	var stones := mini(want_stones, stones_market)
	if stones < 1:
		return 0
	var sold_qi := float(stones) * STONE_QI
	paddy[key] = total_qi - sold_qi
	stones_market -= stones
	granary_qi += sold_qi
	var label := "坑田灵稻" if kind == "rice" else "坑田宝鱼"
	note_transfer(label, "坊市", sold_qi)
	note_transfer("坊市", "玩家", sold_qi)
	return stones


## 玩家取回粮仓：坑田粮仓（灵稻仓 + 宝鱼仓）→ 玩家（村账内易主——灵气不出本区，人回来背）
func paddy_take_store() -> float:
	if paddy is Dictionary:
		var s: float = paddy_granary_total()
		if s > 0.0:
			paddy["store_rice"] = 0.0
			paddy["store_fish"] = 0.0
			note_transfer("坑田粮仓", "玩家", s)
		return s
	return 0.0


## 坑田持有（灵稻 + 宝鱼 + 旱地改土沉淀 + 灵稻仓 + 宝鱼仓——恒等式自动涵盖）
func paddy_holdings() -> float:
	if not (paddy is Dictionary) or not bool(paddy.get("active", false)):
		return 0.0
	return float(paddy.get("rice_qi", 0.0)) + float(paddy.get("fish_qi", 0.0)) \
		+ float(paddy.get("dry_qi", 0.0)) + float(paddy.get("store_rice", 0.0)) \
		+ float(paddy.get("store_fish", 0.0))


# ================== 坊市（实物货币 · 平价易货） ==================
# 灵石=载体：每枚封灵 STONE_QI。坊市按封灵量平价收药（无滑点，纯物物交换）。
# 矿脉凝结：流通量（坊市库存+修士持有）低于软上限且环境有灵时凝新石（走 draw 账）。
# 粮仓：坊市把收来的药材灵气存仓（来源玩家售药；田荒时回流村民）。

## 田间蕴灵最高的 count 株（跳过碎株）合计灵气——卖药报价与成交共用
func _top_plants_qi(count: int) -> float:
	if count <= 0 or plants.is_empty():
		return 0.0
	var idxs: Array = []
	for i in plants.size():
		idxs.append(i)
	idxs.sort_custom(func(a, b) -> bool: return float(plants[a]["qi"]) > float(plants[b]["qi"]))
	var total := 0.0
	for k in mini(count, idxs.size()):
		if float(plants[idxs[k]]["qi"]) >= 1.0:
			total += float(plants[idxs[k]]["qi"])
	return total


## 纯报价：卖 count 株药材可兑多少灵石（按封灵量平价，不动任何账户）
func market_quote_sell_plants(count: int, premium := 1.0) -> int:
	return int(_top_plants_qi(count) * premium / STONE_QI)


## 卖药材换灵石：取田间最肥的 count 株整株售予坊市（平价，premium 为商队加价系数）
## 药材灵气入坊市粮仓，灵石自坊市库存付出（库存不足则整笔拒收）。
func market_sell_plants(count: int, premium := 1.0) -> int:
	if count <= 0 or plants.is_empty():
		return 0
	var idxs: Array = []
	for i in plants.size():
		idxs.append(i)
	idxs.sort_custom(func(a, b) -> bool: return float(plants[a]["qi"]) > float(plants[b]["qi"]))
	var total_qi := 0.0
	var take: Array = []
	for k in mini(count, idxs.size()):
		var qi_v: float = float(plants[idxs[k]]["qi"])
		if qi_v < 1.0:
			continue
		total_qi += qi_v
		take.append(idxs[k])
	if total_qi < 1.0:
		return 0
	var stones := int(total_qi * premium / STONE_QI)
	if stones < 1 or stones > stones_market:
		return 0
	stones_market -= stones
	granary_qi += total_qi
	take.sort()
	for k in range(take.size() - 1, -1, -1):
		plants.remove_at(take[k])
	note_transfer("灵植", "坊市", total_qi)
	note_transfer("坊市", "玩家", float(stones) * STONE_QI)
	return stones


## 修士炼化灵石：灵石封存的灵气转入修士（灵石消亡，动态平衡的消耗端）
## 返回获得的灵气；坊市统计 stones_burned 由调用方入账（玩家自炼）。
func absorb_stones(stones_in: int, who: String) -> float:
	if stones_in <= 0:
		return 0.0
	stones_burned += stones_in
	var qi_out: float = float(stones_in) * STONE_QI
	note_transfer("灵石（%s）" % who, who, qi_out)
	return qi_out


## 灵石支付回流坊市库存（商贩收的钱终归流回市面——灵石是载体，不能凭空消失）
func stones_to_market(n: int) -> void:
	if n > 0:
		stones_market += n


## （旧制）修士挖矿：从矿藏取走至多 n 枚——v13 起玩家界面不再调用（矿只由 NPC 矿工/商队采运入市）
func dig_stones(n: int) -> int:
	if n <= 0 or mine_stock <= 0:
		return 0
	var got := mini(n, mine_stock)
	mine_stock -= got
	note_transfer("灵石矿", "玩家", float(got) * STONE_QI)
	return got


# ================== v13 山野与产业（野采进山 · 药圃 · 兽栏 · 野钓 · 丹符 · 矿脉 · 雇工） ==================

## 进山一息演化：散生灵药/灵兽/野鱼自本区环境 draw 吸灵（受品阶上限钳制），空位节律补生
## v14：猎户群体加成只提速山野载体吸灵（仍受品阶上限与环境余额钳制）
func wild_step(delta: float) -> void:
	wild_cd = maxf(wild_cd - delta, 0.0)
	var hunter_mult := 1.0 + float(labor_bonus_percent("猎户")) / 100.0
	for h in wild_herbs:
		var cap := _carrier_cap(int(h.get("grade", 0)))
		if float(h["qi"]) < cap:
			var want := minf(WILD_HERB_RATE * hunter_mult * delta, cap - float(h["qi"]))
			h["qi"] = float(h["qi"]) + draw(want, "山野灵药")
	for b in wild_beasts:
		var cap := _carrier_cap(int(b.get("grade", 0)))
		if float(b["qi"]) < cap:
			var want := minf(WILD_BEAST_RATE * hunter_mult * delta, cap - float(b["qi"]))
			b["qi"] = float(b["qi"]) + draw(want, "山野灵兽")
	_wild_respawn -= delta
	if _wild_respawn <= 0.0:
		_wild_respawn = WILD_RESPAWN_EVERY
		if wild_herbs.size() < WILD_HERB_SLOTS:
			wild_herbs.append({"grade": _roll_grade(), "qi": 0.0})
		if wild_beasts.size() < WILD_BEAST_SLOTS:
			wild_beasts.append({"grade": _roll_grade(), "qi": 0.0})


func fish_step(delta: float) -> void:
	fish_cd = maxf(fish_cd - delta, 0.0)
	for f in wild_fish:
		var cap := _fish_cap(int(f.get("grade", 0)))
		if float(f["qi"]) < cap:
			var want := minf(FISH_RATE * delta, cap - float(f["qi"]))
			f["qi"] = float(f["qi"]) + draw(want, "野鱼")
	_fish_respawn -= delta
	if _fish_respawn <= 0.0:
		_fish_respawn = FISH_RESPAWN
		if wild_fish.size() < FISH_SLOTS:
			wild_fish.append({"grade": _roll_fish_grade(), "qi": 0.0})


func _pick_nonzero_idx(arr: Array) -> int:
	if arr.is_empty():
		return -1
	var start := rng.randi_range(0, arr.size() - 1)
	for k in arr.size():
		var idx: int = (start + k) % arr.size()
		if float(arr[idx]["qi"]) > 0.0:
			return idx
	return -1


## 进山一趟（遭遇表）：空手25 / 灵药35 / 灵兽25 / 山险15。
## 灵药当场整株易主（返回 qi 由玩家收取）；灵兽先不结算，交游戏侧让玩家选猎杀/捕获；
## 山险三成陨落（由游戏侧走坐化同账 deposit）、否则负伤。进山不产一缕无源灵气。
func wild_enter() -> Dictionary:
	if wild_cd > 0.0:
		return {"outcome": "cooldown", "cd": wild_cd}
	wild_cd = WILD_CD
	wild_expeditions += 1
	var total := WILD_EMPTY_WEIGHT + WILD_HERB_WEIGHT + WILD_BEAST_WEIGHT + WILD_MISHAP_WEIGHT
	var roll := rng.randi_range(1, total)
	if roll <= WILD_EMPTY_WEIGHT:
		return {"outcome": "empty"}
	roll -= WILD_EMPTY_WEIGHT
	if roll <= WILD_HERB_WEIGHT:
		var idx := _pick_nonzero_idx(wild_herbs)
		if idx < 0:
			return {"outcome": "empty"}
		var grade := int(wild_herbs[idx].get("grade", 0))
		var got := float(wild_herbs[idx]["qi"])
		wild_herbs.remove_at(idx)
		wild_herbs_gathered += 1
		note_transfer("山野灵药", "玩家", got)
		return {"outcome": "herb", "grade": grade, "qi": got}
	roll -= WILD_HERB_WEIGHT
	if roll <= WILD_BEAST_WEIGHT:
		var idx := _pick_nonzero_idx(wild_beasts)
		if idx < 0:
			return {"outcome": "empty"}
		var grade := int(wild_beasts[idx].get("grade", 0))
		var got := float(wild_beasts[idx]["qi"])
		return {"outcome": "beast", "grade": grade, "qi": got, "index": idx}
	# 山险：不产灵气，重则陨落、轻则负伤
	var lethal := rng.randf() * 100.0 <= WILD_MISHAP_LETHAL
	return {"outcome": "mishap", "lethal": lethal}


## 结算进山遇到的灵兽：猎杀（hunt=true 得整头蕴灵）或捕获（入兽栏）——
## 两者皆先掷陨落风险（按品阶 10/25/50%）；陨落时灵兽仍在山野，玩家随身修为由游戏侧全额 deposit 归还。
## roll_override >= 0 时用于自检确定性（0 = 必陨落，100 = 必平安）。
func wild_resolve_beast(index: int, capture: bool, roll_override := -1.0) -> Dictionary:
	if index < 0 or index >= wild_beasts.size():
		return {"outcome": "invalid"}
	var b: Dictionary = wild_beasts[index]
	var grade := int(b.get("grade", 0))
	var qi := float(b["qi"])
	var roll := roll_override if roll_override >= 0.0 else rng.randf() * 100.0
	if roll <= float(GRADE_HUNT_DEATH[clampi(grade, 0, 2)]):
		wild_deaths += 1
		return {"outcome": "died", "died": true, "grade": grade, "capture": capture}
	wild_beasts.remove_at(index)
	if capture:
		var helper := rng.randf() < PEN_HELPER_CHANCE
		pen.append({"grade": grade, "helper": helper, "qi": qi})
		note_transfer("山野灵兽", "兽栏", qi)
		return {"outcome": "captured", "died": false, "grade": grade, "qi": qi, "helper": helper}
	wild_beasts_hunted += 1
	note_transfer("山野灵兽", "玩家", qi)
	return {"outcome": "hunted", "died": false, "grade": grade, "qi": qi}


## 药圃九株：每株自环境 draw 吸灵至品阶上限；种田好手（兽栏 helper）给农事提速加成（只改速度不增总量）
func helper_bonus_percent() -> int:
	var pct := 0
	for b in pen:
		if bool(b.get("helper", false)):
			pct += 10 * (clampi(int(b.get("grade", 0)), 0, 2) + 1)
	return pct


## 群体低阶修士职业加成（v14）：本区村民中从事该营生者 ×8%/人，封顶 40%——只提速不增量
func labor_bonus_percent(profession: String) -> int:
	var count := 0
	for n in npcs:
		if str(n.get("profession", "")) == profession:
			count += 1
	return mini(count * LABOR_BONUS_PER_NPC, LABOR_BONUS_CAP)


## 灵农雇工（job=灵农）对药圃的提速加成：按品阶 8/12/16%，总计封顶 64%；只出劳力不增量
func worker_field_bonus_percent() -> int:
	var total := 0
	for w in workers:
		if str(w.get("job", "矿工")) == "灵农":
			total += int(WORKER_FIELD_BONUS[clampi(int(w.get("grade", 0)), 0, 2)])
	return mini(total, WORKER_FIELD_BONUS_CAP)


func garden_step(delta: float, farm_level := 0) -> void:
	if garden.is_empty():
		return
	var cap := _carrier_cap(garden_grade)
	var bonus := float(SKILL_FARM_BONUS[clampi(farm_level, 0, 3)]) \
		+ float(helper_bonus_percent()) + float(worker_field_bonus_percent())
	var rate := GARDEN_RATE * (1.0 + bonus / 100.0)
	for i in garden.size():
		if float(garden[i]) < cap:
			var want := minf(rate * delta, cap - float(garden[i]))
			garden[i] = float(garden[i]) + draw(want, "药圃灵植")


## 整片收割：九株蕴灵一并易主到玩家（返回缕数，游戏侧加进玩家灵气）
func garden_harvest() -> float:
	var total := 0.0
	for i in garden.size():
		total += float(garden[i])
		garden[i] = 0.0
	if total > 0.0:
		note_transfer("药圃灵植", "玩家", total)
	return total


## 改土升品阶：只改吸灵上限（下 1000 → 中 2000 → 上 3000），不添一缕灵气
func garden_set_grade(g: int) -> bool:
	var c := clampi(g, 0, 2)
	if c <= garden_grade:
		return false
	garden_grade = c
	return true


## 兽栏演化一息：灵兽自环境 draw 吸灵至品阶上限，同时把等量蕴灵转成灵肥（transfer，不是产出）
func pen_step(delta: float) -> void:
	for b in pen:
		var cap := _carrier_cap(int(b.get("grade", 0)))
		if float(b["qi"]) < cap:
			var want := minf(PEN_INTAKE * delta, cap - float(b["qi"]))
			b["qi"] = float(b["qi"]) + draw(want, "栏中灵兽")
		var fert := minf(PEN_FERT_RATE * delta, float(b["qi"]))
		if fert > 0.0:
			b["qi"] = float(b["qi"]) - fert
			pen_fert += fert
			note_transfer("栏中灵兽", "灵肥池", fert)


## 喂食：饲料仓 → 灵兽（载体易主，受品阶上限钳制；喂不进的留在饲料仓）
func pen_feed_all() -> float:
	var fed := 0.0
	for b in pen:
		if pen_feed <= 0.0:
			break
		var cap := _carrier_cap(int(b.get("grade", 0)))
		var room := cap - float(b["qi"])
		if room <= 0.0:
			continue
		var give := minf(pen_feed, room)
		pen_feed -= give
		b["qi"] = float(b["qi"]) + give
		fed += give
		note_transfer("灵兽饲料", "灵兽", give)
	return fed


## 灵肥改土：肥池 → 土壤沉淀（载体持有，仍是转移）；累计沉淀每跨过一档药圃升一品
func pen_apply_fertilizer() -> float:
	var give := pen_fert
	if give <= 0.0:
		return 0.0
	pen_fert = 0.0
	pen_applied += give
	note_transfer("灵肥池", "药圃改土", give)
	var new_grade := 0
	if pen_applied >= float(SOIL_GRADE_COST[2]):
		new_grade = 2
	elif pen_applied >= float(SOIL_GRADE_COST[1]):
		new_grade = 1
	if new_grade > garden_grade:
		garden_grade = new_grade
	return give


## 野钓一竿：冷却一程、15% 上钩、整尾易主（返回 qi 由玩家收取）；空竿不产一丝灵气
func wild_cast() -> Dictionary:
	if fish_cd > 0.0:
		return {"outcome": "cooldown", "cd": fish_cd}
	fish_cd = FISH_CD
	fish_casts += 1
	if rng.randf() * 100.0 > FISH_SUCCESS:
		return {"outcome": "empty"}
	var pick := -1
	var best := 1e18
	for i in wild_fish.size():
		var q := float(wild_fish[i]["qi"])
		if q > 0.0 and q < best:
			best = q
			pick = i
	if pick < 0:
		return {"outcome": "empty"}
	var grade := int(wild_fish[pick].get("grade", 0))
	var got := float(wild_fish[pick]["qi"])
	wild_fish.remove_at(pick)
	fish_caught += 1
	note_transfer("野鱼", "玩家", got)
	return {"outcome": "caught", "grade": grade, "qi": got}


## 炼丹/画符加工（守恒·技艺档位）：须已得配方知识、原料 ≥ 当前技艺档位最低投入；
## 成品 = min(档位成品上限, 原料)，余料 = 原料 − 成品，两者之和恰为原料——不 draw/deposit 一缕。
## 成品记录制作时的售价/档位；游戏侧从玩家灵气扣 input、把 residue 退回玩家；product 暂存 crafted（载体持有）。
func craft(recipe_idx: int, input_qi: float, skill_level := 0) -> Dictionary:
	if recipe_idx < 0 or recipe_idx >= RECIPE_NAMES.size():
		return {"ok": false, "reason": "recipe"}
	var lvl := clampi(skill_level, 0, 3)
	var min_in: float = float(RECIPE_SKILL_MIN_INPUT[recipe_idx][lvl])
	if input_qi < min_in:
		return {"ok": false, "reason": "input"}
	var product := minf(float(RECIPE_SKILL_OUTPUT[recipe_idx][lvl]), input_qi)
	var residue := input_qi - product
	var price: int = int(RECIPE_SKILL_PRICE[recipe_idx][lvl])
	crafted.append({"recipe": recipe_idx, "qi": product, "price": price, "tier": lvl})
	note_transfer("原料", str(RECIPE_NAMES[recipe_idx]), product)
	if residue > 0.0:
		note_transfer("原料", "边角余料", residue)
	return {"ok": true, "product": product, "residue": residue, "recipe": recipe_idx, "price": price, "tier": lvl}


## 售成品予坊市：坊市库存支付灵石（不足拒收——不凭空生石）；成品蕴灵全额入坊市粮仓。
## 按成品记录的制作档位价成交（旧档无 price 字段按 L0 基准价）。
## 返回 {ok, price, recipe}；price 枚灵石由游戏侧加进玩家 stone_count。
func sell_crafted() -> Dictionary:
	if crafted.is_empty():
		return {"ok": false, "reason": "empty"}
	var good: Dictionary = crafted[0]
	var r := int(good.get("recipe", 0))
	var price := int(good.get("price", RECIPE_PRICE[r]))
	if stones_market < price:
		return {"ok": false, "reason": "stones"}
	var product_qi := float(good["qi"])
	stones_market -= price
	granary_qi += product_qi
	crafted.remove_at(0)
	crafted_sold += 1
	note_transfer("坊市灵石库存", "玩家（售货）", float(price) * STONE_QI)
	note_transfer(str(RECIPE_NAMES[r]), "坊市粮仓", product_qi)
	return {"ok": true, "price": price, "recipe": r}


## 发现野矿脉：引出一头守护灵兽（蕴灵自环境 draw）；矿容 = 20 × 品阶倍数（20/40/60）
## force=true 跳过发现概率（自检用）；返回 {ok, grade, guardian_grade, guardian_qi}
func vein_discover(force := false) -> Dictionary:
	if not has_mine:
		return {"ok": false, "reason": "no_mine"}  # 市无矿：郡治无野矿脉可寻
	if not mine_vein.is_empty() or vein_search_cd > 0.0:
		return {"ok": false, "reason": "busy"}
	vein_search_cd = VEIN_SEARCH_CD
	if not force and rng.randf() > 0.6:
		return {"ok": false, "reason": "none"}
	var grade := _roll_grade()
	var ggrade := mini(2, grade + (1 if rng.randf() < 0.35 else 0))
	var want := _carrier_cap(ggrade)
	var got := draw(want, "守护兽")
	mine_vein = {
		"grade": grade,
		"cap": VEIN_BASE_CAP * (grade + 1),
		"stones": 0,
		"has_guardian": true,
		"guardian_grade": ggrade,
		"guardian_qi": got,
		"claimed": false,
		"condense_t": 0.0,
		"raid_t": VEIN_RAID_EVERY,
	}
	return {"ok": true, "grade": grade, "guardian_grade": ggrade, "guardian_qi": got}


## 斩守护兽：实力（灵气＋修为）须压过守护兽；胜则兽亡尸解归还环境并占据矿脉（守护兽不入胜者之体）
func vein_attack(p_power: float) -> Dictionary:
	if mine_vein.is_empty() or not bool(mine_vein.get("has_guardian", false)):
		return {"ok": false, "reason": "none"}
	var gq := float(mine_vein.get("guardian_qi", 0.0))
	if p_power <= gq:
		return {"ok": false, "reason": "weak", "guardian_qi": gq}
	if gq > 0.0:
		deposit(gq, "守护兽")
	mine_vein["guardian_qi"] = 0.0
	mine_vein["has_guardian"] = false
	mine_vein["claimed"] = true
	mine_vein["condense_t"] = 0.0
	mine_vein["raid_t"] = VEIN_RAID_EVERY
	guardian_slain += 1
	return {"ok": true, "grade": int(mine_vein.get("grade", 0))}


## 矿脉演化一息：占据后每 20 息自环境封一枚石入矿脉（受矿容/环境钳制，计入凝石数）；
## 矿主在场（player_power ≥ 0）时到点会有外来修士来抢——守得住继续，守不住失矿、余石归公矿。
func mine_vein_step(delta: float, player_power := -1.0) -> void:
	vein_search_cd = maxf(vein_search_cd - delta, 0.0)
	if mine_vein.is_empty():
		return
	if not bool(mine_vein.get("claimed", false)):
		return
	var cap := int(mine_vein.get("cap", 0))
	if int(mine_vein.get("stones", 0)) < cap:
		mine_vein["condense_t"] = float(mine_vein.get("condense_t", 0.0)) + delta
		var guard := 0
		while float(mine_vein["condense_t"]) >= VEIN_CONDENSE_EVERY and int(mine_vein["stones"]) < cap and guard < 8:
			guard += 1
			if env < STONE_QI:
				mine_vein["condense_t"] = 0.0
				break
			mine_vein["condense_t"] = float(mine_vein["condense_t"]) - VEIN_CONDENSE_EVERY
			var got := draw(STONE_QI, "矿脉")
			if got >= STONE_QI:
				mine_vein["stones"] = int(mine_vein["stones"]) + 1
				stones_minted += 1
			else:
				if got > 0.0:
					deposit(got, "矿脉")
				break
	if player_power >= 0.0:
		mine_vein["raid_t"] = float(mine_vein.get("raid_t", VEIN_RAID_EVERY)) - delta
		if float(mine_vein["raid_t"]) <= 0.0:
			vein_raid(player_power)


## 守业：外来修士/势力来抢矿——矿主实力压过则守住，否则失矿：
## 未采余石转入公矿（仍在本区账上，一枚不减），矿脉清空；矿主随身之物仍归本人（账不吞任何灵气）。
func vein_raid(p_power: float, rival := -1.0) -> Dictionary:
	if mine_vein.is_empty() or not bool(mine_vein.get("claimed", false)):
		return {"raid": false}
	var grade := int(mine_vein.get("grade", 0))
	var rival_power := rival if rival >= 0.0 else rng.randf_range(320.0, 900.0) * float(grade + 1)
	mine_vein["raid_t"] = VEIN_RAID_EVERY
	if p_power >= rival_power:
		raids_defended += 1
		return {"raid": true, "defended": true, "rival": rival_power}
	var kept := int(mine_vein.get("stones", 0))
	if kept > 0:
		mine_stock += kept
		note_transfer("矿脉", "公矿", float(kept) * STONE_QI)
	mine_vein = {}
	raids_lost += 1
	return {"raid": true, "defended": false, "rival": rival_power, "lost_stones": kept}


## 雇一名底层散修（入栏即列；只出劳力，不做高附加值工作）；lifespan<=0 时随机 240–480 息（20–40 岁）
## v14：job = 矿工（占矿采石）/ 灵农（照看药圃，按品阶提速药圃 8/12/16%）；旧档默认矿工
func worker_hire(grade: int, lifespan := -1.0, job := "矿工") -> Dictionary:
	if workers.size() >= WORKER_MAX:
		return {}
	var g := clampi(grade, 0, 2)
	var j := job if job in WORKER_JOBS else "矿工"
	_worker_name_cursor += 1
	var life := lifespan if lifespan > 0.0 else rng.randf_range(240.0, 480.0)
	var w := {
		"name": "散修·工%d" % _worker_name_cursor,
		"grade": g,
		"job": j,
		"layer": 0,
		"qi": 0.0,
		"invested": 0.0,
		"age": 0.0,
		"lifespan": life,
		"work_carry": 0.0,
		"wage_carry": 0.0,
	}
	workers.append(w)
	return w


## 底层雇工突破（自检/自然尝试共用）：止步炼气三/六/九层（下/中/上品），永不筑基；
## 成功炼入修为；失败四成溃散 deposit 归还环境。roll_override < 0 时随机。
func worker_try_breakthrough(idx: int, roll_override := -1.0) -> bool:
	if idx < 0 or idx >= workers.size():
		return false
	var w: Dictionary = workers[idx]
	var g := clampi(int(w.get("grade", 0)), 0, 2)
	if int(w["layer"]) >= int(WORKER_MAX_LAYER[g]):
		return false
	var need := 50.0 * float(int(w["layer"]) + 1)
	if float(w["qi"]) < need:
		return false
	var roll := roll_override if roll_override >= 0.0 else rng.randf()
	if roll < WORKER_BREAK_CHANCE:
		w["qi"] = float(w["qi"]) - need
		w["invested"] = float(w["invested"]) + need
		w["layer"] = int(w["layer"]) + 1
		return true
	var lost := minf(need * 0.4, float(w["qi"]))
	w["qi"] = float(w["qi"]) - lost
	if lost > 0.0:
		deposit(lost, str(w["name"]))
	return false


## 雇工被妖兽吃掉：随身灵气＋修为转入妖兽（受品阶上限），装不下的溢出 deposit 归还环境
func worker_eaten_by_beast(w_idx: int, b_idx: int) -> Dictionary:
	if w_idx < 0 or w_idx >= workers.size() or b_idx < 0 or b_idx >= beasts.size():
		return {}
	var w: Dictionary = workers[w_idx]
	var beast: Dictionary = beasts[b_idx]
	var total := float(w["qi"]) + float(w["invested"])
	var cap := _carrier_cap(int(beast.get("grade", 0)))
	var room := maxf(cap - float(beast["qi"]), 0.0)
	var absorbed := minf(total, room)
	if absorbed > 0.0:
		beast["qi"] = float(beast["qi"]) + absorbed
		note_transfer(str(w["name"]), "妖兽", absorbed)
	var overflow := total - absorbed
	if overflow > 0.0:
		deposit(overflow, str(w["name"]) + "（兽腹溢出）")
	workers.remove_at(w_idx)
	workers_eaten += 1
	return {"eaten": absorbed, "overflow": overflow, "name": str(w["name"])}


## 雇工干活一息（矿主所在区域由游戏侧每帧调用）：
##   • 工钱：玩家灵气 → 雇工（0.5/0.75/1 缕每息，随品阶；欠薪则不发）；
##   • 采矿：矿脉灵石载体 → 玩家库房（每息一石，矿主不亲自挥镐）；
##   • 长岁/坐化（全额 deposit 归环境）、自动突破（失败四成 deposit）、偶被妖兽吃掉。
## 返回 {wages, stones, log}：wages 由游戏侧从玩家灵气扣除；stones 由游戏侧加进灵石数。
func workers_step(delta: float, p_qi: float) -> Dictionary:
	var wages_paid := 0.0
	var stones_out := 0
	var logs: Array = []
	if delta <= 0.0:
		return {"wages": 0.0, "stones": 0, "log": ""}
	var claimed: bool = not mine_vein.is_empty() and bool(mine_vein.get("claimed", false))
	for i in range(workers.size() - 1, -1, -1):
		var w: Dictionary = workers[i]
		var g := clampi(int(w.get("grade", 0)), 0, 2)
		var field_worker: bool = str(w.get("job", "矿工")) == "灵农"
		# 工钱（矿工须有已占矿脉才开工；灵农雇工照看药圃即计工）
		if claimed or field_worker:
			var due := float(WORKER_WAGE[g]) * delta
			var budget := maxf(p_qi - wages_paid, 0.0)
			var pay := minf(due, budget)
			if pay > 0.0:
				wages_paid += pay
				w["qi"] = float(w["qi"]) + pay
				note_transfer("玩家", str(w["name"]), pay)
		# 采矿：矿脉灵石 → 玩家库房（仅矿工；灵农雇工只照料药圃，不采矿）
		if claimed and not field_worker:
			w["work_carry"] = float(w.get("work_carry", 0.0)) + delta
			var guard := 0
			while float(w["work_carry"]) >= 1.0 and claimed and int(mine_vein.get("stones", 0)) > 0 and guard < 16:
				guard += 1
				w["work_carry"] = float(w["work_carry"]) - 1.0
				mine_vein["stones"] = int(mine_vein["stones"]) - 1
				stones_out += 1
				vein_extracted += 1
				note_transfer("矿脉", str(w["name"]) + "→玩家库房", STONE_QI)
			if float(w["work_carry"]) > 4.0:
				w["work_carry"] = 4.0
		# 自动突破：攒够本层需求即试（成功炼入修为；失败四成 deposit 归环境）
		var need := 50.0 * float(int(w["layer"]) + 1)
		if int(w["layer"]) < int(WORKER_MAX_LAYER[g]) and float(w["qi"]) >= need:
			var ok_bt := worker_try_breakthrough(i)
			if ok_bt and rng.randf() < 0.3:
				logs.append("【雇工】%s 炼气精进，至第 %d 层。" % [str(w["name"]), int(w["layer"])])
		# 长岁与坐化
		w["age"] = float(w.get("age", 0.0)) + delta
		if float(w["age"]) >= float(w.get("lifespan", 1.0)):
			var ret := float(w["qi"]) + float(w["invested"])
			if ret > 0.0:
				deposit(ret, str(w["name"]))
			logs.append("【雇工】%s 寿尽坐化，随身 %s 灵气归还天地。" % [str(w["name"]), fmt(ret)])
			workers.remove_at(i)
			workers_dead += 1
	# 野外劳作的雇工偶遭妖兽袭杀（人少时被吃；兽腹装不下溢出归环境）
	if not workers.is_empty() and not beasts.is_empty() and rng.randf() < delta / 300.0:
		var b_idx := 0
		var strongest := -1.0
		for bi in beasts.size():
			if float(beasts[bi]["qi"]) > strongest:
				strongest = float(beasts[bi]["qi"])
				b_idx = bi
		var w_idx := rng.randi_range(0, workers.size() - 1)
		var eaten := worker_eaten_by_beast(w_idx, b_idx)
		if not eaten.is_empty():
			logs.append("【凶险】妖兽扑杀了 %s（入兽腹 %s，溢出归环境 %s）。" % [
				str(eaten["name"]), fmt(float(eaten["eaten"])), fmt(float(eaten["overflow"])),
			])
	return {"wages": wages_paid, "stones": stones_out, "log": " ".join(logs)}


## 妖兽「数人」：本区修士人数（村民＋在场玩家）达 3 或总实力压过最强妖兽 → 安全退避；
## 否则最强妖兽袭最弱村民——兽胜吃人（灵气修为转入兽腹，装不下溢出归环境），人胜兽亡（尸解归环境）。
## 账：安全本身不产不耗一缕灵气，只改变妖兽行为与死亡归属。
func _settlement_check(player_power: float, log_cb: Callable) -> void:
	if beasts.is_empty():
		settlement_safe = true
		return
	var alpha_idx := 0
	var strongest := -1.0
	for i in beasts.size():
		var q := float(beasts[i]["qi"])
		if q > strongest:
			strongest = q
			alpha_idx = i
	var member_count := npcs.size() + (1 if player_power >= 0.0 else 0)
	var group_power := maxf(player_power, 0.0)
	for n in npcs:
		group_power += float(n["qi"]) + float(n["invested"])
	settlement_safe = member_count >= 3 or group_power >= strongest
	if settlement_safe or npcs.is_empty():
		return
	var weak_idx := 0
	var weak_power := 1e18
	for i in npcs.size():
		var p := float(npcs[i]["qi"]) + float(npcs[i]["invested"])
		if p < weak_power:
			weak_power = p
			weak_idx = i
	var beast: Dictionary = beasts[alpha_idx]
	beast_attacks += 1
	if float(beast["qi"]) > weak_power:
		var victim: Dictionary = npcs[weak_idx]
		var total := float(victim["qi"]) + float(victim["invested"])
		var cap := _carrier_cap(int(beast.get("grade", 0)))
		var room := maxf(cap - float(beast["qi"]), 0.0)
		var absorbed := minf(total, room)
		beast["qi"] = float(beast["qi"]) + absorbed
		if absorbed > 0.0:
			note_transfer(str(victim["name"]), "妖兽", absorbed)
		if total - absorbed > 0.0:
			deposit(total - absorbed, str(victim["name"]) + "（兽腹溢出）")
		npcs.remove_at(weak_idx)
		npcs_eaten += 1
		deaths += 1
		_log_cb(log_cb, "【凶险】%s 落单，被妖兽扑杀吞食（%s 灵气入兽腹，溢出归环境）——聚落人少，妖兽便敢来犯。" % [
			str(victim["name"]), fmt(absorbed),
		])
	else:
		var returned := float(beast["qi"])
		if returned > 0.0:
			deposit(returned, "妖兽")
		beasts.remove_at(alpha_idx)
		beasts_slain_by_village += 1
		_log_cb(log_cb, "【妖兽】村民合力斩杀一头入村妖兽——妖兽尸解，%s 灵气归还天地。" % fmt(returned))
	settlement_cd = 90.0


## 受庇护判定（v15 人口税税基）：无妖兽之林天然安全；否则村民（＋在场玩家）人数过线
## 或合力（灵气＋修为）压过最强妖兽即兽不敢犯——与 _settlement_check 同一把尺。
func is_sheltered(player_power: float = -1.0) -> bool:
	if beasts.is_empty():
		return true
	var strongest := 0.0
	for b in beasts:
		strongest = maxf(strongest, float(b.get("qi", 0.0)))
	var member_count: int = npcs.size() + (1 if player_power >= 0.0 else 0)
	if member_count >= POLL_TAX_PROTECT_COUNT:
		return true
	var group_power := maxf(player_power, 0.0)
	for n in npcs:
		group_power += float(n.get("qi", 0.0)) + float(n.get("invested", 0.0))
	return group_power >= strongest


## 人口税（v15 · 实验室 PollTaxRules 同源镜像）：
## 村社因众人聚拢挡住妖兽，受庇护（is_sheltered）的在册居民按人头缴税——取自随身灵气，
## 不动已炼修为；不足按实有缴、零缕不缴。每 POLL_TAX_EVERY 息一期，每头至多 POLL_TAX_PER_HEAD 缕：
## 税银逐级上行入上级坐镇者（_lord()，封顶最强修士）腰包；无人坐镇则无人来收，税断。
## 账：下级记跨区出项、上级记入项，两笔同额；逐人记流水「人口税」——只是一笔转移，不添一缕灵气。
func poll_tax_step(delta: float, player_power: float = -1.0, log_cb: Callable = Callable()) -> void:
	if parent == null or delta <= 0.0:
		return
	_poll_tax_timer -= delta
	if _poll_tax_timer > 0.0:
		return
	_poll_tax_timer = POLL_TAX_EVERY
	if not is_sheltered(player_power):
		return
	var lord: Dictionary = parent._lord()
	if lord.is_empty():
		return  # 权力真空：上级无人坐镇，无人来收，税断
	var total := 0.0
	var payers := 0
	for n in npcs:
		var take := minf(POLL_TAX_PER_HEAD, maxf(float(n.get("qi", 0.0)), 0.0))
		if take <= 0.0:
			continue
		n["qi"] = float(n["qi"]) - take
		total += take
		payers += 1
		_record("人口税", str(n["name"]), "→" + parent.area_name, take)
	if total <= 0.0:
		return
	lord["qi"] = float(lord["qi"]) + total
	xfer_out += total
	poll_tax_paid += total
	poll_tax_payers += payers
	poll_tax_levies += 1
	parent.xfer_in += total
	parent.poll_tax_received += total
	parent._record("人口税", "←" + area_name, str(lord["name"]), total)
	_log_cb(log_cb, "【人口税】%s %d 名受庇护的修士按人头缴税，共灵气 %s，上行入%s坐镇者 %s 囊中。" % [
		area_name, payers, fmt(total), parent.area_name, str(lord["name"]),
	])


# ================== 世界演化 ==================

func step(delta: float, log_cb: Callable = Callable(), player_stones := 0, player_power := -1.0, farm_level := 0) -> void:
	settlement_cd = maxf(settlement_cd - delta, 0.0)
	vein_step(delta)
	mine_vein_step(delta, player_power)
	wild_step(delta)
	garden_step(delta, farm_level)
	pen_step(delta)
	fish_step(delta)
	if not depleted and reserve <= 0.0:
		depleted = true
		_log_cb(log_cb, "【天地异象】灵脉枯竭！此界自今再无一分新生灵气，此后唯零和相争——末法之始。")
	# 灵石矿脉：矿内有空位、流通未满、环境灵气足够凝一枚时凝入新石（产出端；市无矿）
	_mine_timer -= delta
	if _mine_timer <= 0.0:
		# 矿工群体缩短凝结节拍（只提速；仍受环境余额、矿容与流通软线钳制）
		var miner_pace := 1.0 - float(labor_bonus_percent("矿工")) / 100.0
		_mine_timer = MINE_INTERVAL * miner_pace * rng.randf_range(0.5, 1.5)
		var circulating := float(stones_market + player_stones)
		if has_mine and mine_stock < MINE_CAP and circulating < STONE_TARGET and env >= STONE_QI:
			var got := draw(STONE_QI, "灵石矿")
			if got >= STONE_QI:
				mine_stock += 1
				stones_minted += 1
	# NPC 矿工/坊市商队来矿上采运灵石入市（v13：修士不亲自挥镐；坊市未开张则无市可运，矿里存着）
	_haul_timer -= delta
	if _haul_timer <= 0.0:
		_haul_timer = MARKET_HAUL_EVERY * rng.randf_range(0.7, 1.3)
		if market_open and mine_stock > 0 and stones_market < MARKET_STOCK_SOFT:
			mine_stock -= 1
			stones_market += 1
			note_transfer("灵石矿", "坊市", STONE_QI)
	# 灵滋生发与生长（灵气先入草木，方有采集之道）——三品：各自按品阶上限长
	_plant_timer -= delta
	if _plant_timer <= 0.0:
		_plant_timer = PLANT_SPAWN_EVERY * rng.randf_range(0.6, 1.4)
		if plants.size() < plant_max:
			plants.append({"qi": 0.0, "age": 0.0, "grade": _roll_grade()})
	var wild_mult := intake_mult()
	# 灵农职业村民照料村郊灵田：只提速吸灵，仍受品阶上限与环境余额钳制
	var plant_mult := wild_mult * (1.0 + float(labor_bonus_percent("灵农")) / 100.0)
	for p in plants:
		var pcap := _carrier_cap(int(p.get("grade", 0)))
		if float(p["qi"]) < pcap:
			p["qi"] = float(p["qi"]) + draw(PLANT_RATE * plant_mult * delta, "灵植")
			p["age"] = float(p["age"]) + delta / YEAR_SECONDS
	# 妖兽出没（妖兽栖于乡野——市镇无林，唯村有妖兽林）——三品：各自按品阶上限长
	_beast_timer -= delta
	if _beast_timer <= 0.0:
		_beast_timer = BEAST_SPAWN_EVERY * rng.randf_range(0.5, 1.5)
		if beasts.size() < beast_max:
			beasts.append({"qi": 0.0, "age": 0.0, "grade": _roll_grade()})
			_log_cb(log_cb, "一头妖兽闯入此地，吞吐灵气而壮大。")
	for b in beasts:
		var bcap := _carrier_cap(int(b.get("grade", 0)))
		if float(b["qi"]) < bcap:
			b["qi"] = float(b["qi"]) + draw(BEAST_RATE * wild_mult * delta, "妖兽")
			b["age"] = float(b["age"]) + delta / YEAR_SECONDS
	var i := 0
	while i < npcs.size():
		var n: Dictionary = npcs[i]
		var need := need_of(n)
		if not bool(n.get("capped", false)) and float(n["qi"]) < need:
			# 采集驱动：村民不直接引天地灵气，采灵植炼化入体
			_npc_harvest(n, log_cb)
		n["bt_timer"] = float(n["bt_timer"]) - delta
		if n["bt_timer"] <= 0.0:
			n["bt_timer"] = rng.randf_range(12.0, 24.0)
			if not bool(n.get("capped", false)) and float(n["qi"]) >= need:
				_npc_breakthrough(n, log_cb)
		n["age"] = float(n["age"]) + delta / YEAR_SECONDS
		if float(n["age"]) >= float(n["lifespan"]):
			_npc_die(n, log_cb)
			continue  # 数组缩短，i 不前进
		# 修士上行（从属）：修为到了本地养不起的境界——村养不起筑基、镇养不起金丹，人就该走了
		# （市无上级：金丹即全郡之巅，金丹修士留在云都）盘桓数年后束装启程，修为随身
		# 唯坐镇者不走：他收着下级的保护钱、占着地盘，走了租给谁收？（镇上唯一的金丹是老爷，多出来的金丹才上行）
		if int(n["realm"]) >= cap_realm and parent != null and not (child != null and n == _lord()):
			if float(n.get("leave", -1.0)) < 0.0:
				n["leave"] = EMIGRATE_AFTER * rng.randf_range(0.7, 1.3)
			n["leave"] = float(n["leave"]) - delta
			if float(n["leave"]) <= 0.0 and _emigrate(n, log_cb):
				continue  # 数组缩短，i 不前进
		i += 1
	# 凡人觉醒（生态保底：村中修士稀少时，新血必然入道——凡人村总有孩子生出灵根）
	_spawn_timer -= delta
	if _spawn_timer <= 0.0:
		_spawn_timer = SPAWN_INTERVAL
		if npcs.size() < pop_max and (npcs.size() < POP_FLOOR or rng.randf() < SPAWN_CHANCE):
			# 幸存者聚拢成村：低于安全阈值（POP_FLOOR）时一次聚足三人——人聚过线，妖兽退避
			var batch := 1
			if npcs.size() < POP_FLOOR:
				batch = POP_FLOOR - npcs.size()
			for k in batch:
				if npcs.size() >= pop_max:
					break
				var fresh := _make_npc()
				npcs.append(fresh)
				spawns += 1
				_log_cb(log_cb, _persona_line(fresh, "join"))
	# 人散兽回后，幸存者很快重新聚拢：村落成形过、人口又跌破安全线时，觉醒聚拢提前到来
	if spawns > 0 and npcs.size() < POP_FLOOR and _spawn_timer > 2.0:
		_spawn_timer = 2.0
	# 妖兽「数人」（v13）：落单/人少被袭，人聚过线或实力压过妖兽则退避（村落自然成形）
	# 妖兽饱食后有 90 息消化期（settlement_cd）：不在数息内把落单幸存者连吃至绝户，给人聚拢成村的窗口
	if settlement_cd <= 0.0:
		_settlement_check(player_power, log_cb)
	# 人口税（v15）：受庇护居民按人头缴税，逐级上行入上级坐镇者腰包
	poll_tax_step(delta, player_power, log_cb)
	# 坊市开张（演化节点）：修士渐多、互通有无——集市是修士攒出来的，不是天地设的
	if not market_open and npcs.size() >= MARKET_OPEN_NPC:
		market_open = true
		_log_cb(log_cb, "【坊市】村中修士渐多，互通有无——老槐树下支起了摊子，坊市开张了。架上货是从零攒的，商队自会往矿上运石。")
	# 贡赋解运（从属：保护钱按趟报数——账上逐笔已分，此间只按趟补流水与日志；收租的是坐镇修士本人）
	if parent != null and _tithe_acc >= 1.0:
		_tribute_timer -= delta
		if _tribute_timer <= 0.0:
			_tribute_timer = CARAVAN_EVERY * rng.randf_range(0.7, 1.3)
			var lord := parent._lord()
			var who: String = ("，" + str(lord["name"]) + "坐镇收讫") if not lord.is_empty() else "（镇上无人坐镇，暂无人收）"
			_record("贡赋", "坊市", "→" + parent.area_name, _tithe_acc)
			parent._record("贡赋", "←" + area_name, "坐镇修士", _tithe_acc)
			_log_cb(log_cb, "【贡赋】%s奉银 %s 灵气往%s%s——地盘上的规矩，十税其一。" % [
				area_name, fmt(_tithe_acc), parent.area_name, who,
			])
			_tithe_acc = 0.0
	# 坊市商队下乡收货（从属：镇的货源自村，市的货源自镇——原料上行，坊市是集散中枢）
	if child != null and market_open:
		_caravan_timer -= delta
		if _caravan_timer <= 0.0:
			_caravan_timer = CARAVAN_EVERY * rng.randf_range(0.7, 1.3)
			_trade_child(log_cb)


func need_of(n: Dictionary) -> float:
	return float(realms[n["realm"]]["base"]) * pow(LAYER_GROWTH, int(n["stage"]))


func _npc_breakthrough(n: Dictionary, log_cb: Callable) -> void:
	var need := need_of(n)
	if rng.randf() < float(realms[n["realm"]]["chance"]) * NPC_BREAK_CHANCE:
		# 灵气炼入修为（仍属此修士，坐化时归还天地）
		n["qi"] = float(n["qi"]) - need
		n["invested"] = float(n["invested"]) + need
		npc_breaks += 1
		n["stage"] = int(n["stage"]) + 1
		if int(n["stage"]) >= realms[n["realm"]]["stages"].size():
			if int(n["realm"]) >= cap_realm:
				n["stage"] = realms[n["realm"]]["stages"].size() - 1
				n["capped"] = true
				_log_cb(log_cb, _persona_line(n, "cap"))
			else:
				n["realm"] = int(n["realm"]) + 1
				n["stage"] = 0
				# 境界延寿：大境界一成，命数随之而宽（补 REALM「bonus_life」——不然金丹在算术上终生不可达，从属链必断）
				n["lifespan"] = maxf(float(n["lifespan"]), 60.0 + float(realms[int(n["realm"])]["bonus_life"]))
				_log_cb(log_cb, "%s（%s）" % [
					_persona_line(n, "realmup"), realms[n["realm"]]["name"],
				])
		elif rng.randf() < 0.3:
			_log_cb(log_cb, "%s（%s · %s）" % [
				_persona_line(n, "advance"), realms[n["realm"]]["name"], realms[n["realm"]]["stages"][n["stage"]],
			])
	else:
		# 失败：四成灵气溃散，归还天地
		var lost: float = minf(need * 0.4, float(n["qi"]))
		n["qi"] = float(n["qi"]) - lost
		deposit(lost)


func _npc_die(n: Dictionary, log_cb: Callable) -> void:
	var returned := float(n["qi"]) + float(n["invested"])
	deposit(returned)
	deaths += 1
	npcs.erase(n)
	_log_cb(log_cb, "%s（%d 岁，修为 %s 归还天地）" % [
		_persona_line(n, "die"), roundi(float(n["age"])), fmt(returned),
	])


## 封顶修士迁往上级（从属：人才上行，修为随身——村是全郡的人才源头）
## 两区各记一笔：本区「徙出」，上级「徙入」；区账加跨区项，全图恒等式不动分毫
func _emigrate(n: Dictionary, log_cb: Callable) -> bool:
	if parent == null or parent.npcs.size() >= parent.pop_max:
		n["leave"] = EMIGRATE_RETRY  # 上级人满：再候几年（老家窝着老修士）
		return false
	npcs.erase(n)
	var carried := float(n["qi"]) + float(n["invested"])
	xfer_out += carried
	emigrated += 1
	n["capped"] = false  # 上级天地更宽：峰在故地，路在前方
	n.erase("leave")     # 下一级（镇养不起金丹时）再重新盘桓
	n["bt_timer"] = rng.randf_range(12.0, 24.0)
	parent.npcs.append(n)
	parent.xfer_in += carried
	parent.immigrants += 1
	_record("徙出", str(n["name"]), "→" + parent.area_name, carried)
	parent._record("徙入", "←" + area_name, str(n["name"]), carried)
	_log_cb(log_cb, "【徙出】%s已修至%s——此地的天地已养不起这身修为。束装启程往%s去，一身修为（%s 灵气）随身而行。" % [
		str(n["name"]), str(realms[n["realm"]]["name"]), parent.area_name, fmt(carried),
	])
	return true


## 坊市商队下乡收货（从属：原料上行——只割熟药、只收余粮，给乡下留活路）
## 灵气第一次以货之名跨区走账：药的灵气入上级粮仓，灵石入上级坊市
func _trade_child(log_cb: Callable) -> void:
	# 收药：割下级田间成熟灵植（上限 CARAVAN_PLANT_QI，只动熟株）
	var got_qi: float = child.sell_mature_plants(CARAVAN_PLANT_QI)
	if got_qi > 0.0:
		child.xfer_out += got_qi
		xfer_in += got_qi
		granary_qi += got_qi
		child._record("商运", "灵植", "%s商队" % area_name, got_qi)
		_record("商运", "%s灵材" % child.area_name, "坊市粮仓", got_qi)
		_log_cb(log_cb, "【商运】%s商队自%s贩回灵药（%s 灵气），入坊市粮仓。" % [
			area_name, child.area_name, fmt(got_qi),
		])
	# 收石：下级坊市库存高于留底才收（给乡下留流通）
	if child.market_open and child.stones_market > CARAVAN_STONE_FLOOR:
		var take: int = mini(CARAVAN_STONES, child.stones_market - CARAVAN_STONE_FLOOR)
		if take > 0:
			child.stones_market -= take
			child.stones_out += take
			child.xfer_out += float(take) * STONE_QI
			stones_market += take
			stones_in += take
			xfer_in += float(take) * STONE_QI
			child._record("商运", "坊市", "%s商队" % area_name, float(take) * STONE_QI)
			_record("商运", "%s坊市" % child.area_name, "坊市", float(take) * STONE_QI)
			_log_cb(log_cb, "【商运】%s商队自%s贩回灵石 %d 枚，入库坊市。" % [
				area_name, child.area_name, take,
			])


## 商队收购（跨区原料上行）：割田间成熟灵植至多 max_qi，只动熟株（田里留青，植株存续）
## 留青规矩：残株至少留 PLANT_MATURE——乡下卖药不卖根，株在田里接着长
func sell_mature_plants(max_qi: float) -> float:
	var got := 0.0
	for i in range(plants.size() - 1, -1, -1):
		if got >= max_qi:
			break
		var avail := float(plants[i]["qi"])
		var take := minf(max_qi - got, avail - PLANT_MATURE)
		if take < 1.0:
			continue
		plants[i]["qi"] = avail - take
		got += take
		if float(plants[i]["qi"]) < 1.0:
			plants.remove_at(i)
	if got > 0.0:
		note_transfer("灵植", "商队", got)
	return got


func _make_npc() -> Dictionary:
	var pid := _name_cursor % PERSONAS.size()
	var npc_name: String = PERSONAS[pid]["name"]
	_name_cursor += 1
	return {
		"name": npc_name,
		"persona": pid,
		"profession": PROFESSIONS[pid % PROFESSIONS.size()],
		"realm": 0,
		"stage": rng.randi_range(0, 3),
		"qi": 0.0,
		"invested": 0.0,
		"age": float(rng.randi_range(18, 40)),
		"lifespan": float(rng.randi_range(60, 82)),
		"root": [1.0, 1.2, 1.5][rng.randi_range(0, 2)],
		"bt_timer": rng.randf_range(10.0, 30.0),
		"capped": false,
	}


func _log_cb(cb: Callable, text: String) -> void:
	if cb.is_valid():
		cb.call(text)


## 乡土点将（山外之地修仙早成气候）：老修士开局即坐镇——高阶修士涌向市，市中尤盛
## 修为如实入账：走过的每一层按 need_of 计价、自环境划转（黑账当场被恒等式抓住）；
## 寿元随境界而宽、年纪随境界而长——都是从岁月里熬出来的人
func seed_elder(realm: int, stage: int) -> void:
	var n := _make_npc()
	n["realm"] = realm
	n["stage"] = stage
	var invest := 0.0
	for r in realm:
		for st in int(realms[r]["stages"].size()):
			invest += float(realms[r]["base"]) * pow(LAYER_GROWTH, st)
	invest += float(realms[realm]["base"]) * pow(LAYER_GROWTH, stage)
	n["invested"] = draw(invest, "修为·" + str(n["name"]))
	n["root"] = [1.2, 1.5, 1.5, 2.2][rng.randi_range(0, 3)]
	n["lifespan"] = float(rng.randi_range(60, 82)) + float(realms[realm]["bonus_life"])
	n["age"] = float(rng.randi_range(int(n["lifespan"]) - 30, int(n["lifespan"]) - 8))
	n["capped"] = realm >= cap_realm
	npcs.append(n)


## 取该村民的人设台词（{n} 占位符替换为姓名；无人设返回空串）
func _persona_line(n: Dictionary, key: String) -> String:
	var pid := int(n.get("persona", -1))
	if pid < 0 or pid >= PERSONAS.size():
		pid = _persona_by_name(str(n.get("name", "")))
	var tmpl: String = str(PERSONAS[pid].get(key, ""))
	if tmpl.is_empty():
		return ""
	return tmpl.format({"n": str(n["name"])})


## 按名字找村民人设索引（存档还原用），找不到给 0
func _persona_by_name(npc_name: String) -> int:
	for i in PERSONAS.size():
		if str(PERSONAS[i]["name"]) == npc_name:
			return i
	return 0


func fmt(x: float) -> String:
	if x < 10000.0:
		return str(roundi(x))
	if x < 100000000.0:
		var v := x / 10000.0
		return ("%.2f万" % v) if v < 10.0 else ("%.1f万" % v)
	return "%.2f亿" % (x / 100000000.0)


# ================== 存档 ==================

func to_dict() -> Dictionary:
	var arr: Array = []
	for n in npcs:
		arr.append(n.duplicate())
	var p_arr: Array = []
	for p in plants:
		p_arr.append(p.duplicate())
	var b_arr: Array = []
	for b in beasts:
		b_arr.append(b.duplicate())
	return {
		"env": env, "e_max": e_max, "vein": vein,
		"initial": initial, "produced": produced,
		"reserve": reserve, "depleted": depleted,
		"stones": stones_market, "granary": granary_qi, "mine": mine_stock,
		"minted": stones_minted, "burned": stones_burned,
		"market_open": market_open,
		"spawn": _spawn_timer, "cursor": _name_cursor,
		"npcs": arr, "plants": p_arr, "beasts": b_arr,
		"xfer_out": xfer_out, "xfer_in": xfer_in,
		"stones_out": stones_out, "stones_in": stones_in,
		"emigrated": emigrated, "immigrants": immigrants,
		"tithed": tithed, "tithed_in": tithed_in,
		"poll_tax_paid": poll_tax_paid, "poll_tax_received": poll_tax_received,
		"poll_tax_payers": poll_tax_payers, "poll_tax_levies": poll_tax_levies,
		"poll_tax_timer": _poll_tax_timer,
		"caravan": _caravan_timer,
		"paddy": paddy.duplicate(),
		# v13 山野与产业（旧档无此字段 → from_dict 以零蕴灵空载体重建，不凭空添一缕）
		"settlement_cd": settlement_cd,
		"wild_herbs": wild_herbs.duplicate(true), "wild_beasts": wild_beasts.duplicate(true),
		"wild_fish": wild_fish.duplicate(true), "wild_cd": wild_cd, "wild_respawn": _wild_respawn,
		"fish_cd": fish_cd, "fish_respawn": _fish_respawn,
		"garden": garden.duplicate(), "garden_grade": garden_grade,
		"pen": pen.duplicate(true), "pen_fert": pen_fert, "pen_feed": pen_feed, "pen_applied": pen_applied,
		"crafted": crafted.duplicate(true), "mine_vein": mine_vein.duplicate(true),
		"workers": workers.duplicate(true), "vein_search_cd": vein_search_cd,
		"worker_cursor": _worker_name_cursor,
		"v13_stats": [wild_expeditions, wild_deaths, wild_herbs_gathered, wild_beasts_hunted,
			fish_casts, fish_caught, workers_dead, workers_eaten, vein_extracted, guardian_slain,
			raids_defended, raids_lost, crafted_sold, beast_attacks, npcs_eaten, beasts_slain_by_village],
	}


func from_dict(d: Dictionary) -> void:
	env = float(d.get("env", 90000.0))
	e_max = float(d.get("e_max", 100000.0))
	if e_max <= 0.0:
		e_max = 100000.0
	vein = float(d.get("vein", 50.0))
	initial = float(d.get("initial", env))
	produced = float(d.get("produced", 0.0))
	# v2.1 旧档曾把飞升记为「离界销毁」：按新规则那笔灵气其实留在此界，迁移补回环境
	env += maxf(float(d.get("left", 0.0)), 0.0)
	# 旧档迁移：AMM 池的灵气转成粮仓，库存灵石按池价折算；无池旧档按遗留开业量折算
	# （旧档世界坊市默认已开张——彼时文明早已发展起来）
	market_open = bool(d.get("market_open", true))
	if d.has("stones"):
		stones_market = maxi(int(d.get("stones", MARKET_LEGACY_INIT)), 0)
		granary_qi = maxf(float(d.get("granary", 0.0)), 0.0)
		mine_stock = clampi(int(d.get("mine", 0)), 0, MINE_CAP)
		stones_minted = maxi(int(d.get("minted", stones_market)), stones_market)
		stones_burned = maxi(int(d.get("burned", 0)), 0)
	else:
		var pool_left := maxf(float(d.get("pool", 0.0)), 0.0)
		granary_qi = pool_left
		stones_market = MARKET_LEGACY_INIT
		stones_minted = MARKET_LEGACY_INIT
		stones_burned = 0
		var mint_qi: float = minf(float(MARKET_LEGACY_INIT) * STONE_QI, env * 0.5)
		stones_market = int(mint_qi / STONE_QI)
		stones_minted = stones_market
		env -= float(stones_market) * STONE_QI
		# 池里原有的灵气如数归入粮仓（账目闭合），池价的灵石面值不再成立
	_mine_timer = 10.0
	_spawn_timer = float(d.get("spawn", 100.0))
	_name_cursor = int(d.get("cursor", 0))
	# v9 从属账：跨区流量（旧档无此字段，默认 0——旧世界的从属链自加载之日起开张）
	xfer_out = maxf(float(d.get("xfer_out", 0.0)), 0.0)
	xfer_in = maxf(float(d.get("xfer_in", 0.0)), 0.0)
	stones_out = maxi(int(d.get("stones_out", 0)), 0)
	stones_in = maxi(int(d.get("stones_in", 0)), 0)
	emigrated = maxi(int(d.get("emigrated", 0)), 0)
	immigrants = maxi(int(d.get("immigrants", 0)), 0)
	tithed = maxf(float(d.get("tithed", 0.0)), 0.0)
	tithed_in = maxf(float(d.get("tithed_in", 0.0)), 0.0)
	# v15 人口税（旧档无字段按零起算、纳期从满期计——旧世界自加载之日起开征）
	poll_tax_paid = maxf(float(d.get("poll_tax_paid", 0.0)), 0.0)
	poll_tax_received = maxf(float(d.get("poll_tax_received", 0.0)), 0.0)
	poll_tax_payers = maxi(int(d.get("poll_tax_payers", 0)), 0)
	poll_tax_levies = maxi(int(d.get("poll_tax_levies", 0)), 0)
	_poll_tax_timer = maxf(float(d.get("poll_tax_timer", POLL_TAX_EVERY)), 0.0)
	_caravan_timer = maxf(float(d.get("caravan", 30.0)), 0.0)
	# v10 河对岸坑田（旧档无此字段 = 荒地未开垦）
	paddy = d.get("paddy", {}) if typeof(d.get("paddy", {})) == TYPE_DICTIONARY else {}
	if not paddy.is_empty():
		# 旧档迁移：粮仓原为单一 store → 归入灵稻仓（宝鱼仓为零）；宝鱼条数补默认（带鱼之田 1 尾）
		if not paddy.has("store_rice"):
			paddy["store_rice"] = float(paddy.get("store", 0.0))
		if not paddy.has("store_fish"):
			paddy["store_fish"] = 0.0
		paddy.erase("store")
		if not paddy.has("fish_n"):
			paddy["fish_n"] = 1 if bool(paddy.get("fish", false)) else 0
	# 旧档无蕴藏字段：按默认蕴藏扣除已涌部分补齐
	reserve = maxf(float(d.get("reserve", maxf(DEFAULT_RESERVE - produced, 0.0))), 0.0)
	depleted = bool(d.get("depleted", false)) or reserve <= 0.0
	total = initial + produced + reserve
	npcs.clear()
	plants.clear()
	beasts.clear()
	for p in d.get("plants", []):
		if typeof(p) == TYPE_DICTIONARY:
			plants.append({
				"qi": maxf(float(p.get("qi", 0.0)), 0.0),
				"age": maxf(float(p.get("age", 0.0)), 0.0),
				"grade": clampi(int(p.get("grade", 0)), 0, 2),
			})
	for b in d.get("beasts", []):
		if typeof(b) == TYPE_DICTIONARY:
			beasts.append({
				"qi": maxf(float(b.get("qi", 0.0)), 0.0),
				"age": maxf(float(b.get("age", 0.0)), 0.0),
				"grade": clampi(int(b.get("grade", 0)), 0, 2),
			})
	for n in d.get("npcs", []):
		if typeof(n) != TYPE_DICTIONARY:
			continue
		var npc_name := str(n.get("name", "无名修士"))
		var pid := int(n.get("persona", -1))
		if pid < 0 or pid >= PERSONAS.size():
			pid = _persona_by_name(npc_name)
		# v14 职业（旧档无字段按人设补授；非法值回退）
		var npc_prof := str(n.get("profession", PROFESSIONS[pid % PROFESSIONS.size()]))
		if not (npc_prof in PROFESSIONS):
			npc_prof = PROFESSIONS[pid % PROFESSIONS.size()]
		npcs.append({
			"name": npc_name,
			"persona": pid,
			"profession": npc_prof,
			"realm": clampi(int(n.get("realm", 0)), 0, realms.size() - 1),
			"stage": int(n.get("stage", 0)),
			"qi": maxf(float(n.get("qi", 0.0)), 0.0),
			"invested": maxf(float(n.get("invested", 0.0)), 0.0),
			"age": float(n.get("age", 20.0)),
			"lifespan": float(n.get("lifespan", 80.0)),
			"root": float(n.get("root", 1.0)),
			"bt_timer": float(n.get("bt_timer", 15.0)),
			"capped": bool(n.get("capped", false)),
			"leave": float(n.get("leave", -1.0)),
		})
	_restore_industry(d)


## v13 山野与产业还原（旧档无字段 → 零蕴灵空载体重建；不凭空添一缕灵气，恒等式不破）
func _restore_industry(d: Dictionary) -> void:
	wild_cd = maxf(float(d.get("wild_cd", 0.0)), 0.0)
	_wild_respawn = maxf(float(d.get("wild_respawn", WILD_RESPAWN_EVERY)), 0.0)
	fish_cd = maxf(float(d.get("fish_cd", 0.0)), 0.0)
	_fish_respawn = maxf(float(d.get("fish_respawn", FISH_RESPAWN)), 0.0)
	vein_search_cd = maxf(float(d.get("vein_search_cd", 0.0)), 0.0)
	settlement_cd = maxf(float(d.get("settlement_cd", 0.0)), 0.0)
	_worker_name_cursor = maxi(int(d.get("worker_cursor", 0)), 0)
	# 山野载体：存档有则如实还原；旧档无则开全新零蕴灵槽
	if typeof(d.get("wild_herbs", null)) == TYPE_ARRAY and not d["wild_herbs"].is_empty():
		wild_herbs.clear()
		for x in d["wild_herbs"]:
			if typeof(x) == TYPE_DICTIONARY:
				wild_herbs.append({
					"grade": clampi(int(x.get("grade", 0)), 0, 2),
					"qi": maxf(float(x.get("qi", 0.0)), 0.0),
				})
	else:
		wild_herbs.clear()
		for i in WILD_HERB_SLOTS:
			wild_herbs.append({"grade": _roll_grade(), "qi": 0.0})
	if typeof(d.get("wild_beasts", null)) == TYPE_ARRAY and not d["wild_beasts"].is_empty():
		wild_beasts.clear()
		for x in d["wild_beasts"]:
			if typeof(x) == TYPE_DICTIONARY:
				wild_beasts.append({
					"grade": clampi(int(x.get("grade", 0)), 0, 2),
					"qi": maxf(float(x.get("qi", 0.0)), 0.0),
				})
	else:
		wild_beasts.clear()
		for i in WILD_BEAST_SLOTS:
			wild_beasts.append({"grade": _roll_grade(), "qi": 0.0})
	if typeof(d.get("wild_fish", null)) == TYPE_ARRAY and not d["wild_fish"].is_empty():
		wild_fish.clear()
		for x in d["wild_fish"]:
			if typeof(x) == TYPE_DICTIONARY:
				wild_fish.append({
					"grade": clampi(int(x.get("grade", 0)), 0, 2),
					"qi": maxf(float(x.get("qi", 0.0)), 0.0),
				})
	else:
		wild_fish.clear()
		for i in FISH_SLOTS:
			wild_fish.append({"grade": _roll_fish_grade(), "qi": 0.0})
	# 药圃
	garden.clear()
	if typeof(d.get("garden", null)) == TYPE_ARRAY and not d["garden"].is_empty():
		for x in d["garden"]:
			garden.append(maxf(float(x), 0.0))
	else:
		for i in GARDEN_PLOTS:
			garden.append(0.0)
	if garden.size() != GARDEN_PLOTS:
		while garden.size() < GARDEN_PLOTS:
			garden.append(0.0)
		if garden.size() > GARDEN_PLOTS:
			garden.resize(GARDEN_PLOTS)
	garden_grade = clampi(int(d.get("garden_grade", 0)), 0, 2)
	# 兽栏
	pen.clear()
	if typeof(d.get("pen", null)) == TYPE_ARRAY:
		for x in d["pen"]:
			if typeof(x) == TYPE_DICTIONARY:
				pen.append({
					"grade": clampi(int(x.get("grade", 0)), 0, 2),
					"helper": bool(x.get("helper", false)),
					"qi": maxf(float(x.get("qi", 0.0)), 0.0),
				})
	pen_fert = maxf(float(d.get("pen_fert", 0.0)), 0.0)
	pen_feed = maxf(float(d.get("pen_feed", 0.0)), 0.0)
	pen_applied = maxf(float(d.get("pen_applied", 0.0)), 0.0)
	# 作坊成品
	crafted.clear()
	if typeof(d.get("crafted", null)) == TYPE_ARRAY:
		for x in d["crafted"]:
			if typeof(x) == TYPE_DICTIONARY:
				var cr := clampi(int(x.get("recipe", 0)), 0, RECIPE_NAMES.size() - 1)
				var ctier := clampi(int(x.get("tier", 0)), 0, 3)
				var cprice := int(x.get("price", RECIPE_SKILL_PRICE[cr][ctier]))
				if cprice <= 0:
					cprice = int(RECIPE_SKILL_PRICE[cr][ctier])
				crafted.append({
					"recipe": cr,
					"qi": maxf(float(x.get("qi", 0.0)), 0.0),
					"price": cprice,
					"tier": ctier,
				})
	# 矿脉
	mine_vein = {}
	if typeof(d.get("mine_vein", null)) == TYPE_DICTIONARY and not d["mine_vein"].is_empty():
		var mv: Dictionary = d["mine_vein"]
		var g := clampi(int(mv.get("grade", 0)), 0, 2)
		mine_vein = {
			"grade": g,
			"cap": int(mv.get("cap", VEIN_BASE_CAP * (g + 1))),
			"stones": maxi(int(mv.get("stones", 0)), 0),
			"has_guardian": bool(mv.get("has_guardian", false)),
			"guardian_grade": clampi(int(mv.get("guardian_grade", 0)), 0, 2),
			"guardian_qi": maxf(float(mv.get("guardian_qi", 0.0)), 0.0),
			"claimed": bool(mv.get("claimed", false)),
			"condense_t": maxf(float(mv.get("condense_t", 0.0)), 0.0),
			"raid_t": maxf(float(mv.get("raid_t", VEIN_RAID_EVERY)), 0.0),
		}
	# 底层雇工
	workers.clear()
	if typeof(d.get("workers", null)) == TYPE_ARRAY:
		for x in d["workers"]:
			if typeof(x) == TYPE_DICTIONARY:
				var wjob := str(x.get("job", "矿工"))
				if not (wjob in WORKER_JOBS):
					wjob = "矿工"
				workers.append({
					"name": str(x.get("name", "散修·工")),
					"grade": clampi(int(x.get("grade", 0)), 0, 2),
					"job": wjob,
					"layer": clampi(int(x.get("layer", 0)), 0, 9),
					"qi": maxf(float(x.get("qi", 0.0)), 0.0),
					"invested": maxf(float(x.get("invested", 0.0)), 0.0),
					"age": maxf(float(x.get("age", 0.0)), 0.0),
					"lifespan": maxf(float(x.get("lifespan", 240.0)), 1.0),
					"work_carry": maxf(float(x.get("work_carry", 0.0)), 0.0),
					"wage_carry": maxf(float(x.get("wage_carry", 0.0)), 0.0),
				})
	# 统计
	var st: Array = d.get("v13_stats", []) if typeof(d.get("v13_stats", [])) == TYPE_ARRAY else []
	var stv: Array = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]
	for i in mini(stv.size(), st.size()):
		stv[i] = int(st[i])
	wild_expeditions = stv[0]
	wild_deaths = stv[1]
	wild_herbs_gathered = stv[2]
	wild_beasts_hunted = stv[3]
	fish_casts = stv[4]
	fish_caught = stv[5]
	workers_dead = stv[6]
	workers_eaten = stv[7]
	vein_extracted = stv[8]
	guardian_slain = stv[9]
	raids_defended = stv[10]
	raids_lost = stv[11]
	crafted_sold = stv[12]
	beast_attacks = stv[13]
	npcs_eaten = stv[14]
	beasts_slain_by_village = stv[15]
	settlement_safe = true
