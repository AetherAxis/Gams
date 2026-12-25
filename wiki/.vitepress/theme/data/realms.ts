/**
 * 境界天梯、破境之门、灵根谱——**正本是仓库根 content/realms.yaml**（2026-12-25 二批并入：
 * 内容包＝唯一正本，QiCycle Codex/RealmGate/CultivationRules 与本站同读一份；
 * 境界名/层表/对口段/门参数/灵根档全是皮——换皮一处改）。本模块做字段映射＋派生计算。
 */

import pack from '../../../../content/realms.yaml'

export interface Realm {
  name: string
  /** 层数（境界内 0 起） */
  layers: number
  /** 层名（一层…九层 / 初期·中期·后期） */
  layerNames: string[]
  /** 每层需灵气（base，需求＝base×growth^层） */
  base: number
  /** 小层突破成数（%） */
  chancePct: number
  /** 寿元上限（年） */
  lifespanYears: number
}

export const realms: Realm[] = pack.realms.map((r: any) => ({
  name: r.name as string,
  layers: (r.layerNames as string[]).length,
  layerNames: r.layerNames as string[],
  base: r.base as number,
  chancePct: Math.round((r.breakChance as number) * 100),
  lifespanYears: r.lifespanYears as number,
}))

/** 未来放出境界（未入局——寿元预置；层数/需气/门丹待放出时拍板） */
export const futureRealms: { name: string; lifespanYears: number; note: string }[] = pack.futureRealms

/** 某层需求（缕）：base × growth^层（灵根折算另见 realms.md——需求÷倍率）。 */
export const needOf = (realm: Realm, layer: number): number =>
  Math.round(realm.base * Math.pow(pack.ladder.growth as number, layer))

/** 全梯序列（画天梯曲线用）：[{realm, layer, need}] */
export const ladderLayers = realms.flatMap(r =>
  Array.from({ length: r.layers }, (_, i) => ({ realm: r.name, layer: i, need: needOf(r, i) }))
)

export interface Gate {
  to: string
  /** 门丹（硬前置——门需每缕皆须） */
  pill: string
  /** 黄金窗口（岁） */
  window: [number, number]
  /** 窗口内成数 p（%） */
  p: number
  /** 窗口后衰减 τ（年） */
  tau: number
  /** 一生限次 */
  attempts: number
  /** 失败冷却（年） */
  cooldownYears: number
  /** 失败溃散（%归还天地，四成留体） */
  dissipatePct: number
}

export const gates: Gate[] = pack.realms
  .map((r: any, i: number) => ({ r, next: pack.realms[i + 1] }))
  .filter(({ r }) => !!r.gate)
  .map(({ r, next }: any) => ({
    to: next?.name ?? '',
    pill: (r.gate.pill ?? '') as string,
    window: r.gate.windowYears as [number, number],
    p: Math.round(r.gate.chance * 100),
    tau: r.gate.tauYears,
    attempts: r.gate.attempts,
    cooldownYears: r.gate.cooldownYears,
    dissipatePct: Math.round(r.gate.failDissipate * 100),
  }))

export interface SpiritRoot {
  name: string
  /** 倍率（炼化需求÷倍率；炼化期÷倍率——管消化不管产出） */
  mult: number
  /** 降生权重（%） */
  weight: number
}

export const spiritRoots: SpiritRoot[] = pack.spiritRoots

/** 三品总表（载体吸灵上限——品阶的账上实义） */
export const gradeCaps = pack.gradeCaps
