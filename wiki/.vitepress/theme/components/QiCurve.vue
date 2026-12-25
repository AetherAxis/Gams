<script setup lang="ts">
// 气走势（累计炼化入体，线性轴）——「逐层小口攒、破门一笔兑现」：
// 层进按层需求逐口吃进气（cum＝Σ层需求），末层闯门时门丹一笔整存（cum 跳＝前境末层需求，
// 门需每缕皆须门丹）。线性轴下三段折线的斜率肉眼跳档——跨一个大境界，气上一个量级。
// 数据全部自 realms.ts/goods.ts 派生（不另存数）；纵轴为凡品灵根口径（灵根折算前）。
import { ladderLayers, realms, gates } from '../data/realms'
import { qiFor } from '../data/goods'

const W = 780
const H = 390
const ML = 64
const MR = 16
const MT = 30
const MB = 84
const MAXY = 56000

type Node = { key: string; xLabel: string; cum: number; realm: string; isGate: boolean }

// 节点序列：每层（cum 累加层需求）＋门（cum 跳前境末层需求——门丹笔）
const nodes: Node[] = []
let cum = 0
realms.forEach((r, ri) => {
  const layers = ladderLayers.filter(l => l.realm === r.name)
  layers.forEach((l, li) => {
    cum += l.need
    nodes.push({ key: `${r.name}-${li}`, xLabel: layerTag(r.name, li), cum, realm: r.name, isGate: false })
  })
  if (ri < realms.length - 1) {
    // 门笔（八拍·一粒开门）：末层需求（普通灵气攒满）＋一粒门丹蕴灵——破门整笔炼入修为
    const pillQi = qiFor(gates[ri]?.pill ?? '', 1) || 0
    cum += layers[layers.length - 1].need + pillQi
    nodes.push({ key: `gate-${ri}`, xLabel: '门', cum, realm: realms[ri + 1].name, isGate: true })
  }
})

function layerTag(realmName: string, li: number): string {
  const r = realms.find(x => x.name === realmName)!
  const ln = r.layerNames[li] ?? `${li + 1}层`
  return realmName === '炼气' ? ln.replace('层', '') : ln.replace('期', '')
}

// x 布局：层宽 1、门宽 0.55（跳变段视觉近垂直）
const units = nodes.map(n => (n.isGate ? 0.55 : 1))
const totalUnits = units.reduce((a, b) => a + b, 0)
const prefix: number[] = [0]
units.forEach(u => prefix.push(prefix[prefix.length - 1] + u))
const pxOf = (i: number) => ML + (prefix[i] / totalUnits) * (W - ML - MR)
const pyOf = (c: number) => MT + (1 - c / MAXY) * (H - MT - MB)

const pt = (n: Node, i: number) => ({ ...n, i, px: pxOf(i), py: pyOf(n.cum) })
const points = nodes.map(pt)

// 三境段（门节点归下一段起点——门是「跨入下一境」的跳变）
const segs = realms.map(r => ({
  name: r.name,
  seg: points.filter(p => p.realm === r.name),
}))
const realmClass: Record<string, string> = { 炼气: 'qi', 筑基: 'zhu', 金丹: 'jin' }

// 两笔门丹跳升（前段末 → 门节点）：虚线陡升＋标注
// 门笔（2026-12-25 八拍·门丹一粒开门）：末层需求＋一粒门丹蕴灵——破门整笔炼入修为（气陡升）
const jumps = gates.map((g) => {
  const gi = points.findIndex(p => p.isGate && p.realm === g.to)
  const from = points[gi - 1]                       // 前境末层点
  const to = points[gi]!                            // 门节点（cum 已含 need＋一粒）
  const pillQi = qiFor(g.pill, 1)
  return { from, to, pill: g.pill, strands: to.cum - from.cum, pillQi }
})

// 背景带（按段节点范围）
const bands = segs.map(s => ({
  name: s.name,
  cls: realmClass[s.name],
  x1: s.seg[0].px - 12,
  x2: s.seg[s.seg.length - 1].px + 12,
}))

const yTicks = [0, 10000, 20000, 30000, 40000, 50000].map(v => ({
  v,
  py: pyOf(v),
  label: v === 0 ? '0' : `${v / 10000}万`,
}))
</script>

<template>
  <figure class="qc">
    <svg :viewBox="`0 0 ${W} ${H}`" role="img" aria-label="气的走势——累计炼化入体（线性轴）">
      <!-- 背景带 -->
      <rect
        v-for="b in bands" :key="b.name" :class="`qc-band qc-band-${b.cls}`"
        :x="b.x1" :y="MT" :width="b.x2 - b.x1" :height="H - MT - MB"
      />

      <!-- 网格与 y 轴 -->
      <line v-for="t in yTicks" :key="'g' + t.v" :x1="ML" :x2="W - MR" :y1="t.py" :y2="t.py" class="qc-grid" />
      <text v-for="t in yTicks" :key="'t' + t.v" :x="ML - 8" :y="t.py + 4" class="qc-tick">{{ t.label }}缕</text>
      <line :x1="ML" :x2="W - MR" :y1="H - MB" :y2="H - MB" class="qc-axis" />

      <!-- 门丹跳升：虚线陡升段＋竖直落线＋标注 -->
      <g v-for="j in jumps" :key="'j' + j.pill">
        <line :x1="j.from.px" :y1="j.from.py" :x2="j.to.px" :y2="j.to.py" class="qc-jump" />
        <line :x1="j.to.px" :y1="j.to.py" :x2="j.to.px" :y2="H - MB" class="qc-gate-line" />
        <text :x="j.to.px + 8" :y="j.to.py - 8" class="qc-gate-label">
          +{{ j.strands.toLocaleString() }} 缕（末层需求＋{{ j.pill }}×1 开门）
        </text>
      </g>

      <!-- 三境段折线 -->
      <polyline
        v-for="s in segs" :key="s.name" :class="`qc-line qc-line-${realmClass[s.name]}`"
        :points="s.seg.map(p => `${p.px},${p.py}`).join(' ')"
      />

      <!-- 数据点：层＝圆点，门＝方块 -->
      <template v-for="p in points" :key="p.key">
        <circle v-if="!p.isGate" :class="`qc-dot qc-dot-${realmClass[p.realm]}`" :cx="p.px" :cy="p.py" r="3.5" />
        <rect v-else :class="`qc-gate-dot`" :x="p.px - 4.5" :y="p.py - 4.5" width="9" height="9" />
      </template>

      <!-- 境末累计标注 -->
      <text
        v-for="s in segs" :key="'lbl' + s.name"
        :x="s.seg[s.seg.length - 1].px - 2" :y="s.seg[s.seg.length - 1].py - 10"
        class="qc-value" text-anchor="end"
      >{{ s.seg[s.seg.length - 1].cum.toLocaleString() }} 缕</text>

      <!-- x 轴标签 -->
      <text v-for="p in points" :key="'x' + p.key" :x="p.px" :y="H - MB + 18" :class="p.isGate ? 'qc-x qc-x-gate' : 'qc-x'" text-anchor="middle">{{ p.xLabel }}</text>
      <!-- 境界段名 -->
      <text v-for="b in bands" :key="'b' + b.name" :x="(b.x1 + b.x2) / 2" :y="H - MB + 42" class="qc-realm" text-anchor="middle">{{ b.name }}</text>

      <text :x="ML" :y="H - 12" class="qc-cap">
        纵轴＝累计炼化入体的灵气（缕·线性·凡品口径）——层进逐口攒（层丹批量）、破门一粒开门＋末层需求整笔兑现：跳一次门，上一个量级
      </text>
    </svg>
  </figure>
</template>

<style scoped>
.qc { margin: 16px 0; }
.qc svg { width: 100%; height: auto; }
.qc-grid { stroke: var(--vp-c-border); stroke-dasharray: 3 5; stroke-width: 0.8; }
.qc-band { fill-opacity: 0.06; }
.qc-band-qi { fill: var(--chart-qi); }
.qc-band-zhu { fill: var(--chart-zhu); }
.qc-band-jin { fill: var(--chart-jin); }
.qc-line { fill: none; stroke-width: 2.4; }
.qc-line-qi { stroke: var(--chart-qi); }
.qc-line-zhu { stroke: var(--chart-zhu); }
.qc-line-jin { stroke: var(--chart-jin); }
.qc-dot-qi { fill: var(--chart-qi); }
.qc-dot-zhu { fill: var(--chart-zhu); }
.qc-dot-jin { fill: var(--chart-jin); }
.qc-jump {
  stroke: var(--vp-c-text-3);
  stroke-width: 1.6;
  stroke-dasharray: 4 4;
}
.qc-gate-line {
  stroke: var(--vp-c-text-3);
  stroke-width: 0.8;
  stroke-dasharray: 2 6;
}
.qc-gate-dot { fill: var(--vp-c-text-1); }
.qc-gate-label {
  font-size: 11px;
  font-weight: 700;
  fill: var(--vp-c-text-1);
}
.qc-axis { stroke: var(--vp-c-border); stroke-width: 1; }
.qc-tick { text-anchor: end; font-size: 10px; fill: var(--vp-c-text-3); }
.qc-x { text-anchor: middle; font-size: 10px; fill: var(--vp-c-text-3); }
.qc-x-gate { font-weight: 700; fill: var(--vp-c-text-1); }
.qc-realm {
  text-anchor: middle; font-size: 13px; font-weight: 700; fill: var(--vp-c-text-2);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.qc-value { font-size: 11px; font-weight: 600; fill: var(--vp-c-text-2); }
.qc-cap { font-size: 11px; fill: var(--vp-c-text-3); }
</style>
