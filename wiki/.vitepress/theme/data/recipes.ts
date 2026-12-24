/**
 * 配方谱系——丹方（4）＋百工器谱（16：灵符 4 / 符笔 1 / 仙剑 4 / 法器 7）。
 * 镜像 DESIGN.md「五章·层段丹谱」「附录A·百工器谱」与
 * QiCycle/src/Domain/Wilds/{AlchemyRules, CraftCatalog}（C# 为真源）。
 *
 * 两套口径：
 *  • 合炼守恒（丹/仙剑/法器/符笔）：成品含灵气＝各料「单位数×单位含灵气」之和，不增一缕；
 *  • 绘符引灵（灵符）：方上只记符身（纸/皮一单位），差额为引灵（天地钱包直取）——
 *    符含灵气＝符身＋引灵（见 TalismanRules）。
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

/* ── 丹方（药味数＝丹阶；合炼守恒；丹溢价 50%）── */

export interface PillRecipe {
  product: string
  grade: number
  ingredients: Ingredient[]
  /** 对口层段（叙事） */
  target: string
  note?: string
}

export const pillRecipes: PillRecipe[] = [
  { product: '凝元丹', grade: 1, ingredients: [{ crop: '碧穗参', units: 1 }], target: '练气中期', note: '一味成小丹——灵稻养不动中期，中期修士的饭' },
  { product: '固元丹', grade: 2, ingredients: [{ crop: '垂柳芝', units: 1 }, { crop: '碧穗参', units: 1 }], target: '练气后期', note: '二味成中丹' },
  { product: '筑基丹', grade: 3, ingredients: [{ crop: '寒泉莲', units: 1 }, { crop: '垂柳芝', units: 1 }, { crop: '碧穗参', units: 1 }], target: '门丹（闯筑基）', note: '三味合大门丹——底味/通脉/固基缺一不可' },
  { product: '九转金丹', grade: 4, ingredients: [{ crop: '赤阳果', units: 1 }, { crop: '紫髓芝', units: 1 }, { crop: '玉髓莲', units: 1 }], target: '门丹（闯金丹）', note: '三味高阶好药；筑基三层卡点涌现丹方' },
]

/* ── 百工器谱（16 方）── */

export const craftRecipes: Recipe[] = [
  // 灵符（2026-12-24 重拍：符身一单位＋引灵封存——「电池外壳」＋天地直取的差额）
  { product: '聚灵符', grade: 1, kind: 'talisman', ingredients: [{ crop: '符纸', units: 1 }], note: '聚灵入纸——用符做功归天，不是被吸收的' },
  { product: '护身符', grade: 2, kind: 'talisman', ingredients: [{ crop: '妖兽皮', units: 1 }], note: '挡兽袭/挡拦路劫——符身报废灵气归天' },
  { product: '破煞符', grade: 3, kind: 'talisman', ingredients: [{ crop: '蛟龙皮', units: 1 }], note: '破兽煞邪祟' },
  { product: '天雷符', grade: 4, kind: 'talisman', ingredients: [{ crop: '火狐皮', units: 1 }], note: '轰击重创' },
  // 符笔（工具：耐 24 画磨废归天）
  { product: '符笔', grade: 1, kind: 'craft', ingredients: [{ crop: '灵墨', units: 1 }, { crop: '朱砂', units: 1 }, { crop: '妖筋', units: 1 }, { crop: '妖兽血', units: 1 }], note: '绘符之器——笔认主，主亡笔灭' },
  // 仙剑（矿材为主）
  { product: '青锋剑', grade: 1, kind: 'craft', ingredients: [{ crop: '铁矿石', units: 10 }] },
  { product: '流光剑', grade: 2, kind: 'craft', ingredients: [{ crop: '灵铁矿', units: 7 }, { crop: '赤铜矿', units: 2 }] },
  { product: '太虚仙剑', grade: 3, kind: 'craft', ingredients: [{ crop: '玄银矿', units: 3 }, { crop: '赤铜矿', units: 5 }, { crop: '灵铁矿', units: 5 }] },
  { product: '诛仙剑', grade: 4, kind: 'craft', ingredients: [{ crop: '星陨铁', units: 2 }, { crop: '玄银矿', units: 5 }, { crop: '妖丹', units: 1 }, { crop: '赤铜矿', units: 5 }, { crop: '灵铁矿', units: 5 }] },
  // 法器（矿材＋兽材）
  { product: '护心镜', grade: 1, kind: 'craft', ingredients: [{ crop: '赤铜矿', units: 2 }, { crop: '灵铁矿', units: 2 }] },
  { product: '缚妖索', grade: 2, kind: 'craft', ingredients: [{ crop: '妖筋', units: 1 }, { crop: '兽骨', units: 6 }] },
  { product: '镇魂铃', grade: 2, kind: 'craft', ingredients: [{ crop: '玄银矿', units: 2 }, { crop: '兽骨', units: 5 }] },
  { product: '玄光镜', grade: 3, kind: 'craft', ingredients: [{ crop: '玄银矿', units: 3 }, { crop: '朱砂', units: 5 }] },
  { product: '混元伞', grade: 3, kind: 'craft', ingredients: [{ crop: '妖兽皮', units: 4 }, { crop: '灵竹', units: 6 }, { crop: '朱砂', units: 5 }] },
  { product: '乾坤鼎', grade: 4, kind: 'craft', ingredients: [{ crop: '星陨铁', units: 1 }, { crop: '玄银矿', units: 3 }, { crop: '妖丹', units: 1 }, { crop: '赤铜矿', units: 5 }] },
  // 鬼修本命法器
  { product: '万魂幡', grade: 4, kind: 'craft', ingredients: [{ crop: '妖丹', units: 1 }, { crop: '火狐皮', units: 2 }, { crop: '兽骨', units: 4 }, { crop: '妖筋', units: 4 }, { crop: '铁矿石', units: 2 }], note: '摄魂载体——幡主杀生摄魂、鬼修炼魂化气' },
]

/* ── 绘符律常量（TalismanRules）── */

export const talismanRules = {
  lockTicks: 12,            // 锁灵时长（息）——「当天」的机制化身：世界局一年／实时口径六分钟
  brushDurabilityDraws: 24, // 一支符笔可画张数（磨废 550 缕归天）
  walletReserve: 3000,      // 绘符引灵留底（缕）——不抽干天地活气
} as const

/* ── 派生量（全部计算得出，不另存数）── */

export const recipeProduct = (r: Recipe | PillRecipe) => goodOf(r.product)!

/** 合炼守恒：各料含灵气之和（丹/器/笔口径）。 */
export const inputQiOf = (r: Recipe | PillRecipe): number =>
  r.ingredients.reduce((sum, i) => sum + qiFor(i.crop, i.units), 0)

/** 灵符封存拆分：符身（方上用料之和）＋引灵（成品含灵气−符身）。 */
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
