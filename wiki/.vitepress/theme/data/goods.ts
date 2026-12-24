/**
 * 货品全表（43 品种）——镜像 DESIGN.md「附录A·货品目录」与
 * QiCycle/src/Domain/Wilds/GoodsCatalog.cs。
 *
 * 维护纪律：改品种只改 DESIGN.md 附录A 与 GoodsCatalog.cs，再同步本表
 * （本表是站内唯一数据源——所有表格/图表都从这里读，不另抄一份）。
 *
 * 平价口径：1 灵石＝1 缕灵气（StoneSealedQi=1），故「单位含灵气」即「平价灵石」。
 */

export interface Good {
  /** 品种名 */
  name: string
  /** 单位（株/朵/枚/块/张/节/份/锭/瓶/根/条/粒/柄/面/把/尊/杆/支） */
  unit: string
  /** 单位含灵气（缕）＝平价灵石（1 石＝1 缕） */
  qi: number
  /** 品阶（0＝凡品；三品总表口径） */
  grade: number
  kind: 'raw' | 'processed'
  /** 族（药材/杂货/矿石/符材/兽材/丹药/灵符/仙剑/法器） */
  family: string
  /** 产地或来路（一句话） */
  origin?: string
  /** 语义/去向（一句话） */
  note?: string
}

export const goods: Good[] = [
  // ── 原料 · 药材（六品，分地而植）──
  { name: '碧穗参', unit: '株', qi: 100, grade: 1, kind: 'raw', family: '药材', origin: '青禾原（沃土）', note: '禾穗之灵——补气厚；凝元/固元/筑基丹的底味' },
  { name: '垂柳芝', unit: '朵', qi: 150, grade: 2, kind: 'raw', family: '药材', origin: '垂柳泽（灵泽）', note: '溪柳之精——性走窜；引药通脉' },
  { name: '寒泉莲', unit: '朵', qi: 200, grade: 3, kind: 'raw', family: '药材', origin: '寒泉涧（寒泉）', note: '泉眼之华——性沉降；固基锁气' },
  { name: '赤阳果', unit: '枚', qi: 300, grade: 4, kind: 'raw', family: '药材', origin: '赤阳坡（灵坡）', note: '赤阳之精——阳火温养；九转金丹主料' },
  { name: '紫髓芝', unit: '株', qi: 450, grade: 5, kind: 'raw', family: '药材', origin: '紫髓谷（灵谷）', note: '紫芝之髓——补髓益元；九转金丹主料' },
  { name: '玉髓莲', unit: '朵', qi: 600, grade: 6, kind: 'raw', family: '药材', origin: '玉髓潭（灵潭）', note: '玉髓之华——高阶好药；九转金丹主料' },
  // ── 原料 · 杂货 ──
  { name: '杂货', unit: '份', qi: 100, grade: 0, kind: 'raw', family: '杂货', origin: '各市（默认仓）', note: '余气折卖、寒门口粮与杂产' },
  // ── 原料 · 矿石（矿脉副产，炼器之料）──
  { name: '铁矿石', unit: '块', qi: 60, grade: 0, kind: 'raw', family: '矿石', origin: '石脊矿岭', note: '凡铁——铸青锋剑；万魂幡之坠' },
  { name: '灵铁矿', unit: '块', qi: 120, grade: 1, kind: 'raw', family: '矿石', origin: '石脊矿岭', note: '下阶灵矿——仙剑与法器主料' },
  { name: '赤铜矿', unit: '块', qi: 180, grade: 2, kind: 'raw', family: '矿石', origin: '石脊矿岭', note: '中阶铜矿——器身之骨' },
  { name: '玄银矿', unit: '块', qi: 300, grade: 3, kind: 'raw', family: '矿石', origin: '石脊矿岭', note: '高阶银矿——高阶器物主料' },
  { name: '星陨铁', unit: '块', qi: 600, grade: 5, kind: 'raw', family: '矿石', origin: '石脊矿岭', note: '天外之材——四阶仙剑/法器之核' },
  // ── 原料 · 符材（绘符之料）──
  { name: '符纸', unit: '张', qi: 50, grade: 0, kind: 'raw', family: '符材', origin: '青禾原/紫髓谷/云集坊', note: '纸符之身——储能装置的空容器（一阶符身）' },
  { name: '灵竹', unit: '节', qi: 100, grade: 1, kind: 'raw', family: '符材', origin: '垂柳泽/玉髓潭', note: '竹节蕴灵——法器用料（混元伞）' },
  { name: '朱砂', unit: '份', qi: 120, grade: 2, kind: 'raw', family: '符材', origin: '赤阳坡/玉髓潭', note: '镇邪之砂——玄光镜/混元伞/符笔用料' },
  { name: '灵墨', unit: '锭', qi: 150, grade: 2, kind: 'raw', family: '符材', origin: '寒泉涧/紫髓谷/云集坊', note: '锭墨蕴灵——符笔用料' },
  // ── 原料 · 兽材（猎兽所得）──
  { name: '妖兽皮', unit: '张', qi: 150, grade: 1, kind: 'raw', family: '兽材', origin: '松风猎林', note: '皮张即符身——护身符（二阶）；混元伞用料' },
  { name: '兽骨', unit: '根', qi: 120, grade: 1, kind: 'raw', family: '兽材', origin: '松风猎林', note: '缚妖索/镇魂铃/万魂幡用料' },
  { name: '妖兽血', unit: '瓶', qi: 100, grade: 1, kind: 'raw', family: '兽材', origin: '松风猎林', note: '血引——符笔用料' },
  { name: '妖筋', unit: '条', qi: 180, grade: 2, kind: 'raw', family: '兽材', origin: '松风猎林', note: '缚妖索/符笔/万魂幡用料' },
  { name: '火狐皮', unit: '张', qi: 240, grade: 3, kind: 'raw', family: '兽材', origin: '松风猎林', note: '狐皮即符身——天雷符（四阶）；万魂幡之面' },
  { name: '蛟龙皮', unit: '张', qi: 480, grade: 4, kind: 'raw', family: '兽材', origin: '松风猎林', note: '蛟皮即符身——破煞符（三阶）' },
  { name: '妖丹', unit: '枚', qi: 600, grade: 5, kind: 'raw', family: '兽材', origin: '松风猎林', note: '兽之精核——诛仙剑/乾坤鼎/万魂幡之核' },
  // ── 成品 · 丹药（按方合炼·守恒）──
  { name: '凝元丹', unit: '粒', qi: 100, grade: 1, kind: 'processed', family: '丹药', origin: '丹房按方合炼', note: '练气中期的饭（一味碧穗参）' },
  { name: '固元丹', unit: '粒', qi: 250, grade: 2, kind: 'processed', family: '丹药', origin: '丹房按方合炼', note: '练气后期的饭（二味）' },
  { name: '筑基丹', unit: '粒', qi: 450, grade: 3, kind: 'processed', family: '丹药', origin: '丹房按方合炼', note: '闯筑基之门的三阶门丹（三味）' },
  { name: '九转金丹', unit: '粒', qi: 1350, grade: 4, kind: 'processed', family: '丹药', origin: '丹房按方合炼', note: '闯金丹之门的四阶门丹（三味高阶）' },
  // ── 成品 · 灵符（绘符引灵·储能消耗品）──
  { name: '聚灵符', unit: '张', qi: 900, grade: 1, kind: 'processed', family: '灵符', origin: '绘符（符纸＋引灵 850）', note: '聚灵入纸——用符做功归天，不是被吸收的' },
  { name: '护身符', unit: '张', qi: 1200, grade: 2, kind: 'processed', family: '灵符', origin: '绘符（妖兽皮＋引灵 1050）', note: '挡兽袭/挡劫——符身报废灵气归天' },
  { name: '破煞符', unit: '张', qi: 1800, grade: 3, kind: 'processed', family: '灵符', origin: '绘符（蛟龙皮＋引灵 1320）', note: '破兽煞邪祟——做功归天' },
  { name: '天雷符', unit: '张', qi: 2400, grade: 4, kind: 'processed', family: '灵符', origin: '绘符（火狐皮＋引灵 2160）', note: '轰击重创——做功归天' },
  // ── 成品 · 仙剑（合炼守恒）──
  { name: '青锋剑', unit: '柄', qi: 600, grade: 1, kind: 'processed', family: '仙剑', origin: '器坊合造', note: '铁矿石十块铸成' },
  { name: '流光剑', unit: '柄', qi: 1200, grade: 2, kind: 'processed', family: '仙剑', origin: '器坊合造', note: '灵铁七块＋赤铜二块' },
  { name: '太虚仙剑', unit: '柄', qi: 2400, grade: 3, kind: 'processed', family: '仙剑', origin: '器坊合造', note: '玄银三块＋赤铜五块＋灵铁五块' },
  { name: '诛仙剑', unit: '柄', qi: 4800, grade: 4, kind: 'processed', family: '仙剑', origin: '器坊合造', note: '星陨铁二块＋玄银五块＋妖丹一枚＋赤铜五块＋灵铁五块' },
  // ── 成品 · 法器（合炼守恒）──
  { name: '护心镜', unit: '面', qi: 600, grade: 1, kind: 'processed', family: '法器', origin: '器坊合造', note: '赤铜二＋灵铁二' },
  { name: '缚妖索', unit: '条', qi: 900, grade: 2, kind: 'processed', family: '法器', origin: '器坊合造', note: '妖筋一＋兽骨六' },
  { name: '镇魂铃', unit: '枚', qi: 1200, grade: 2, kind: 'processed', family: '法器', origin: '器坊合造', note: '玄银二＋兽骨五' },
  { name: '玄光镜', unit: '面', qi: 1500, grade: 3, kind: 'processed', family: '法器', origin: '器坊合造', note: '玄银三＋朱砂五' },
  { name: '混元伞', unit: '把', qi: 1800, grade: 3, kind: 'processed', family: '法器', origin: '器坊合造', note: '妖兽皮四＋灵竹六＋朱砂五' },
  { name: '乾坤鼎', unit: '尊', qi: 3000, grade: 4, kind: 'processed', family: '法器', origin: '器坊合造', note: '星陨铁一＋玄银三＋妖丹一＋赤铜五' },
  { name: '万魂幡', unit: '杆', qi: 2400, grade: 4, kind: 'processed', family: '法器', origin: '器坊合造（鬼修本命）', note: '妖丹一＋火狐皮二＋兽骨四＋妖筋四＋铁矿石二——摄魂载体' },
  // ── 成品 · 符笔（合炼守恒·工具）──
  { name: '符笔', unit: '支', qi: 550, grade: 1, kind: 'processed', family: '符材', origin: '器坊合造', note: '灵墨/朱砂/妖筋/妖兽血各一——耐 24 画，磨废归天；笔认主，主亡笔灭' },
]

export const goodOf = (name: string): Good | undefined => goods.find(g => g.name === name)

export const qiFor = (name: string, units: number): number => {
  const g = goodOf(name)
  return g ? g.qi * units : 0
}

/** 品阶徽标文案 */
export const gradeLabel = (grade: number): string =>
  grade <= 0 ? '凡品' : `${grade} 阶`
