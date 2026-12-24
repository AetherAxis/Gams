<script setup lang="ts">
// 六大系统架构图——环形循环（生态→生产→加工→成长→经济→组织→生态），围绕天地账本。
// 盒子可点击跳转到对应页面。
const systems = [
  { num: '二', name: '自然生态', sub: '野草 · 游兽 · 温世节律', link: '/ecosystem/', angle: -90 },
  { num: '三', name: '资源生产', sub: '灵田 · 矿洞 · 兽栏', link: '/production/', angle: -30 },
  { num: '四', name: '专业加工', sub: '丹 · 绘符 · 百工器谱', link: '/crafting/', angle: 30 },
  { num: '五', name: '生存成长', sub: '境界 · 丹药 · 涌现 · 生死', link: '/growth/cultivation', angle: 90 },
  { num: '六', name: '流通经济', sub: '坊市 · 挂单 · 孤本 · 传授', link: '/economy/', angle: 150 },
  { num: '七', name: '社会组织', sub: '占有 · 附庸 · 决斗 · 三社', link: '/society/', angle: 210 },
]

const cx = 470
const cy = 300
const rx = 330
const ry = 205

const pos = (angle: number) => {
  const rad = (angle * Math.PI) / 180
  return { x: cx + rx * Math.cos(rad), y: cy + ry * Math.sin(rad) }
}

const boxes = systems.map(s => ({ ...s, ...pos(s.angle) }))

// 环形箭头：相邻两盒之间的弧（顺时针——物料与供养的循环方向）
const ringArrows = systems.map((s, i) => {
  const from = pos(s.angle + 14)
  const to = pos(systems[(i + 1) % systems.length].angle - 14)
  return { from, to }
})
</script>

<template>
  <svg viewBox="0 0 940 620" class="sm" role="img" aria-label="六大系统架构图">
    <defs>
      <marker id="sm-arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="6" markerHeight="6" orient="auto-start-reverse">
        <path d="M 0 0 L 10 5 L 0 10 z" class="sm-arrowhead" />
      </marker>
    </defs>

    <!-- 环形箭头 -->
    <path
      v-for="(a, i) in ringArrows"
      :key="'arrow' + i"
      :d="`M ${a.from.x} ${a.from.y} A ${rx} ${ry} 0 0 1 ${a.to.x} ${a.to.y}`"
      class="sm-ring"
      marker-end="url(#sm-arrow)"
    />

    <!-- 中心：天地法则与统一账本 -->
    <rect x="360" y="248" width="220" height="104" rx="12" class="sm-core" />
    <text x="470" y="280" class="sm-core-title">一 · 天地法则</text>
    <text x="470" y="302" class="sm-core-sub">统一账本 · 恒等式</text>
    <text x="470" y="322" class="sm-core-sub">七条铁律</text>
    <text x="470" y="342" class="sm-core-link">/laws/</text>

    <!-- 六大系统（可点击） -->
    <a v-for="b in boxes" :key="b.name" :href="b.link" :transform="`translate(${b.x}, ${b.y})`" class="sm-node">
      <rect x="-112" y="-52" width="224" height="104" rx="10" class="sm-box" />
      <text y="-16" class="sm-num">{{ b.num }}</text>
      <text y="6" class="sm-name">{{ b.name }}</text>
      <text y="28" class="sm-sub">{{ b.sub }}</text>
    </a>

    <text x="470" y="600" class="sm-caption">环＝物料与供养的循环（生态→生产→加工→成长→经济→组织→生态）；中心＝不随玩法变的天地板</text>
  </svg>
</template>

<style scoped>
.sm {
  width: 100%;
  height: auto;
  color: var(--vp-c-text-1);
}
.sm-ring {
  fill: none;
  stroke: rgba(70, 200, 165, 0.4);
  stroke-width: 1.4;
  stroke-dasharray: 5 5;
}
.sm-core {
  fill: var(--wiki-accent-gold-soft);
  stroke: var(--wiki-accent-gold);
  stroke-width: 1.8;
}
.sm-core-title {
  text-anchor: middle;
  font-size: 17px;
  font-weight: 700;
  fill: var(--wiki-accent-gold);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.sm-arrowhead {
  fill: var(--vp-c-brand-1);
}
.sm-core-sub {
  text-anchor: middle;
  font-size: 12px;
  fill: var(--vp-c-text-2);
}
.sm-core-link {
  text-anchor: middle;
  font-size: 10px;
  fill: var(--vp-c-text-3);
  font-family: var(--vp-font-family-mono);
}
.sm-node {
  cursor: pointer;
}
.sm-node .sm-box {
  fill: var(--vp-c-bg-soft);
  stroke: var(--vp-c-brand-3);
  stroke-width: 1.4;
  transition: stroke 0.2s;
}
.sm-node:hover .sm-box {
  stroke: var(--vp-c-brand-1);
}
.sm-num {
  text-anchor: middle;
  font-size: 11px;
  fill: var(--vp-c-text-3);
}
.sm-name {
  text-anchor: middle;
  font-size: 17px;
  font-weight: 700;
  fill: var(--vp-c-text-1);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.sm-sub {
  text-anchor: middle;
  font-size: 11px;
  fill: var(--vp-c-text-2);
}
.sm-caption {
  text-anchor: middle;
  font-size: 11.5px;
  fill: var(--vp-c-text-3);
}
</style>
