/**
 * 配方谱系——**四艺首品已回**（2026-12-24 拍板：丹·辟谷丹，器·符笔，符·火球符，
 * 阵·护山阵＋阵旗/阵盘；方随品走，品目回册时配方同步回来）。同日净方补拍：
 * 符笔＝妖筋一条成笔（180 缕——朱砂/兽血出方）；护矿阵更名**护山阵**（通用防御阵，
 * 任何地方可布），聚灵/困兽/驱兽拟阵撤，阵法/阵材归布阵艺（craft=formation）；
 * 青锋剑入册（铁矿石×10——仙剑线放出，**与实验室 CraftCatalog 同方**）；
 * 聚灵阵入册（阵旗×1＋阵盘×1＝1020——原灵农诀改阵之工艺化）。数据真源 DESIGN.md「五章·层段丹谱」
 * 「附录A·百工器谱」与 QiCycle/src/Domain/Wilds/{AlchemyRules, CraftCatalog}
 * （**实验室已裁至目录镜像八方**——2026-12-24 拍板「QiCycle 只含 wiki 1~3 之物品」：
 * 辟谷丹/符笔/青锋剑/火球符/阵旗/阵盘/护山阵/聚灵阵与本表逐方一致；四阶丹方与
 * 旧器符方已裁，未来先入册再进实验室）。
 *
 * 两套口径（规则照旧，与目录清空无关）：
 *  • 合炼守恒（丹/仙剑/法器/符笔/阵法）：成品含灵气＝各料「单位数×单位含灵气」之和，不增一缕；
 *  • 绘符引灵（灵符）：方上不记料（符身之纸不含灵气、不入账），符含灵气＝引灵（天地钱包直取）。
 *
 * 价：成品价＝含灵气平价 × (1＋品阶溢价)，四舍六入五成双（本表数值皆为整数，无歧义）。
 */

import { goodOf, qiFor } from './goods'

export interface Ingredient {
  crop: string
  units: number
}

export interface Recipe {
  product: string
  grade: number
  /** talisman＝绘符引灵；craft＝合炼守恒 */
  kind: 'talisman' | 'craft'
  ingredients: Ingredient[]
  note?: string
}

/** 品阶加工溢价（%）：一阶 70、二阶 90、三阶 120、四阶 160（丹统一 50）。 */
export const markupPercent = (grade: number): number =>
  grade <= 1 ? 70 : grade === 2 ? 90 : grade === 3 ? 120 : 160

export const pillMarkupPercent = 50

export const priceOf = (qi: number, markup: number): number =>
  Math.round((qi * (100 + markup)) / 100)

/* ── 丹方（药味数＝丹阶；合炼守恒；丹溢价 50%）——首方辟谷丹已入册，其余逐味拍板回册 ── */

export interface PillRecipe {
  product: string
  grade: number
  ingredients: Ingredient[]
  /** 对口层段（叙事） */
  target: string
  note?: string
}

export const pillRecipes: PillRecipe[] = [
  // 辟谷丹（2026-12-24 拍板——清零重立后第一方）：口粮丹，凡品不冲层、不按药味数计阶
  {
    product: '辟谷丹',
    grade: 0,
    ingredients: [
      { crop: '灵米', units: 1 },
      { crop: '灵鱼肉', units: 1 },
    ],
    target: '口粮（不冲层——饭的丹形）',
    note: '生食半损、丹食全额；三层起层段折扣同灵米（「中期无饭」的痛点不因它而解，仍归凝元丹方）——鱼骨＝兽骨见灵兽养殖',
  },
]

/* ── 器谱（灵符 / 符笔 / 阵材 / 阵法 / 仙剑 / 法器）——四艺首品已入册，其余逐味拍板回册 ── */

export const craftRecipes: Recipe[] = [
  // 符笔（2026-12-24 拍板——炼器首品；同日净方补拍：妖筋一条成笔，朱砂/兽血出方）
  {
    product: '符笔',
    grade: 1,
    kind: 'craft',
    ingredients: [{ crop: '妖筋', units: 1 }],
    note: '绘符之器：一支耐 24 画、磨废归天；笔认主，主亡笔灭——炼器线产出、制符线消耗',
  },
  // 青锋剑（2026-12-24 拍板——仙剑线放出首品·攻击之器）：铁矿石×10 守恒合炼（与实验室同方）
  {
    product: '青锋剑',
    grade: 1,
    kind: 'craft',
    ingredients: [{ crop: '铁矿石', units: 10 }],
    note: '攻击之器（仙剑首品）——仙剑主攻、法器主守；决斗用剑不用符（公平斗）；流光 → 太虚 → 诛仙为未来续接（星陨铁为核）',
  },
  // 火球符（2026-12-24 拍板——制符首品）：纸身不入账，符含灵气＝引灵 850（同聚灵符基础档）
  {
    product: '火球符',
    grade: 1,
    kind: 'talisman',
    ingredients: [],
    note: '纸符第一击——攻击用符：掷出即轰（对兽/对人），做功归天；决斗不用符（公平斗）',
  },
  // 阵旗 / 阵盘（2026-12-24 拍板——布阵之料）：照炼器守恒口径合炼，器坊产出
  {
    product: '阵旗',
    grade: 1,
    kind: 'craft',
    ingredients: [
      { crop: '兽骨', units: 2 },
      { crop: '灵铁矿', units: 1 },
    ],
    note: '阵之边界载体——布阵之料（器坊合炼，布阵者组装）',
  },
  {
    product: '阵盘',
    grade: 1,
    kind: 'craft',
    ingredients: [
      { crop: '玄银矿', units: 1 },
      { crop: '赤铜矿', units: 2 },
    ],
    note: '阵之基座——布阵的「地基」；拆阵可回收（阵眼已耗不退）',
  },
  // 护山阵（2026-12-24 拍板——布阵首品；原名护矿阵，同日更名通用化）：涌·一护山阵诀之工艺化
  {
    product: '护山阵',
    grade: 1,
    kind: 'craft',
    ingredients: [
      { crop: '阵旗', units: 2 },
      { crop: '阵盘', units: 1 },
    ],
    note: '布阵时另嵌灵石×3 为阵眼（燃料——运阵做功归天、逐息耗散）；守地实效：兽威 ×75%——任何地方可布（守矿/守村/守田皆可）',
  },
  // 聚灵阵（2026-12-24 拍板「配方你决定就行」——原灵农诀改阵之工艺化）：灵田之阵
  {
    product: '聚灵阵',
    grade: 1,
    kind: 'craft',
    ingredients: [
      { crop: '阵旗', units: 1 },
      { crop: '阵盘', units: 1 },
    ],
    note: '布阵时另嵌灵石×2 为眼（燃料——运阵做功归天、逐息耗散）；布于灵田：季长 12→8（年化 ×1.5），增益在田不在人——守阵重边界故双旗、聚灵重汇聚故单旗重盘（田阵轻置）',
  },
]

/* ── 绘符律常量（TalismanRules——机制常量，与目录清空无关）── */

export const talismanRules = {
  lockTicks: 12,            // 锁灵时长（息）——「当天」的机制化身：世界局一年／实时口径六分钟
  brushDurabilityDraws: 24, // 一支符笔可画张数（磨废归天）
  walletReserve: 3000,      // 绘符引灵留底（缕）——不抽干天地活气
} as const

/* ── 派生量（全部计算得出，不另存数）── */

export const recipeProduct = (r: Recipe | PillRecipe) => goodOf(r.product)!

/** 合炼守恒：各料含灵气之和（丹/器/笔口径）。 */
export const inputQiOf = (r: Recipe | PillRecipe): number =>
  r.ingredients.reduce((sum, i) => sum + qiFor(i.crop, i.units), 0)

/** 灵符封存拆分：符身（方上记料之和——纸身不计）＋引灵（成品含灵气−符身）。 */
export const talismanSplit = (r: Recipe) => {
  const total = recipeProduct(r).qi
  const carrier = inputQiOf(r)
  return { total, carrier, drawn: total - carrier }
}

/** 成品价（石）：器谱按品阶溢价 70/90/120/160；丹统一 50%。 */
export const craftPriceOf = (r: Recipe): number => priceOf(recipeProduct(r).qi, markupPercent(r.grade))
export const pillPriceOf = (r: PillRecipe): number => priceOf(recipeProduct(r).qi, pillMarkupPercent)

/** 工费＝成品价−含灵气平价（自市钱袋点对点付匠人/绘符人）。器谱按阶溢价，丹统一 50%。 */
export const feeOf = (r: Recipe | PillRecipe): number => {
  const qi = recipeProduct(r).qi
  const markup = 'kind' in r ? markupPercent(r.grade) : pillMarkupPercent
  return Math.max(0, priceOf(qi, markup) - qi)
}
