<script setup lang="ts">
import { ref, computed } from 'vue'
import { goods, gradeLabel } from '../data/goods'

type Kind = 'all' | 'raw' | 'processed'

const kindFilter = ref<Kind>('all')
const familyFilter = ref('全部')
const query = ref('')

const kindOptions: { key: Kind; label: string }[] = [
  { key: 'all', label: '全部' },
  { key: 'raw', label: '原料' },
  { key: 'processed', label: '成品' },
]

const families = computed(() => [
  '全部',
  ...Array.from(new Set(goods.map(g => g.family))),
])

const rows = computed(() =>
  goods
    .filter(
      g =>
        (kindFilter.value === 'all' || g.kind === kindFilter.value) &&
        (familyFilter.value === '全部' || g.family === familyFilter.value) &&
        (!query.value || g.name.includes(query.value) || (g.origin ?? '').includes(query.value))
    )
    .sort((a, b) => b.qi - a.qi || a.grade - b.grade)
)
</script>

<template>
  <div class="gt">
    <div class="gt-controls">
      <div class="gt-seg" role="tablist">
        <button
          v-for="k in kindOptions"
          :key="k.key"
          :class="{ active: kindFilter === k.key }"
          @click="kindFilter = k.key"
        >{{ k.label }}</button>
      </div>
      <select v-model="familyFilter" class="gt-select">
        <option v-for="f in families" :key="f" :value="f">{{ f === '全部' ? '按族筛选' : f }}</option>
      </select>
      <input v-model="query" class="gt-input" placeholder="搜品种 / 产地…" />
      <span class="gt-count">{{ rows.length }} / {{ goods.length }} 种</span>
    </div>

    <div class="gt-scroll">
      <table class="gt-table">
        <thead>
          <tr>
            <th>品种</th>
            <th>族</th>
            <th>品阶</th>
            <th>单位</th>
            <th class="num">单位含灵气</th>
            <th class="num">平价（石）</th>
            <th>产地 · 语义</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="g in rows" :key="g.name" :class="{ talisman: g.family === '灵符' }">
            <td class="gt-name">
              {{ g.name }}
              <span v-if="g.kind === 'raw'" class="gt-chip raw">原料</span>
              <span v-else class="gt-chip">成品</span>
            </td>
            <td>{{ g.family }}</td>
            <td>{{ gradeLabel(g.grade) }}</td>
            <td>{{ g.unit }}</td>
            <td class="num">{{ g.qi.toLocaleString() }} 缕</td>
            <td class="num">{{ g.qi.toLocaleString() }}</td>
            <td class="gt-note">
              <em v-if="g.origin">{{ g.origin }}</em>
              <span v-if="g.note"> — {{ g.note }}</span>
            </td>
          </tr>
        </tbody>
      </table>
    </div>
    <p class="gt-foot">
      平价口径：1 灵石＝1 缕灵气（整枚结算）；成品价＝平价 × (1＋品阶溢价)，见
      <a href="/catalog/recipes">配方谱系</a>。
    </p>
  </div>
</template>

<style scoped>
.gt-controls {
  display: flex;
  flex-wrap: wrap;
  gap: 10px;
  align-items: center;
  margin-bottom: 14px;
}
.gt-seg {
  display: inline-flex;
  border: 1px solid var(--vp-c-border);
  border-radius: 8px;
  overflow: hidden;
}
.gt-seg button {
  background: transparent;
  color: var(--vp-c-text-2);
  border: none;
  padding: 5px 14px;
  cursor: pointer;
  font-size: 13px;
}
.gt-seg button + button {
  border-left: 1px solid var(--vp-c-border);
}
.gt-seg button.active {
  background: var(--vp-c-brand-soft);
  color: var(--vp-c-brand-1);
  font-weight: 600;
}
.gt-select,
.gt-input {
  background: var(--vp-c-bg-soft);
  border: 1px solid var(--vp-c-border);
  color: var(--vp-c-text-1);
  border-radius: 8px;
  padding: 5px 10px;
  font-size: 13px;
}
.gt-input {
  width: 170px;
}
.gt-count {
  color: var(--vp-c-text-3);
  font-size: 12px;
}
.gt-scroll {
  overflow-x: auto;
}
.gt-table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.92em;
}
.gt-table th {
  text-align: left;
  color: var(--vp-c-text-2);
  font-weight: 600;
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  white-space: nowrap;
}
.gt-table td {
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  color: var(--vp-c-text-1);
}
.gt-table .num {
  text-align: right;
  font-variant-numeric: tabular-nums;
}
.gt-table tr.talisman td.gt-name {
  color: var(--vp-c-brand-1);
}
.gt-name {
  font-weight: 600;
  white-space: nowrap;
}
.gt-chip {
  display: inline-block;
  font-size: 11px;
  line-height: 1;
  padding: 3px 6px;
  border-radius: 4px;
  background: var(--vp-c-brand-soft);
  color: var(--vp-c-brand-1);
  margin-left: 6px;
  vertical-align: 1px;
}
.gt-chip.raw {
  background: var(--wiki-accent-gold-soft);
  color: var(--wiki-accent-gold);
}
.gt-note {
  color: var(--vp-c-text-2);
  font-size: 0.9em;
}
.gt-note em {
  color: var(--vp-c-text-1);
  font-style: normal;
}
.gt-foot {
  margin-top: 10px;
  color: var(--vp-c-text-3);
  font-size: 12px;
}
</style>
