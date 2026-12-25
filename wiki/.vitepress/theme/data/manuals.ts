/**
 * 涌·一目录（七诀）——**正本是仓库根 content/manuals.yaml**（2026-12-25 二批并入：
 * 内容包＝唯一正本，QiCycle EmergenceCatalog 与本站同读一份；机制键 id 绑定涌现机制，
 * 诀名与叙事是皮——换皮一处改）。本模块只做转发。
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
