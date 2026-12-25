/**
 * 配方谱系——**正本是仓库根 content/recipes.yaml**（2026-12-25 架构拍板：内容包＝唯一正本，
 * QiCycle AlchemyRules/CraftCatalog 与本站同读一份 YAML）。本模块只做转发＋派生计算；
 * 加一方＝YAML 加一条＋跑 dotnet test；拍板流水与两套口径（合炼守恒/绘符引灵）见 YAML 头注。
 */

import pack from '../../../../content/recipes.yaml'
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

export interface PillRecipe {
  product: string
  grade: number
  ingredients: Ingredient[]
  /** 对口层段（叙事） */
  target: string
  note?: string
}

export const pillRecipes: PillRecipe[] = pack.pills
export const craftRecipes: Recipe[] = pack.crafts

/** 品阶加工溢价（%）：一阶 70、二阶 90、三阶 120、四阶 160（丹统一 50）。 */
export const markupPercent = (grade: number): number =>
  grade <= 1 ? 70 : grade === 2 ? 90 : grade === 3 ? 120 : 160

export const pillMarkupPercent = 50

export const priceOf = (qi: number, markup: number): number =>
  Math.round((qi * (100 + markup)) / 100)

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
