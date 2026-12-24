<script setup lang="ts">
import { sites } from '../data/sites'
</script>

<template>
  <div class="st">
    <div class="st-scroll">
      <table>
        <thead>
          <tr>
            <th>地点</th>
            <th>禀赋</th>
            <th>主业</th>
            <th>田肥</th>
            <th>矿丰</th>
            <th>聚落互保</th>
            <th>超载兽压</th>
            <th>承载</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="s in sites" :key="s.name">
            <td class="st-name">{{ s.name }}</td>
            <td>{{ s.endowment }}</td>
            <td class="st-ind">{{ s.industry }}<small v-if="s.note"> — {{ s.note }}</small></td>
            <td class="num">{{ s.farmYieldPct ? s.farmYieldPct + '%' : '—' }}</td>
            <td class="num">{{ s.mineYieldPct ? s.mineYieldPct + '%' : '—' }}</td>
            <td class="num">{{ s.settlementAidPct }}%</td>
            <td class="num">+{{ s.beastPressurePct }}%</td>
            <td class="num">{{ s.capacity }}</td>
          </tr>
        </tbody>
      </table>
    </div>
    <p class="st-note">
      一地一业不是锁——禀赋只是天地给的底子，人能做什么仍由规则与劳动决定。
      矿脉每采衰 1%（下限 25%）；人口超载则兽压加身。
    </p>
  </div>
</template>

<style scoped>
.st-scroll {
  overflow-x: auto;
}
.st table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.9em;
}
.st th {
  text-align: left;
  color: var(--vp-c-text-2);
  font-weight: 600;
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  white-space: nowrap;
}
.st td {
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
}
.st .num {
  text-align: right;
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
}
.st-name {
  color: var(--vp-c-brand-1);
  font-weight: 700;
  white-space: nowrap;
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.st-ind small {
  color: var(--vp-c-text-3);
}
.st-note {
  color: var(--vp-c-text-3);
  font-size: 12.5px;
  margin: 10px 0 0;
}
</style>
