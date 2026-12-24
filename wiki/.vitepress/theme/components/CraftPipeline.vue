<script setup lang="ts">
// 四层递进管线：自然生态 → 原材料 → 专业加工（四艺）→ 加工产物（概念图，固定结构）
const crafts = [
  { name: '炼丹', material: '灵草 · 妖兽材料', output: '→ 丹药', cls: 'dan' },
  { name: '炼器', material: '矿石 · 妖兽材料', output: '→ 仙剑 法器', cls: 'qi' },
  { name: '制符', material: '符纸 · 兽皮 · 符笔', output: '→ 符箓', cls: 'fu' },
  { name: '布阵', material: '阵旗 · 阵盘 · 灵石', output: '→ 阵法', cls: 'zhen' },
]
</script>

<template>
  <div class="cp-wrap">
    <svg viewBox="0 0 760 660" class="cp" role="img" aria-label="层层递进：自然生态到加工产物">
    <defs>
      <marker id="cp-arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">
        <path d="M 0 0 L 10 5 L 0 10 z" class="cp-arrowhead" />
      </marker>
    </defs>

    <!-- ① 自然生态 -->
    <rect x="180" y="16" width="400" height="72" rx="10" class="cp-layer cp-nature" />
    <text x="380" y="44" class="cp-title">① 自然生态</text>
    <text x="380" y="68" class="cp-sub">野生灵草 · 野生妖兽</text>

    <line x1="380" y1="88" x2="380" y2="126" class="cp-flow" marker-end="url(#cp-arrow)" />
    <text x="392" y="112" class="cp-step">采集 · 猎杀（初步处理：剥皮 · 取骨 · 炮制 · 提炼）</text>

    <!-- ② 原材料 -->
    <rect x="180" y="130" width="400" height="72" rx="10" class="cp-layer cp-raw" />
    <text x="380" y="158" class="cp-title">② 原材料</text>
    <text x="380" y="182" class="cp-sub">人工培育 · 养殖 · 采集 · 开采</text>

    <line x1="380" y1="202" x2="380" y2="246" class="cp-flow" marker-end="url(#cp-arrow)" />
    <text x="392" y="226" class="cp-step">入炉 · 入坊</text>

    <!-- ③ 四艺 -->
    <text x="380" y="276" class="cp-layer-title">③ 专业加工</text>
    <g v-for="(c, i) in crafts" :key="c.name" :transform="`translate(${38 + i * 178}, 290)`">
      <rect x="0" y="0" width="160" height="86" rx="10" class="cp-craft" />
      <text x="80" y="34" class="cp-craft-title">{{ c.name }}</text>
      <text x="80" y="56" class="cp-craft-sub">{{ c.material }}</text>
      <text x="80" y="74" class="cp-craft-out">{{ c.output }}</text>
    </g>
    <line x1="118" y1="246" x2="118" y2="288" class="cp-flow" />
    <line x1="296" y1="246" x2="296" y2="288" class="cp-flow" />
    <line x1="474" y1="246" x2="474" y2="288" class="cp-flow" />
    <line x1="652" y1="246" x2="652" y2="288" class="cp-flow" />

    <line x1="380" y1="376" x2="380" y2="414" class="cp-flow" marker-end="url(#cp-arrow)" />
    <text x="392" y="400" class="cp-step">守恒合炼 / 引灵封存</text>

    <!-- ④ 产物 -->
    <rect x="110" y="418" width="540" height="72" rx="10" class="cp-layer cp-product" />
    <text x="380" y="446" class="cp-title">④ 加工产物</text>
    <text x="380" y="470" class="cp-sub">丹药 · 仙剑法器 · 符箓 · 阵法（品阶溢价 70/90/120/160%）</text>

    <!-- 账脚 -->
    <text x="380" y="536" class="cp-law">合炼守恒：产物蕴灵 ＝ 各料之和（不增一缕）</text>
    <text x="380" y="560" class="cp-law">灵符例外：符含灵气 ＝ 符身 ＋ 引灵（天地直取）</text>
    <text x="380" y="584" class="cp-law">做功归天：用符 · 运阵 · 盖房（材料成器，灵气归天）</text>
    <text x="380" y="622" class="cp-cap">附加值在形态不在灵气——生药吃下半损，丹全额可得</text>
  </svg>
  </div>
</template>

<style scoped>
.cp-wrap {
  overflow-x: auto;
}
.cp {
  width: 100%;
  min-width: 660px;
  height: auto;
  color: var(--vp-c-text-1);
}
.cp-layer {
  fill: var(--vp-c-bg-soft);
  stroke: var(--vp-c-brand-3);
  stroke-width: 1.4;
}
.cp-nature { stroke: var(--wiki-accent-gold); }
.cp-product { stroke: var(--vp-c-brand-1); }
.cp-title {
  text-anchor: middle;
  font-size: 16px;
  font-weight: 700;
  fill: var(--vp-c-text-1);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.cp-sub {
  text-anchor: middle;
  font-size: 11.5px;
  fill: var(--vp-c-text-2);
}
.cp-layer-title {
  text-anchor: middle;
  font-size: 13px;
  font-weight: 700;
  fill: var(--vp-c-text-3);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.cp-craft {
  fill: var(--vp-c-bg-soft);
  stroke: var(--vp-c-border);
  stroke-width: 1.2;
}
.cp-craft-title {
  text-anchor: middle;
  font-size: 15px;
  font-weight: 700;
  fill: var(--vp-c-brand-1);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.cp-craft-sub {
  text-anchor: middle;
  font-size: 10px;
  fill: var(--vp-c-text-2);
}
.cp-craft-out {
  text-anchor: middle;
  font-size: 10.5px;
  fill: var(--wiki-accent-gold);
}
.cp-flow {
  stroke: var(--vp-c-brand-1);
  stroke-width: 1.6;
}
.cp-arrowhead {
  fill: var(--vp-c-brand-1);
}
.cp-step {
  font-size: 10.5px;
  fill: var(--vp-c-text-3);
}
.cp-law {
  text-anchor: middle;
  font-size: 12px;
  fill: var(--vp-c-text-2);
}
.cp-cap {
  text-anchor: middle;
  font-size: 11.5px;
  fill: var(--vp-c-text-3);
}
</style>
