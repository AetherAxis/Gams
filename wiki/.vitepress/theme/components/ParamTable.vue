<script setup lang="ts">
import { paramGroups } from '../data/params'
</script>

<template>
  <div class="pt">
    <section v-for="g in paramGroups" :key="g.group" class="pt-group">
      <h3>{{ g.group }}</h3>
      <div class="pt-scroll">
        <table>
          <thead>
            <tr>
              <th>常量</th>
              <th>数值</th>
              <th>代码位置</th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="r in g.rows" :key="r.name">
              <td>{{ r.name }}</td>
              <td class="pt-val">{{ r.value }}</td>
              <td><code>{{ r.location }}</code></td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>
    <p class="pt-note">数值以各章正文为准（DESIGN.md 是唯一规格源）；本表是改代码时找位置的索引——调参后回实验室跑局复核。</p>
  </div>
</template>

<style scoped>
.pt-group h3 {
  margin: 28px 0 10px;
  padding-bottom: 6px;
  border-bottom: 1px solid var(--vp-c-border);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.pt-scroll {
  overflow-x: auto;
}
.pt table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.9em;
}
.pt th {
  text-align: left;
  color: var(--vp-c-text-2);
  font-weight: 600;
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  white-space: nowrap;
}
.pt td {
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  vertical-align: top;
}
.pt-val {
  white-space: nowrap;
}
.pt code {
  font-size: 0.85em;
  color: var(--vp-c-brand-1);
  background: var(--vp-c-bg-soft);
  padding: 2px 6px;
  border-radius: 4px;
}
.pt-note {
  color: var(--vp-c-text-3);
  font-size: 12.5px;
  margin: 14px 0 0;
}
</style>
