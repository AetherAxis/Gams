/**
 * 货品目录数据——**正本是仓库根 content/goods.yaml**（2026-12-25 架构拍板：内容包＝唯一正本，
 * QiCycle GoodCatalog 与本站同读一份 YAML）。本模块只做转发＋派生查询；
 * 加一味＝YAML 加一条＋跑 dotnet test；拍板流水与字段说明见 YAML 头注（只此一份）。
 */

import pack from '../../../../content/goods.yaml'

export interface Good {
  name: string
  unit: string
  qi: number
  grade: number
  kind: 'raw' | 'processed'
  family: string
  origin?: string
  note?: string
  source?: 'wild' | 'manmade'
  craft?: 'alchemy' | 'artifact' | 'talisman' | 'formation'
  /** 丹药角色（2026-12-25 七拍）：gate＝门丹（闯大境界）·stage＝层丹（小层层进）·ration＝口粮丹
   *  ·ignition＝开脉丹（踏修行路）·supplement＝补气丹（绘符配丹·补自身灵气） */
  pillRole?: 'gate' | 'stage' | 'ration' | 'ignition' | 'supplement'
}

/** 目录表 37 味——content/goods.yaml 全量在册（凡可卖者皆入货品目录）。 */
export const goods: Good[] = pack.goods

export const goodOf = (name: string): Good | undefined => goods.find(g => g.name === name)

export const qiFor = (name: string, units: number): number => {
  const g = goodOf(name)
  return g ? g.qi * units : 0
}

/** 品阶徽标文案 */
export const gradeLabel = (grade: number): string =>
  grade <= 0 ? '凡品' : `${grade} 阶`
