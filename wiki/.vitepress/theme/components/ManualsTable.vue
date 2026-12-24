<script setup lang="ts">
import { manuals } from '../data/manuals'
</script>

<template>
  <div class="mt">
    <div class="mt-scroll">
      <table>
        <thead>
          <tr>
            <th>技艺</th>
            <th>痛点（首次触发）</th>
            <th>悟出者</th>
            <th>实效</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="m in manuals" :key="m.name">
            <td class="mt-name">{{ m.name }}</td>
            <td>{{ m.pain }}</td>
            <td>{{ m.discoverer }}</td>
            <td>{{ m.effect }}</td>
          </tr>
        </tbody>
      </table>
    </div>
    <p class="mt-note">
      七诀＝一功法（吐纳）＋两阵（聚灵/护山）＋一业诀（炼器）＋两丹方（凝元/九转）＋一鬼门（鬼修诀）
      ——聚灵阵＝原灵农诀改阵（2026-12-24 拍板：增益在田不在人）。
      一技一悟；扩散靠孤本交易（一次一手）与传授（受业入册）。
    </p>
  </div>
</template>

<style scoped>
.mt-scroll {
  overflow-x: auto;
}
.mt table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.92em;
}
.mt th {
  text-align: left;
  color: var(--vp-c-text-2);
  font-weight: 600;
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  white-space: nowrap;
}
.mt td {
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  vertical-align: top;
}
.mt-name {
  color: var(--vp-c-brand-1);
  font-weight: 700;
  white-space: nowrap;
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.mt-note {
  color: var(--vp-c-text-3);
  font-size: 12.5px;
  margin: 10px 0 0;
}
</style>
