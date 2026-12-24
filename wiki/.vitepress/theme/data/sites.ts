/**
 * 九地禀赋（世界局 D 组）——镜像 DESIGN.md「二章·世界局当下口径」
 * 与 QiCycle/src/Application/Sim/WildsSteadySim.cs（地点注册表）。
 * 一地一业不是锁——禀赋只是天地给的底子，人能做什么仍由规则与劳动决定。
 */

export interface Site {
  name: string
  /** 禀赋（生态位） */
  endowment: string
  /** 主业 */
  industry: string
  /** 田肥（%） */
  farmYieldPct: number
  /** 矿丰（%，空＝无矿） */
  mineYieldPct?: number
  /** 聚落互保（%） */
  settlementAidPct: number
  /** 超载兽压（+%） */
  beastPressurePct: number
  /** 人口承载（人） */
  capacity: number
  note?: string
}

export const sites: Site[] = [
  { name: '青禾原', endowment: '沃土', industry: '碧穗参田 ×9', farmYieldPct: 125, settlementAidPct: 45, beastPressurePct: 50, capacity: 14, note: '一阶药主产区；亦采符纸' },
  { name: '垂柳泽', endowment: '灵泽', industry: '垂柳芝田 ×7', farmYieldPct: 110, settlementAidPct: 45, beastPressurePct: 50, capacity: 8, note: '二阶药；亦采灵竹' },
  { name: '寒泉涧', endowment: '寒泉', industry: '寒泉莲田 ×7', farmYieldPct: 100, settlementAidPct: 45, beastPressurePct: 50, capacity: 9, note: '三阶药；亦采灵墨' },
  { name: '赤阳坡', endowment: '灵坡', industry: '赤阳果田 ×2', farmYieldPct: 100, settlementAidPct: 45, beastPressurePct: 50, capacity: 8, note: '四阶药；亦采朱砂' },
  { name: '紫髓谷', endowment: '灵谷', industry: '紫髓芝田 ×2', farmYieldPct: 100, settlementAidPct: 45, beastPressurePct: 50, capacity: 8, note: '五阶药；亦采符纸/灵墨' },
  { name: '玉髓潭', endowment: '灵潭', industry: '玉髓莲田 ×2', farmYieldPct: 100, settlementAidPct: 50, beastPressurePct: 50, capacity: 8, note: '六阶药；亦采灵竹/朱砂' },
  { name: '石脊矿岭', endowment: '矿脉', industry: '灵矿洞 ×6＋器坊 ×2', farmYieldPct: 0, mineYieldPct: 150, settlementAidPct: 50, beastPressurePct: 60, capacity: 11, note: '矿丰 150% 且每采衰 1%（下限 25%）；矿石五品轮出' },
  { name: '松风猎林', endowment: '兽林', industry: '猎户 ×4＋器坊 ×2＋兽栏＋鬼修一席', farmYieldPct: 0, settlementAidPct: 35, beastPressurePct: 60, capacity: 8, note: '兽材七品轮出；野草丰（吸灵 3 缕/息）' },
  { name: '云集坊', endowment: '市肆', industry: '常设坊市＋丹房＋劫修 2 席', farmYieldPct: 0, settlementAidPct: 65, beastPressurePct: 40, capacity: 8, note: '贸易与炼制中枢；亦采符纸/灵墨' },
]
