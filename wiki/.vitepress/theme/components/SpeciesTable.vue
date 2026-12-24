<script setup lang="ts">
import { flora, fauna, crops, livestock, type BeastDrop } from '../data/ecology'
import { goodOf } from '../data/goods'

const props = defineProps<{ kind: 'flora' | 'fauna' | 'crop' | 'livestock' }>()
const rows =
  props.kind === 'flora' ? flora : props.kind === 'fauna' ? fauna : props.kind === 'crop' ? crops : livestock

/** 行内 **粗体** 渲染——转义后安全放行 <strong> */
const mdInline = (s: string): string =>
  s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>')

const qiOf = (d: BeastDrop): number => (goodOf(d.crop)?.qi ?? 0) * d.units
const totalOf = (drops?: BeastDrop[]): number =>
  (drops ?? []).filter(d => !d.chance).reduce((sum, d) => sum + qiOf(d), 0)
/** 未入册的材料（未来放出）不计缕——如实标示，不算 0 */
const dropLabel = (d: BeastDrop): string => {
  const g = goodOf(d.crop)
  return g ? `${g.qi * d.units} 缕` : '未入册'
}
</script>

<template>
  <div class="sp">
    <div class="sp-scroll">
      <table>
        <thead>
          <tr>
            <th>{{ kind === 'crop' ? '作物' : '物种' }}</th>
            <th>通名</th>
            <th>品阶</th>
            <th>蕴灵</th>
            <th>{{ kind === 'livestock' ? '栏 · 生境' : '生境' }}</th>
            <th v-if="kind === 'fauna'">自动分解</th>
            <th>{{ kind === 'flora' || kind === 'fauna' ? '生态位 · 用途' : '产出 · 用途' }}</th>
            <th>状态</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="s in rows" :key="s.name" :class="{ pending: s.status !== '已落地' && s.status !== '已入册' }">
            <td class="sp-name">{{ s.name }}</td>
            <td>{{ s.alias || '—' }}</td>
            <td>{{ s.grade }}</td>
            <td>{{ s.qi }}</td>
            <td>{{ s.habitat }}</td>
            <td v-if="kind === 'fauna'" class="sp-drops">
              <template v-if="s.drops && s.drops.length">
                <div v-for="d in s.drops" :key="d.crop" :class="{ 'sp-chance': d.chance }">
                  {{ d.crop }}×{{ d.units }}<small>（{{ dropLabel(d) }}{{ d.chance ? ' · 概率' : '' }}）</small>
                </div>
                <div class="sp-total">合计 {{ totalOf(s.drops) }} 缕（＝{{ totalOf(s.drops) }} 石）</div>
              </template>
              <template v-else>—（饿兽无料）</template>
            </td>
            <td v-html="mdInline(s.role)"></td>
            <td class="sp-status">{{ s.status }}</td>
          </tr>
        </tbody>
      </table>
    </div>
    <p v-if="kind === 'crop' || kind === 'livestock'" class="sp-note">
      「已入册」＝已入货品目录（逐味拍板入册）；「⬜ 待入册」＝设计底案——
      拍板后先补 DESIGN.md 附录A 与 QiCycle/GoodCatalog，再入货品目录与本表。
    </p>
    <p v-else class="sp-note">
      「已落地」＝机制已在实验室运行（名字是百科侧的具体化）；「⬜ 待接线」＝占位候选——
      拍板后同步 DESIGN.md 附录A 与 QiCycle/GoodCatalog，再入本表。
    </p>
  </div>
</template>

<style scoped>
.sp-scroll {
  overflow-x: auto;
}
.sp table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.9em;
}
.sp th {
  text-align: left;
  color: var(--vp-c-text-2);
  font-weight: 600;
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  white-space: nowrap;
}
.sp td {
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  vertical-align: top;
}
.sp-name {
  color: var(--vp-c-brand-1);
  font-weight: 700;
  white-space: nowrap;
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.sp tr.pending .sp-name {
  color: var(--wiki-accent-gold);
}
.sp-status {
  white-space: nowrap;
  color: var(--vp-c-text-3);
}
.sp-drops {
  color: var(--vp-c-brand-1);
  font-size: 0.88em;
  white-space: nowrap;
}
.sp-drops small {
  color: var(--vp-c-text-3);
  font-size: 0.85em;
}
.sp-drops .sp-chance {
  color: var(--wiki-accent-gold);
}
.sp-total {
  margin-top: 4px;
  padding-top: 4px;
  border-top: 1px dashed var(--vp-c-border);
  color: var(--vp-c-text-2);
  font-variant-numeric: tabular-nums;
}
.sp tr.pending .sp-status {
  color: var(--wiki-accent-gold);
}
.sp-note {
  color: var(--vp-c-text-3);
  font-size: 12.5px;
  margin: 10px 0 0;
}
</style>
