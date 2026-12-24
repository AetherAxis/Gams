/**
 * 自然生态 · 物种目录（野生植物 / 野兽）——命名与世界局机制对齐：
 * 「已落地」＝机制已在实验室运行（名字是百科侧的具体化）；「⬜ 待接线」＝未来内容占位
 * （拍板后须同步 DESIGN.md 附录A 与 QiCycle/GoodCatalog，再入本表）。
 */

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
  /** 自动分解掉落（妖兽专用——每兽 2~3 样，含概率位；含灵气从 goods.ts 读数，不另抄） */
  drops?: BeastDrop[]
}

/** 一条分解掉落：材料 × 数量（chance＝概率位，如妖丹）。 */
export interface BeastDrop {
  /** 材料名（对应货品目录·野生原料） */
  crop: string
  units: number
  chance?: boolean
}

export const flora: Species[] = [
  {
    name: '青芜',
    alias: '野草（通名）',
    grade: '凡品',
    qi: '一息慢吸 2 缕，蕴灵至下品上限自停',
    habitat: '旷野散生——每 24 息破土一株、至多 3 株同在（限株封顶）',
    role: '冷启动活路：凡人与低阶修士**必须野采**的第一笔进项（整株易主，不添一缕）',
    status: '已落地',
  },
  {
    name: '月见兰',
    grade: '一阶（拟）',
    qi: '待定标',
    habitat: '泽畔阴地（旷野·拟）',
    role: '阴性凝聚——未来「凝神 / 避兽」类丹方的**必选主料**候选',
    status: '⬜ 待接线',
  },
  {
    name: '赤髓藤',
    grade: '二阶（拟）',
    qi: '待定标',
    habitat: '向阳坡地（旷野·拟）',
    role: '阳性温养——未来「疗伤 / 火候」类丹方的**辅味**候选',
    status: '⬜ 待接线',
  },
]

export const fauna: Species[] = [
  {
    name: '荒狼',
    alias: '开野饿兽（通名）',
    grade: '凡品',
    qi: '蕴灵 3 缕',
    habitat: '冷启动第一息必至一头（不占游荡上限）',
    role: '冷启动野怪波：凡体血气（5 缕之力）即可毙之——蕴灵直接易主为气（饿到皮包骨，无整料可拆）',
    status: '已落地',
    drops: [],
  },
  {
    name: '火狐',
    alias: '游荡妖兽（三阶档）',
    grade: '三阶',
    qi: '蕴灵 ≈700 缕（＝掉落合计）',
    habitat: '猎林（旷野）',
    role: '猎之得**火狐皮**（240 缕）——未来高阶符符身/法器之面（对应符器放出时启用）',
    status: '已落地',
    drops: [
      { crop: '火狐皮', units: 1 },
      { crop: '妖兽血', units: 1 },
      { crop: '妖筋', units: 2 },
      { crop: '妖丹', units: 1, chance: true },
    ],
  },
  {
    name: '蛟龙',
    alias: '游荡强兽（四阶档）',
    grade: '四阶',
    qi: '蕴灵 ≈1300 缕（＝掉落合计）',
    habitat: '泽地深潭（旷野·拟）',
    role: '猎之得**蛟龙皮**（480 缕）——未来高阶符符身（对应符放出时启用）',
    status: '已落地',
    drops: [
      { crop: '蛟龙皮', units: 1 },
      { crop: '妖兽血', units: 1 },
      { crop: '妖筋', units: 4 },
      { crop: '妖丹', units: 1, chance: true },
    ],
  },
]

/* ── 培育作物（灵田所植——产出列举，照自然生态列自然产出之例；入册状态跟货品目录）── */
export const crops: Species[] = [
  {
    name: '灵稻',
    alias: '灵田第一作物',
    grade: '凡品',
    qi: '每束含灵气 100 · 株三品上限 800/1600/1200',
    habitat: '灵田（一年一熟 · 增益自钱包翻倍；鱼稻共生坑田为其进阶相）',
    role: '秋收入仓即**灵米**（束·100 缕）——练气 3 层前之食，见货品目录',
    status: '已入册',
  },
  {
    name: '碧穗参',
    alias: '一阶灵药 · 沃土',
    grade: '一阶',
    qi: '100 缕/株（底案）',
    habitat: '沃土药田（一田一味）',
    role: '凝元丹的底味——待逐味拍板入册',
    status: '⬜ 待入册',
  },
  {
    name: '垂柳芝',
    alias: '二阶灵药 · 灵泽',
    grade: '二阶',
    qi: '150 缕/朵（底案）',
    habitat: '灵泽药田（一田一味）',
    role: '固元丹的引药——待入册',
    status: '⬜ 待入册',
  },
  {
    name: '寒泉莲',
    alias: '三阶灵药 · 寒泉',
    grade: '三阶',
    qi: '200 缕/朵（底案）',
    habitat: '寒泉药田（一田一味）',
    role: '筑基丹的固基味——待入册',
    status: '⬜ 待入册',
  },
  {
    name: '赤阳果',
    alias: '四阶灵药 · 灵坡',
    grade: '四阶',
    qi: '300 缕/枚（底案）',
    habitat: '灵坡药田（一田一味）',
    role: '九转金丹主料——待入册',
    status: '⬜ 待入册',
  },
  {
    name: '紫髓芝',
    alias: '五阶灵药 · 灵谷',
    grade: '五阶',
    qi: '450 缕/株（底案）',
    habitat: '灵谷药田（一田一味）',
    role: '九转金丹主料——待入册',
    status: '⬜ 待入册',
  },
  {
    name: '玉髓莲',
    alias: '六阶灵药 · 灵潭',
    grade: '六阶',
    qi: '600 缕/朵（底案）',
    habitat: '灵潭药田（一田一味）',
    role: '九转金丹主料——待入册',
    status: '⬜ 待入册',
  },
]

/* ── 栏养灵兽（灵兽养殖页——产出列举，同培育产出之例；入册状态跟货品目录）── */
export const livestock: Species[] = [
  {
    name: '灵鱼',
    alias: '栏泽之鱼（坑田宝鱼 · 野钓鱼泽皆其来路）',
    grade: '凡品',
    qi: '三品上限 400/800/1200 缕/尾（灵鱼上限，见品阶总表）',
    habitat: '兽栏侧鱼泽（栏挂灵田侧；坑田鱼群、野钓水泽皆其来路）',
    role: '宰之得**灵鱼肉**（份·100 缕·已入册）＋鱼骨（**鱼骨＝兽骨**——根·120·1，已入册同味）',
    status: '已入册',
  },
]
