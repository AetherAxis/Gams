<script setup lang="ts">
import { realms, futureRealms, gates, spiritRoots, gradeCaps } from '../data/realms'
import { needOf } from '../data/realms'
</script>

<template>
  <div class="rt">
    <h3>境界天梯</h3>
    <table>
      <thead>
        <tr>
          <th>境界</th><th>层数</th><th>每层需灵气（base）</th><th>末层需求</th><th>小层成数</th><th>寿元上限</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="r in realms" :key="r.name">
          <td class="rt-realm">{{ r.name }}</td>
          <td>{{ r.layers }} 层</td>
          <td>{{ r.base.toLocaleString() }} 缕（×1.35^层）</td>
          <td>{{ needOf(r, r.layers - 1).toLocaleString() }} 缕</td>
          <td>{{ r.chancePct }}%</td>
          <td>{{ r.lifespanYears }} 年</td>
        </tr>
      </tbody>
    </table>
    <p class="rt-note">金丹圆满即人间至境——再无门可破，寿尽坐化是唯一出口。需求＝base×1.35^层 ÷ 灵根倍率（资质决定消化速度，一缕不生不灭）。</p>
    <p v-for="f in futureRealms" :key="f.name" class="rt-note"><strong>未来放出 · {{ f.name }}：</strong>{{ f.note }}（寿元上限 {{ f.lifespanYears }} 年）。</p>

    <h3>大境界之门</h3>
    <table>
      <thead>
        <tr>
          <th>破门</th><th>黄金窗口（岁）</th><th>窗口内成数</th><th>衰减 τ</th><th>一生限次</th><th>失败冷却</th><th>失败溃散</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="g in gates" :key="g.to">
          <td class="rt-realm">→{{ g.to }}</td>
          <td>{{ g.window[0] }}–{{ g.window[1] }}</td>
          <td>{{ g.p }}%</td>
          <td>{{ g.tau }} 年</td>
          <td>{{ g.attempts }} 次</td>
          <td>{{ g.cooldownYears }} 年</td>
          <td>{{ g.dissipatePct }}% 归天（四成留体）</td>
        </tr>
      </tbody>
    </table>
    <p class="rt-note">突破必须吃对口门丹气顶满门需（硬前置）；服丹蕴藏闭关（一年）化毕掷门，破败六成溃散＋对口门丹气同额销记（余四成留身）。窗口外成数：p×exp(−(age−w1)/τ)。</p>

    <h3>灵根谱（降生掷定 · 一生不移）</h3>
    <table>
      <thead>
        <tr><th>灵根</th><th>倍率</th><th>降生权重</th></tr>
      </thead>
      <tbody>
        <tr v-for="r in spiritRoots" :key="r.name">
          <td class="rt-realm">{{ r.name }}</td>
          <td>×{{ r.mult }}</td>
          <td>{{ r.weight }}%</td>
        </tr>
      </tbody>
    </table>
    <p class="rt-note">倍率只贴一面：需求端÷倍率（同样的收成换更多修为），吸收端不贴（不叠乘）。炼化期也÷倍率（至少一息）。</p>

    <h3>三品总表（载体吸灵上限）</h3>
    <table>
      <thead>
        <tr><th>品阶</th><th>倍数</th><th>灵植/妖兽上限</th><th>灵稻上限</th><th>灵鱼上限</th></tr>
      </thead>
      <tbody>
        <tr v-for="c in gradeCaps" :key="c.grade">
          <td class="rt-realm">{{ c.grade }}</td>
          <td>{{ c.mult }}</td>
          <td>{{ c.plant }} 缕</td>
          <td>{{ c.rice }} 缕</td>
          <td>{{ c.fish }} 缕</td>
        </tr>
      </tbody>
    </table>
    <p class="rt-note">品阶的账上实义＝载体吸灵上限（每株/每头更「饱」）。灵石不设品阶——每枚恒含灵气 1，钱要成色恒定。</p>
  </div>
</template>

<style scoped>
.rt h3 {
  margin: 28px 0 10px;
  padding-bottom: 6px;
  border-bottom: 1px solid var(--vp-c-border);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.rt table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.92em;
  overflow-x: auto;
  display: table;
}
.rt th {
  text-align: left;
  color: var(--vp-c-text-2);
  font-weight: 600;
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  white-space: nowrap;
}
.rt td {
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
}
.rt-realm {
  color: var(--vp-c-brand-1);
  font-weight: 700;
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.rt-note {
  color: var(--vp-c-text-3);
  font-size: 12.5px;
  margin: 8px 0 0;
}
</style>
