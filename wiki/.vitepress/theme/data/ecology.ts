/**
 * 自然生态 · 物种目录——**正本是仓库根 content/ecology.yaml**（2026-12-25 架构拍板：
 * 内容包＝唯一正本，QiCycle BeastCatalog〔fauna 带 drops 的具名妖兽〕与本站同读一份）。
 * 本模块只做转发；加一物种＝YAML 加一条＋跑 dotnet test。
 */

import pack from '../../../../content/ecology.yaml'

export interface Species {
  name: string
  /** 现行机制里的通名（若有） */
  alias?: string
  grade: string
  /** 蕴灵规模 / 掷定档 */
  qi: string
  /** 生境 */
  habitat: string
  /** 生态位与用途 */
  role: string
  status: '已落地' | '⬜ 待接线' | '已入册' | '⬜ 待入册'
  /** 自动分解掉落（妖兽专用——每兽 2~3 样，含概率位；含灵气从 goods 读数，不另抄） */
  drops?: BeastDrop[]
}

/** 一条分解掉落：材料 × 数量（chance＝概率位，如妖丹）。 */
export interface BeastDrop {
  /** 材料名（对应货品目录·野生原料） */
  crop: string
  units: number
  chance?: boolean
}

export const flora: Species[] = pack.flora
export const fauna: Species[] = pack.fauna
export const crops: Species[] = pack.crops
export const livestock: Species[] = pack.livestock
