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
  status: '已落地' | '⬜ 待接线'
}

export const flora: Species[] = [
  {
    name: '青芜',
    alias: '野草（通名）',
    grade: '凡品',
    qi: '一息慢吸 2 缕，蕴灵至下品上限自停',
    habitat: '荒野散生——每 24 息破土一株、至多 3 株同在（限株封顶）',
    role: '冷启动活路：凡人与低阶修士**必须野采**的第一笔进项（整株易主，不添一缕）',
    status: '已落地',
  },
  {
    name: '月见兰',
    grade: '一阶（拟）',
    qi: '待定标',
    habitat: '泽畔阴地（拟）',
    role: '阴性凝聚——未来「凝神 / 避兽」类丹方的**必选主料**候选',
    status: '⬜ 待接线',
  },
  {
    name: '赤髓藤',
    grade: '二阶（拟）',
    qi: '待定标',
    habitat: '向阳坡地（拟）',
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
    role: '冷启动野怪波：凡体血气（5 缕之力）即可毙之——世界的第一笔战利品',
    status: '已落地',
  },
  {
    name: '火狐',
    alias: '游荡妖兽（三阶档）',
    grade: '三阶',
    qi: '游荡档掷定（温世 20~40 缕）',
    habitat: '松风猎林',
    role: '猎之得**火狐皮**（240 缕）——天雷符符身、万魂幡之面',
    status: '已落地',
  },
  {
    name: '蛟龙',
    alias: '游荡强兽（四阶档）',
    grade: '四阶',
    qi: '冲头鸟档掷定（80~240 缕）',
    habitat: '泽地深潭（拟）',
    role: '猎之得**蛟龙皮**（480 缕）——破煞符符身',
    status: '已落地',
  },
]
