<script setup lang="ts">
// 境界天梯曲线：15 层需求（对数轴）——数据来自 realms.ts，不另存数。
import { ladderLayers, realms } from '../data/realms'

const W = 780
const H = 340
const ML = 64
const MR = 16
const MT = 24
const MB = 74

const x = (i: number) => ML + (i * (W - ML - MR)) / (ladderLayers.length - 1)
const logY = (need: number) => Math.log10(need)
const minLog = Math.log10(150)
const maxLog = Math.log10(15000)
const y = (need: number) => MT + ((maxLog - logY(need)) / (maxLog - minLog)) * (H - MT - MB)

const points = ladderLayers.map((l, i) => ({ ...l, i, px: x(i), py: y(l.need) }))

const groups = realms.map(r => {
  const seg = points.filter(p => p.realm === r.name)
  return { name: r.name, seg, path: seg.map(p => `${p.px},${p.py}`).join(' ') }
})

const yTicks = [100, 1000, 10000].map(v => ({ v, py: y(v), label: v >= 1000 ? `${v / 1000}千` : `${v}` }))

// 境界段色：走 CSS 变量（类驱动——属性值里 var() 无效），双主题各自定义 --chart-*
const realmClass: Record<string, string> = {
  炼气: 'qi',
  筑基: 'zhu',
  金丹: 'jin',
}

// 三段背景带
const bands = groups.map(g => ({
  name: g.name,
  cls: realmClass[g.name],
  x1: g.seg[0].px - 14,
  x2: g.seg[g.seg.length - 1].px + 14,
}))

const xLabel = (p: { realm: string; layer: number }) =>
  (p.realm === '炼气' ? '炼' : p.realm === '筑基' ? '筑' : '金') + (p.layer + 1)
</script>

<template>
  <figure class="rc">
    <svg :viewBox="`0 0 ${W} ${H}`" role="img" aria-label="境界天梯曲线（对数轴）">
      <!-- 背景带 -->
      <rect
        v-for="b in bands"
        :key="b.name"
        :class="`rc-band rc-band-${b.cls}`"
        :x="b.x1"
        :y="MT"
        :width="b.x2 - b.x1"
        :height="H - MT - MB"
      />

      <!-- 网格与 y 轴 -->
      <line v-for="t in yTicks" :key="'grid' + t.v" :x1="ML" :x2="W - MR" :y1="t.py" :y2="t.py" class="rc-grid" />
      <text v-for="t in yTicks" :key="'yt' + t.v" :x="ML - 8" :y="t.py + 4" class="rc-tick">{{ t.label }}缕</text>
      <line :x1="ML" :x2="W - MR" :y1="H - MB" :y2="H - MB" class="rc-axis" />

      <!-- 曲线 -->
      <polyline
        v-for="g in groups"
        :key="g.name"
        :class="`rc-line rc-line-${realmClass[g.name]}`"
        :points="g.path"
      />

      <!-- 数据点 -->
      <circle
        v-for="p in points"
        :key="'pt' + p.i"
        :class="`rc-dot rc-dot-${realmClass[p.realm]}`"
        :cx="p.px"
        :cy="p.py"
        r="4"
      />
      <!-- 关键数值标注（每境末层） -->
      <text
        v-for="g in groups"
        :key="'lbl' + g.name"
        :x="g.seg[g.seg.length - 1].px - 4"
        :y="g.seg[g.seg.length - 1].py - 10"
        class="rc-value"
        text-anchor="end"
      >{{ g.seg[g.seg.length - 1].need.toLocaleString() }} 缕</text>

      <!-- x 轴标签 -->
      <text v-for="p in points" :key="'xl' + p.i" :x="p.px" :y="H - MB + 18" class="rc-x">{{ xLabel(p) }}</text>

      <!-- 境界段名 -->
      <text v-for="b in bands" :key="'bn' + b.name" :x="(b.x1 + b.x2) / 2" :y="H - MB + 40" class="rc-realm">{{ b.name }}</text>

      <text :x="ML" :y="H - 14" class="rc-cap">纵轴＝每层需灵气（对数刻度，base×1.35^层）——金字塔：底层吃少人多、顶层吃多人稀</text>
    </svg>
  </figure>
</template>

<style scoped>
.rc {
  margin: 16px 0;
}
.rc svg {
  width: 100%;
  height: auto;
}
.rc-grid {
  stroke: var(--vp-c-border);
  stroke-dasharray: 3 5;
  stroke-width: 0.8;
}
.rc-band {
  fill-opacity: 0.06;
}
.rc-band-qi { fill: var(--chart-qi); }
.rc-band-zhu { fill: var(--chart-zhu); }
.rc-band-jin { fill: var(--chart-jin); }
.rc-line {
  fill: none;
  stroke-width: 2.2;
}
.rc-line-qi { stroke: var(--chart-qi); }
.rc-line-zhu { stroke: var(--chart-zhu); }
.rc-line-jin { stroke: var(--chart-jin); }
.rc-dot-qi { fill: var(--chart-qi); }
.rc-dot-zhu { fill: var(--chart-zhu); }
.rc-dot-jin { fill: var(--chart-jin); }
.rc-axis {
  stroke: var(--vp-c-border);
  stroke-width: 1;
}
.rc-tick {
  text-anchor: end;
  font-size: 10px;
  fill: var(--vp-c-text-3);
}
.rc-x {
  text-anchor: middle;
  font-size: 10px;
  fill: var(--vp-c-text-3);
}
.rc-realm {
  text-anchor: middle;
  font-size: 13px;
  font-weight: 700;
  fill: var(--vp-c-text-2);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.rc-value {
  font-size: 11px;
  fill: var(--vp-c-text-2);
}
.rc-cap {
  font-size: 11px;
  fill: var(--vp-c-text-3);
}
</style>
