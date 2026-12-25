/**
 * 配方谱系——**四艺首品已回**（2026-12-24 拍板：丹·辟谷丹，器·符笔，符·火球符，
 * 阵·护山阵＋阵旗/阵盘；方随品走，品目回册时配方同步回来）。同日净方补拍：
 * 符笔＝妖筋一条成笔（180 缕——朱砂/兽血出方）；护矿阵更名**护山阵**（通用防御阵，
 * 任何地方可布），聚灵/困兽/驱兽拟阵撤，阵法/阵材归布阵艺（craft=formation）；
 * 青锋剑入册（铁矿石×10——仙剑线放出，**与实验室 CraftCatalog 同方**）；
 * 聚灵阵入册（阵旗×1＋阵盘×1＝1020——原灵农诀改阵之工艺化）。
 * 层段丹线入册（2026-12-24 二拍「1~3 层可以不吃丹药；4-6，7 到 9 都需要丹药，再加上筑基丹」）：
 * 丹方增至四方（辟谷丹/凝元丹/固元丹/筑基丹）——原料同步补入碧穗参/垂柳芝/寒泉莲三味灵药。
 * 九转金丹入册（2026-12-24 三拍「九转金丹 那你入册呀」）：丹方增至五方（＋九转金丹＝赤阳果×1＋
 * 紫髓芝×1＋玉髓莲×1＝1350 缕·四阶门丹·需九转金丹方）；原料同步补入高阶三味灵药。
 * 培元丹入册（2026-12-24 四拍「整个筑基期也需要，筑基期专门的丹药，你给确定一个呗」）：
 * 丹方增至六方（＋培元丹＝寒泉莲×1＋赤阳果×1＋垂柳芝×1＝650 缕·三阶筑基期丹·公开方）；
 * 筑基期小层（初→中→后）每一缕层进灵气须来自培元丹。
 * 万魂幡入册（2026-12-24 五拍「炼器里面加一个 万魂幡，然后劫修使用」）：器谱增至八方
 * （＋万魂幡＝妖丹×1＋火狐皮×2＋兽骨×4＋妖筋×4＋铁矿石×2＝2400 缕·四阶法器·价 6240 石·工费 3840 石）——
 * 劫修持幡杀生摄魂（每魂残灵 50 缕）、首例自悟鬼修诀、炼魂化气。
 * 数据真源 DESIGN.md「五章·层段丹谱」「附录A·百工器谱」与 QiCycle/src/Domain/Wilds/{AlchemyRules, CraftCatalog}
 * （**实验室已同步目录镜像十四方**——2026-12-24 拍板「QiCycle 只含 wiki 1~3 之物品」：
 * 丹六方＋符笔/青锋剑/火球符/阵旗/阵盘/护山阵/聚灵阵/万魂幡八方与本表逐方一致；旧器符方仍裁，
 * 未来先入册再进实验室）。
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

/* ── 丹方（药味数＝丹阶；合炼守恒；丹溢价 50%）——辟谷丹＋层段三丹＋培元丹＋九转金丹六方入册 ── */

export interface PillRecipe {
  product: string
  grade: number
  ingredients: Ingredient[]
  /** 对口层段（叙事） */
  target: string
  note?: string
}

export const pillRecipes: PillRecipe[] = [
  // 辟谷丹（2026-12-24 拍板·三拍补对口）：口粮丹，凡品不设层丹门、不按药味数计阶——但计入 1~3 层对口「丹」三味
  {
    product: '辟谷丹',
    grade: 0,
    ingredients: [
      { crop: '灵米', units: 1 },
      { crop: '灵鱼肉', units: 1 },
    ],
    target: '练气 1~3 层对口「丹」四味之一（与灵米/灵鱼肉/妖兽肉并列——每缕层进灵气须来自四味之一）',
    note: '生食半损、丹食全额 200 缕记对口气；三层起层段折扣同灵米且不再对口（「中期无饭」的痛点不因它而解，仍归凝元丹方）——鱼骨＝兽骨见灵兽养殖',
  },
  // 凝元丹（2026-12-24 二拍入册·严律）：一阶层段丹——练气 4-6 层层进每一缕灵气都须来自凝元丹；无凝元丹方不炼
  {
    product: '凝元丹',
    grade: 1,
    ingredients: [{ crop: '碧穗参', units: 1 }],
    target: '练气 4-6 层（对口丹气顶满整层）',
    note: '无方不炼：凝元丹方须在丹师名册（练气三层气满卡层者悟）；合炼守恒——碧穗参 1 株＝100 缕',
  },
  // 固元丹（2026-12-24 二拍入册·严律）：二阶层段丹——练气 7-9 层层进每一缕灵气都须来自固元丹；公开方
  {
    product: '固元丹',
    grade: 2,
    ingredients: [
      { crop: '垂柳芝', units: 1 },
      { crop: '碧穗参', units: 1 },
    ],
    target: '练气 7-9 层（对口丹气顶满整层）',
    note: '公开方（无需诀）；合炼守恒——垂柳芝 150＋碧穗参 100＝250 缕',
  },
  // 筑基丹（2026-12-24 二拍入册）：三阶门丹——冲筑基门硬前置；公开方
  {
    product: '筑基丹',
    grade: 3,
    ingredients: [
      { crop: '寒泉莲', units: 1 },
      { crop: '垂柳芝', units: 1 },
      { crop: '碧穗参', units: 1 },
    ],
    target: '练气九层 → 筑基（三阶门丹·越级不折）',
    note: '公开方（无需诀）；冲门硬前置：门之需求每一缕都须来自筑基丹；临门购买、服丹闭关一年化毕掷门；合炼守恒——寒泉莲 200＋垂柳芝 150＋碧穗参 100＝450 缕',
  },
  // 培元丹（2026-12-24 四拍入册）：三阶筑基期丹——筑基期小层（初→中→后）层进每一缕灵气都须来自培元丹；公开方
  {
    product: '培元丹',
    grade: 3,
    ingredients: [
      { crop: '寒泉莲', units: 1 },
      { crop: '赤阳果', units: 1 },
      { crop: '垂柳芝', units: 1 },
    ],
    target: '筑基期小层（初→中→后·对口丹气顶满整层）',
    note: '公开方（无需诀）；合炼守恒——寒泉莲 200＋赤阳果 300＋垂柳芝 150＝650 缕，价 975 石；基准根入筑基中期需 3 粒、入后期需 4 粒；普通灵气/筑基丹/九转金丹不顶',
  },
  // 九转金丹（2026-12-24 三拍入册）：四阶门丹——冲金丹门硬前置；需九转金丹方（筑基三层卡层者悟）
  {
    product: '九转金丹',
    grade: 4,
    ingredients: [
      { crop: '赤阳果', units: 1 },
      { crop: '紫髓芝', units: 1 },
      { crop: '玉髓莲', units: 1 },
    ],
    target: '筑基三层 → 金丹（四阶门丹·对口丹气顶满门需·每缕皆须）',
    note: '需九转金丹方（无方不炼：筑基三层卡层者悟出·悬诀可悟可传）；冲门硬前置：门之需求每一缕都须来自九转金丹；临门购买、服丹闭关一年化毕掷门；合炼守恒——赤阳果 300＋紫髓芝 450＋玉髓莲 600＝1350 缕',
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
  // 万魂幡（2026-12-24 五拍「炼器里面加一个 万魂幡，然后劫修使用」——法器首品·劫修持幡）
  {
    product: '万魂幡',
    grade: 4,
    kind: 'craft',
    ingredients: [
      { crop: '妖丹', units: 1 },
      { crop: '火狐皮', units: 2 },
      { crop: '兽骨', units: 4 },
      { crop: '妖筋', units: 4 },
      { crop: '铁矿石', units: 2 },
    ],
    note: '法器·捕魂载体——妖丹为核（1 枚 600 缕）、火狐皮为面（2 张 480）、兽骨为杆（4 根 480）、妖筋为索（4 条 720）、铁矿石为坠（2 块 120），合计 2400 缕守恒；价 6240 石、工费 3840 石；劫修持幡杀生摄魂（每魂残灵 50 缕）、首例摄魂自悟鬼修诀，炼魂化气',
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
