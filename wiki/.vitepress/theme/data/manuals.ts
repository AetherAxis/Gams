/**
 * 涌·一目录——**正本是仓库根 content/manuals.yaml**（2026-12-25 二批并入：内容包＝唯一正本，
 * QiCycle EmergenceCatalog 与本站同读一份）。2026-12-25 十一/十二拍诀谱清空：空册＝正典状态
 * （世上没有「可传授的知识」——一切技能皆学习律）。本模块只做转发。
 */

import pack from '../../../../content/manuals.yaml'

export interface ManualEntry {
  name: string
  /** 痛点（首次触发条件） */
  pain: string
  /** 悟出者 */
  discoverer: string
  /** 实效 */
  effect: string
}

export const manuals: ManualEntry[] = pack.manuals
