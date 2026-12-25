/**
 * 参数索引——镜像 DESIGN.md「附录C·参数索引」（数值以各章正文为准，本表是找位置的索引）。
 */

export interface ParamRow {
  name: string
  value: string
  location: string
}

export interface ParamGroup {
  group: string
  rows: ParamRow[]
}

export const paramGroups: ParamGroup[] = [
  {
    group: '荒野与修士',
    rows: [
      { name: '野草（破土节律 / 限株 / 吸灵）', value: '24 息一株 / 3 株 / 2 缕·息', location: 'Wilds/WildsRules.cs' },
      { name: '游兽（节律 / 上限 / 蕴灵 / 饱食冷却）', value: '40 息 / 2 头 / 20~120 缕 / 30 息', location: 'Wilds/WildsRules.cs' },
      { name: '温世档 Mild（节律 / 蕴灵 / 冷却）', value: '120 息 / 20~40 缕 / 90 息', location: 'Wilds/WildsRules.cs' },
      { name: '冲头鸟兽蕴灵（直冲田最多者）', value: '80~240 缕', location: 'Wilds/WildsRules.cs' },
      { name: '凡体血气', value: '5 缕', location: 'Wilds/WildsRules.cs' },
      { name: '地理环境（矿丰 / 矿衰 / 洞容——统一收在 1.1 地理环境）', value: '150% / 每采衰 1%（下限 25%）/ 2 份', location: 'Wilds/WildsRules.cs（WildsSiteRules·实验室口径）' },
      { name: '储物袋消散倒计时', value: '12 息（实时口径约 6 分钟）', location: 'Wilds/WildsWorld.cs（DeathBagCountdown）' },
      { name: '生药转化率', value: '50%（余缕吃时散归天）', location: 'Wilds/WildsRules.cs（CultivationRules）' },
      { name: '药力炼化期', value: '丹 12 息全额 · 生药 24 息半额 · 兽躯 24 息全额（皆÷灵根倍率）', location: '同上' },
      { name: '层段折扣', value: '每差一段 ×50%', location: '同上' },
      { name: '万魂幡（每魂残灵）', value: '50 缕（幡身四阶 2400 缕·价 6240 石）', location: 'Wilds/WildsRules.cs（SoulRules）' },
      { name: '境界表 / 双门 / 灵根谱 / 三品上限 / 寿元上限', value: '炼气 9 层 base160 · 筑基 3 层 1900 · 金丹 3 层 7600；寿元上限 80/200/500 年（元婴 1000 年·未来放出未入局）', location: 'Domain/Rules/（Codex / RealmGate / RealmLadder）· WildsRules.cs（CultivationRules 寿元）' },
    ],
  },
  {
    group: '产业与市',
    rows: [
      { name: '灵田（季长 / 同田株数 / 种苗上限）', value: '12 息 / 3 株 / 1000 缕（三品 1000/2000/3000）', location: 'Wilds/FarmRules.cs' },
      { name: '聚灵阵季长', value: '12→8 息（年化 ×1.5）', location: 'Wilds/FarmRules.cs（SkilledSeasonTicks·2026-12-24 实验室已同步改阵：FarmPlot.HasSpiritGatherArray）' },
      { name: '矿洞（季长 / 洞容 / 矿种 / 增益）', value: '12 息 / 2 份 / 100 石 / ×2（三倍产出）', location: 'Wilds/StoneMine.cs（MineRules）' },
      { name: '灵石含灵', value: '1 枚＝1 缕（StoneSealedQi=1，整枚结算）', location: 'Wilds/WildsWorld.cs' },
      { name: '兽栏（吸灵 / 灵肥 / 栏容；单域标准档）', value: '6 缕/头·息 / 2 缕/头·息 / 4 头（世界局用温养档：2 / 1 / 4 头·钱包底线 2000 缕）', location: 'Farming/BeastPen.cs（BeastPenRules.Standard / Pastoral）' },
      { name: '改土费用', value: '下→中 1000 缕 · 中→上 2000 缕（上品封顶）', location: 'Wilds/FarmPlot.cs（FarmRules）' },
      { name: '占有制（夺田冷却 / 佃分成）', value: '12 息 / 佃五主五', location: 'Wilds/WildsRules.cs（LandRules）' },
      { name: '岁首夺田门槛', value: '实力 ≥120%（两成）即可夺', location: '领域层（一条一测）' },
      { name: '附庸（岁贡 / 免贡线 / 互保）', value: '身家一成 / 10 石 / 三成实力', location: 'Wilds/WildsRules.cs（VassalRules）' },
      { name: '丹溢价', value: '统一 50%', location: 'Wilds/WildsRules.cs（AlchemyRules）' },
      { name: '器符品阶溢价', value: '70 / 90 / 120 / 160%', location: 'Wilds/CraftCatalog.cs' },
      { name: '绘符律（锁灵 / 笔耐 / 钱包留底）', value: '12 息 / 24 画（磨废 180 缕归天）/ 3000 缕', location: 'Wilds/CraftCatalog.cs（TalismanRules）' },
      { name: '坊市仓容', value: '每品种 1500 缕 · 寄售合计 12000 缕', location: 'Wilds/WildsRules.cs（ChiefMarket）' },
    ],
  },
  {
    group: '世界局调参（代理层）',
    rows: [
      { name: '劫修掷骰', value: '每劫修每息 0.5%', location: 'Application/Sim/WildsSteadySim.cs' },
      { name: '灵石在册上限', value: '120000 枚（MoneySupplyTarget）', location: '同上' },
      { name: '孤本锚价 / 传授学费', value: '1000 石 / 500 石', location: '同上' },
      { name: '席位', value: '6 矿工 · 4 猎户 · 4 丹师 · 4 器师 · 2 劫修 · 29 灵农 · 33 散修（农 19 · 渔 7 · 矿 3 · 猎 2 · 百工 2）', location: '同上' },
      { name: '天地立账之盘', value: '600000 缕（Pool，活气周转与在册灵石封灵分立）', location: '同上' },
      { name: '三社门槛 / 会费 / 悬赏', value: '成员 ≥6（猎队 ≥4）· 持诀 · 总石 ≥800 起；农社/百工 ≥3000 石纳费 · 猎队 ≥200 石；除妖悬赏 100 石/头', location: '同上' },
    ],
  },
]
