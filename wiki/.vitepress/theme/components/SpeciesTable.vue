<script setup lang="ts">
import { flora, fauna } from '../data/ecology'

const props = defineProps<{ kind: 'flora' | 'fauna' }>()
const rows = props.kind === 'flora' ? flora : fauna
</script>

<template>
  <div class="sp">
    <div class="sp-scroll">
      <table>
        <thead>
          <tr>
            <th>物种</th>
            <th>通名</th>
            <th>品阶</th>
            <th>蕴灵</th>
            <th>生境</th>
            <th>生态位 · 用途</th>
            <th>状态</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="s in rows" :key="s.name" :class="{ pending: s.status !== '已落地' }">
            <td class="sp-name">{{ s.name }}</td>
            <td>{{ s.alias || '—' }}</td>
            <td>{{ s.grade }}</td>
            <td>{{ s.qi }}</td>
            <td>{{ s.habitat }}</td>
            <td>{{ s.role }}</td>
            <td class="sp-status">{{ s.status }}</td>
          </tr>
        </tbody>
      </table>
    </div>
    <p class="sp-note">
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
.sp tr.pending .sp-status {
  color: var(--wiki-accent-gold);
}
.sp-note {
  color: var(--vp-c-text-3);
  font-size: 12.5px;
  margin: 10px 0 0;
}
</style>
