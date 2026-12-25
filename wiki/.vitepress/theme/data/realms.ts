/**
 * 境界天梯、破境之门、灵根谱——镜像 DESIGN.md「五章·境界/大境界突破/灵根」
 * 与 QiCycle/src/Domain/Rules/（Codex / RealmGate / RealmLadder）
 * ＋ WildsRules.cs（CultivationRules：寿元上限 2026-12-25 调整——金丹 500 年、元婴 1000 年）。
 */

export interface Realm {
  name: string
  /** 墂数（境界内 0 起） */
  layers: number
  /** 每层需灵气（base，需求＝base×1.35^层） */
  base: number
  /** 小层突破成数（%） */
  chancePct: number
  /** 寿元上限（年） */
  lifespanYears: number
}

export const realms: Realm[] = [
  { name: '炼气', layers: 9, base: 160, chancePct: 92, lifespanYears: 80 },
  { name: '筑基', layers: 3, base: 1900, chancePct: 85, lifespanYears: 200 },
  { name: '金丹', layers: 3, base: 7600, chancePct: 75, lifespanYears: 500 },
]

/**
 * 未来放出境界（2026-12-25 拍板寿元）：元婴——寿元上限 1000 年。
 * 元婴境尚未入局（当前三境到金丹封顶：金丹圆满即人间至境）；层数/需气/门丹待放出时拍板。
 * 镜像 QiCycle CultivationRules.NascentSoulLifespanTicks = 12000 息。
 */
export const futureRealms: { name: string; lifespanYears: number; note: string }[] = [
  { name: '元婴', lifespanYears: 1000, note: '未来第四境（未入局）——寿元上限 1000 年；层数/需气/门丹待放出时拍板' },
]

/** 某层需求（缕）：base × 1.35^层（灵根折算另见 realms.md——需求÷倍率）。 */
export const needOf = (realm: Realm, layer: number): number =>
  Math.round(realm.base * Math.pow(1.35, layer))

/** 全梯 15 层序列（画天梯曲线用）：[{realm, layer, need}] */
export const ladderLayers = realms.flatMap(r =>
  Array.from({ length: r.layers }, (_, i) => ({ realm: r.name, layer: i, need: needOf(r, i) }))
)

export interface Gate {
  to: string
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

export const gates: Gate[] = [
  { to: '筑基', window: [22, 80], p: 60, tau: 25, attempts: 5, cooldownYears: 3, dissipatePct: 60 },
  { to: '金丹', window: [45, 140], p: 45, tau: 40, attempts: 3, cooldownYears: 5, dissipatePct: 60 },
]

export interface SpiritRoot {
  name: string
  /** 倍率（炼化需求÷倍率；炼化期÷倍率——管消化不管产出） */
  mult: number
  /** 降生权重（%） */
  weight: number
}

export const spiritRoots: SpiritRoot[] = [
  { name: '伪根', mult: 0.5, weight: 30 },
  { name: '凡品', mult: 1.0, weight: 34 },
  { name: '地品', mult: 1.5, weight: 22 },
  { name: '天品', mult: 2.2, weight: 11 },
  { name: '混沌', mult: 3.5, weight: 3 },
]

/** 三品总表（载体吸灵上限——品阶的账上实义） */
export const gradeCaps = [
  { grade: '下品', mult: '×1', plant: 1000, rice: 800, fish: 400 },
  { grade: '中品', mult: '×2', plant: 2000, rice: 1600, fish: 800 },
  { grade: '上品', mult: '×3', plant: 3000, rice: 2400, fish: 1200 },
]
