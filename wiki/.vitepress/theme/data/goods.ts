/**
 * 货品全表——逐味重立中（2026-12-24 拍板：「货品目录先全部删掉，我一个一个的来」）：
 * 目录自零起步、一味一拍板入册；数据层（本表）与组件为容器。
 *
 * 已入册：① 灵米（2026-12-24 拍板——首味；束·100 缕，镜像游戏侧「灵稻仓每束含灵气 100」
 * 与实验室灵稻按缕记账口径——实验室无灵米品种，D-11 镜像时统一）。
 * ② 灵鱼肉（份·100 缕·凡品——灵兽养殖·灵鱼宰取；鱼骨＝兽骨不另立味；镜像游戏侧
 * 「宝鱼仓每份含灵气 100」）。③ 辟谷丹（粒·200 缕·凡品——清零重立后第一方丹药：
 * 灵米＋灵鱼肉合炼的口粮丹，丹药之路由此接通）。
 * ④~⑮ 四艺首品（2026-12-24 拍板——炼器·符笔，制符·火球符 850 引灵，布阵·护矿阵
 * 1380 组装＋阵旗/阵盘两味阵材）及其补链原料：妖兽血/妖筋/兽骨（自动分解·通用材）、
 * 灵铁矿/赤铜矿/玄银矿（矿脉副产）。
 * ⑯ 净方补拍（同日）——「符笔不需要朱砂和兽血，因为没有这两个的原材料」：
 * 符笔改 **妖筋一条成笔**（180 缕）；**朱砂出册**（无产出机制，地理占位同撤）；
 * 妖兽自动分解**增兽血一味**（每兽 1 瓶——火狐/蛟龙掉落表俱增，蕴灵合计随涨），
 * 妖兽血仍入册备未来方——目录 14 味。
 * ⑰ 护山阵更名（同日）——「护矿阵改成护山阵，更通用，任何地方都可以使用；其他的阵
 * 先去掉；阵法不放炼器、只放布阵」：**护矿阵→护山阵**（通用防御阵，任何地方可布），
 * 聚灵/困兽/驱兽三拟阵撤；阵旗/阵盘/护山阵（craft）归 **formation**——炼器面只留符笔。
 * ⑱ 青锋剑入册（同日）——「炼器里面加一个攻击的剑」：**仙剑线放出首品**（柄·600·1 阶，
 * 铁矿石×10 守恒）；铁矿石随入（前待仙剑线放出——此其时也）——目录 16 味。
 *
 * 数据真源为 DESIGN.md「附录A·货品目录」与 QiCycle/src/Domain/Wilds/GoodsCatalog.cs
 * （实验室暂持全量 43 品种，D-11 游戏侧镜像时统一）。
 *
 * 入册纪律（2026-12-24 三拍板沉淀）：
 *  • 符纸/灵墨不入目录（符身之纸不含灵气、不入账——画符只有符笔一项）；
 *  • **未来新增加工产物，必须先对应前面补原材料**（1→3 补链律）；
 *  • 每味原料都必须在自然生态（野采/猎获）或资源生产（培育/开采）章里列举得出；
 *  • 产地一律记**地理环境**（沃土/矿岭/阳坡/猎林……一地聚居，不加具体地名）。
 *
 * 平价口径：1 灵石＝1 缕灵气（StoneSealedQi=1），故「单位含灵气」即「平价灵石」。
 */

export interface Good {
  /** 品种名 */
  name: string
  /** 单位（株/份/块/枚/瓶/条/粒/张/柄/面/支） */
  unit: string
  /** 单位含灵气（缕）＝平价灵石（1 石＝1 缕） */
  qi: number
  /** 品阶（0＝凡品；三品总表口径） */
  grade: number
  kind: 'raw' | 'processed'
  /** 族（药材/杂货/矿石/符材/兽材/丹药/灵符/仙剑/法器） */
  family: string
  /** 产地或来路（一句话——记地理环境，不加具体地名） */
  origin?: string
  /** 语义/去向（一句话） */
  note?: string
  /** 原料来路：wild＝野生（一 · 自然生态：野采/猎获）；manmade＝人工（二 · 资源生产：培育/开采） */
  source?: 'wild' | 'manmade'
  /** 成品归属工艺（三 · 专业加工四艺） */
  craft?: 'alchemy' | 'artifact' | 'talisman' | 'formation'
}

/** 逐味重立中（2026-12-24 拍板）——已入册 16 味，其后一味一拍板逐条填回 */
export const goods: Good[] = [
  // ── 原料 · 谷米（灵田第一作物灵稻之实）──
  { name: '灵米', unit: '束', qi: 100, grade: 0, kind: 'raw', family: '谷米', origin: '灵田（灵稻秋收入仓）', note: '灵稻之实——练气 3 层前必须的修行之食（凡品：三层起层段折扣显形、养不动中期）', source: 'manmade' },
  // ── 原料 · 鱼鲜（灵兽养殖·灵鱼之肉——鱼骨＝兽骨不另立味）──
  { name: '灵鱼肉', unit: '份', qi: 100, grade: 0, kind: 'raw', family: '鱼鲜', origin: '灵田（兽栏侧鱼泽·灵鱼宰取）', note: '前期口粮之二（生食半损）——与灵米合炼成辟谷丹则全额入体；鱼骨即兽骨（已入册同味）', source: 'manmade' },
  // ── 成品 · 丹药（清零重立后第一方——口粮丹）──
  { name: '辟谷丹', unit: '粒', qi: 200, grade: 0, kind: 'processed', family: '丹药', origin: '丹房（灵米 1 束＋灵鱼肉 1 份合炼）', note: '丹形口粮：生食半损、丹食全额——凡品（三层起层段折扣，同灵米；「中期无饭」仍归凝元丹方解）', source: 'manmade', craft: 'alchemy' },
  // ── 原料 · 兽材（妖兽自动分解 · 通用材）──
  { name: '妖兽血', unit: '瓶', qi: 100, grade: 1, kind: 'raw', family: '兽材', origin: '旷野（妖兽自动分解 · 每兽 1 瓶）', note: '兽血——分解必出（火狐/蛟龙掉落表 2026-12-24 拍板增入）；符笔不用它，备未来方剂', source: 'wild' },
  { name: '妖筋', unit: '条', qi: 180, grade: 2, kind: 'raw', family: '兽材', origin: '旷野（妖兽自动分解 · 通用材）', note: '跨物种大宗兽材（火狐出 2、蛟龙出 4）——符笔之身（净方唯一用料）', source: 'wild' },
  { name: '兽骨', unit: '根', qi: 120, grade: 1, kind: 'raw', family: '兽材', origin: '旷野（妖兽自动分解 · 通用材）', note: '跨物种大宗兽材；鱼骨＝兽骨（灵鱼宰取同味）——阵旗之杆', source: 'wild' },
  // ── 原料 · 矿石（矿脉副产——开采产出）──
  { name: '铁矿石', unit: '块', qi: 60, grade: 0, kind: 'raw', family: '矿石', origin: '矿脉（矿洞副产）', note: '凡品矿——仙剑谱底料（青锋剑十块成锋）', source: 'manmade' },
  { name: '灵铁矿', unit: '块', qi: 120, grade: 1, kind: 'raw', family: '矿石', origin: '矿脉（矿洞副产）', note: '炼器之料——阵旗之骨（见矿脉 · 开采产出）', source: 'manmade' },
  { name: '赤铜矿', unit: '块', qi: 180, grade: 2, kind: 'raw', family: '矿石', origin: '矿脉（矿洞副产）', note: '炼器之料——阵盘之面', source: 'manmade' },
  { name: '玄银矿', unit: '块', qi: 300, grade: 3, kind: 'raw', family: '矿石', origin: '矿脉（矿洞副产）', note: '炼器之料——阵盘之芯（护山阵按补链律带入；铁矿石待仙剑线放出时入册）', source: 'manmade' },
  // ── 成品 · 符笔（炼器线产出、制符线消耗——净方：妖筋一条成笔）──
  { name: '符笔', unit: '支', qi: 180, grade: 1, kind: 'processed', family: '符笔', origin: '工坊（妖筋×1 合炼）', note: '绘符之器：一支耐 24 画、磨废归天；笔认主，主亡笔灭（朱砂/兽血不用——2026-12-24 拍板，无源之料不上配方）', source: 'manmade', craft: 'artifact' },
  // ── 成品 · 仙剑（仙剑线首品——攻击之器，2026-12-24 拍板放出）──
  { name: '青锋剑', unit: '柄', qi: 600, grade: 1, kind: 'processed', family: '仙剑', origin: '工坊（铁矿石×10 合炼）', note: '攻击之器——仙剑主攻、法器主守（决斗用剑不用符·公平斗）；流光/太虚/诛仙为未来续接', source: 'manmade', craft: 'artifact' },
  // ── 成品 · 灵符（纸符第一击——储能消耗品）──
  { name: '火球符', unit: '张', qi: 850, grade: 1, kind: 'processed', family: '灵符', origin: '符坊（纸身不计＋引灵 850 天地直取）', note: '攻击符——掷出即轰（对兽/对人）、做功归天；绘符锁灵 12 息、须符笔', source: 'manmade', craft: 'talisman' },
  // ── 成品 · 阵材（布阵之料——器坊合炼）──
  { name: '阵旗', unit: '杆', qi: 360, grade: 1, kind: 'processed', family: '阵材', origin: '工坊（兽骨×2＋灵铁矿×1 合炼）', note: '阵之边界载体——照炼器守恒口径合炼（工艺在器坊，归属在布阵——2026-12-24 拍板）', source: 'manmade', craft: 'formation' },
  { name: '阵盘', unit: '面', qi: 660, grade: 1, kind: 'processed', family: '阵材', origin: '工坊（玄银矿×1＋赤铜矿×2 合炼）', note: '阵之基座——布阵的「地基」；拆阵可回收（阵眼已耗不退）', source: 'manmade', craft: 'formation' },
  // ── 成品 · 阵法（通用防御阵——布阵首品；原名护矿阵，2026-12-24 更名通用化）──
  { name: '护山阵', unit: '座', qi: 1380, grade: 1, kind: 'processed', family: '阵法', origin: '阵地（阵旗×2＋阵盘×1 组装；另嵌灵石×3 为眼）', note: '守地——兽威 ×75%，**任何地方可布**（守矿/守村/守田皆可）；运阵做功归天（阵眼逐息耗散）——涌·一护山阵诀之工艺化', source: 'manmade', craft: 'formation' },
]

export const goodOf = (name: string): Good | undefined => goods.find(g => g.name === name)

export const qiFor = (name: string, units: number): number => {
  const g = goodOf(name)
  return g ? g.qi * units : 0
}

/** 品阶徽标文案 */
export const gradeLabel = (grade: number): string =>
  grade <= 0 ? '凡品' : `${grade} 阶`
