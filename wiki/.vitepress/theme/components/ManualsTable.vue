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
      上表为空＝正典状态（2026-12-25 十一/十二拍诀谱清空）：世上没有「可传授的知识」，
      一切技能都是学习律（失败 N 次才会）——孤本/传授/书市概念作废。
      原七诀各归处见本页「空册留档」。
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
