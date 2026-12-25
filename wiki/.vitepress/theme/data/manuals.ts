/**
 * 涌·一目录（七诀）——镜像 DESIGN.md「附录B·功法与技艺目录」
 * 与 QiCycle/src/Domain/Wilds/WildsRules.cs（EmergenceCatalog）。
 * 涌现机制：痛点显形、谁疼谁悟、一技一悟（首次触发后不再生）；扩散靠孤本交易/传授。
 * 聚灵阵＝原「灵农诀」改阵（2026-12-24 拍板：灵田布阵取同效，增益在田不在人）——
 * 实验室已同步（2026-12-24：EmergenceCatalog.SpiritGatherArrayManual，FarmPlot.HasSpiritGatherArray）。
 */

export interface ManualEntry {
  name: string
  /** 痛点（首次触发条件） */
  pain: string
  /** 悟出者 */
  discoverer: string
  /** 实效 */
  effect: string
}

export const manuals: ManualEntry[] = [
  {
    name: '吐纳诀',
    pain: '气满压不成修——攒满本层需求却压不动（无诀不炼的封门之疼，谁满谁疼）',
    discoverer: '世上第一个气满者本人（憋出）',
    effect: '无诀不炼的解钥——悟出即解封，下一息可掷',
  },
  {
    name: '聚灵阵',
    pain: '灵田之苦——首次丰收（一年才一熟，产出慢）',
    discoverer: '收获者本人',
    effect: '布于灵田：季长 12→8 息（年化 ×1.5）——原「灵农诀」改阵（2026-12-24 拍板：增益在田不在人，布上即生效）',
  },
  {
    name: '护山阵',
    pain: '矿上死人、灵石遗落（首次带石殒命）',
    discoverer: '持石最多的幸存者',
    effect: '守地：兽威 ×75%——任何地方可布（2026-12-24 更名通用化，原名护矿阵）',
  },
  {
    name: '炼器诀',
    pain: '人被妖兽杀（首次兽杀人）',
    discoverer: '最强幸存者',
    effect: '对兽战力 +25%（至少 +30）',
  },
  {
    name: '凝元丹方',
    pain: '练气三层卡住（将入四层需凝元丹而无丹无方——灵稻半效显形，中期无饭）',
    discoverer: '首个练气三层气满卡层者本人',
    effect: '碧穗参 1 株成凝元丹（练气 4-6 层层进每一缕灵气都须来自凝元丹）；无方不炼',
  },
  {
    name: '九转金丹方',
    pain: '筑基三层卡住（金丹门前无丹可叩）',
    discoverer: '首个到筑基三层者本人',
    effect: '赤阳果＋紫髓芝＋玉髓莲成四阶门丹九转金丹（2026-12-24 三拍入册；无方不炼——需此方在手；冲筑基三层→金丹门，每缕门需皆须九转金丹丹气）',
  },
  {
    name: '鬼修诀',
    pain: '首例摄魂（幡主杀生、怨魂入幡——幡成而无人会用的疼）',
    discoverer: '幡主本人（首例摄魂自悟）',
    effect: '入鬼修一途：化幡中魂炼气（每魂残灵 50 缕）——万魂幡已入册（2026-12-24 五拍），劫修持幡杀生摄魂首例自悟鬼修诀；幡中魂由鬼修炼化入体（不增一缕）',
  },
]
