<script setup lang="ts">
// 灵气循环图（概念图——固定结构，不含会漂移的数值；规则正文见 /laws 与 /qi-cycle）
</script>

<template>
  <svg viewBox="0 0 960 430" class="qc" role="img" aria-label="灵气循环图">
    <defs>
      <marker id="qc-arrow" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="7" markerHeight="7" orient="auto-start-reverse">
        <path d="M 0 0 L 10 5 L 0 10 z" class="qc-arrowhead" />
      </marker>
    </defs>

    <!-- 天地钱包 -->
    <rect x="20" y="36" width="175" height="86" rx="10" class="qc-box qc-wallet" />
    <text x="107" y="68" class="qc-title">天地钱包</text>
    <text x="107" y="90" class="qc-sub">创世立账 · 总量恒定</text>
    <text x="107" y="108" class="qc-sub2">唯一账户 · 封闭不增</text>

    <!-- 劳动 -->
    <rect x="255" y="36" width="175" height="86" rx="10" class="qc-box" />
    <text x="342" y="66" class="qc-title">劳动引灵</text>
    <text x="342" y="88" class="qc-sub">采 · 种 · 挖 · 猎</text>
    <text x="342" y="106" class="qc-sub2">绘符（自身灵气→符）</text>

    <!-- 载体 -->
    <rect x="495" y="36" width="175" height="106" rx="10" class="qc-box" />
    <text x="582" y="66" class="qc-title">载体</text>
    <text x="582" y="88" class="qc-sub">灵草 · 灵田 · 矿藏</text>
    <text x="582" y="106" class="qc-sub">妖兽 · 符身 · 灵石</text>
    <text x="582" y="126" class="qc-sub2">只有载体能从钱包取灵</text>

    <!-- 修士 -->
    <rect x="740" y="36" width="200" height="106" rx="10" class="qc-box" />
    <text x="840" y="66" class="qc-title">修士</text>
    <text x="840" y="88" class="qc-sub">搬运工 · 不是水龙头</text>
    <text x="840" y="106" class="qc-sub">随身灵气 → 已炼修为</text>
    <text x="840" y="126" class="qc-sub2">吸收即炼化（蕴藏期）</text>

    <!-- 加工 -->
    <rect x="495" y="205" width="175" height="86" rx="10" class="qc-box qc-craft" />
    <text x="582" y="235" class="qc-title">加工</text>
    <text x="582" y="257" class="qc-sub">丹 · 器 · 笔（守恒）</text>
    <text x="582" y="275" class="qc-sub2">符（引灵封存）</text>

    <!-- 归还 -->
    <rect x="495" y="335" width="445" height="72" rx="10" class="qc-box qc-return" />
    <text x="717" y="363" class="qc-title">归还天地</text>
    <text x="717" y="385" class="qc-sub">坐化 · 破败散气 · 噬人溢出 · 用符做功 · 袋散消散</text>
    <text x="717" y="400" class="qc-sub2">全额归还钱包 · 一缕不灭</text>

    <!-- 钱包 → 劳动 -->
    <line x1="195" y1="79" x2="250" y2="79" class="qc-flow" marker-end="url(#qc-arrow)" />
    <text x="222" y="26" class="qc-label">劳动引灵</text>

    <!-- 劳动 → 载体 -->
    <line x1="430" y1="79" x2="490" y2="79" class="qc-flow" marker-end="url(#qc-arrow)" />
    <text x="460" y="26" class="qc-label">产出</text>

    <!-- 载体 → 修士（直接炼化生食） -->
    <line x1="670" y1="79" x2="735" y2="79" class="qc-flow" marker-end="url(#qc-arrow)" />
    <text x="702" y="26" class="qc-label">炼化</text>

    <!-- 载体 → 加工（合料） -->
    <line x1="582" y1="142" x2="582" y2="200" class="qc-flow" marker-end="url(#qc-arrow)" />
    <text x="592" y="176" class="qc-label">合料</text>

    <!-- 加工 → 修士（成品） -->
    <path d="M 670 240 C 740 235, 800 190, 838 145" class="qc-flow" marker-end="url(#qc-arrow)" fill="none" />
    <text x="772" y="196" class="qc-label">成品</text>

    <!-- 修士 → 归还 -->
    <line x1="840" y1="142" x2="840" y2="330" class="qc-flow" marker-end="url(#qc-arrow)" />
    <text x="850" y="250" class="qc-label">死亡结算</text>

    <!-- 归还 → 钱包（长回程） -->
    <path d="M 490 371 L 107 371 L 107 127" class="qc-return-flow" marker-end="url(#qc-arrow)" fill="none" />
    <text x="290" y="360" class="qc-label qc-return-label">全额归还 · 一缕不灭</text>

    <!-- 恒等式 -->
    <text x="300" y="245" class="qc-identity">立账之盘 == 钱包 + 载体持有</text>
    <text x="300" y="270" class="qc-identity">+ 修士持有（灵气＋修为）</text>
    <text x="300" y="295" class="qc-identity-small">（逐息可核 · 市持有与地面袋计入载体）</text>
  </svg>
</template>

<style scoped>
.qc {
  width: 100%;
  height: auto;
  color: var(--vp-c-text-1);
  font-family: var(--vp-font-family-base);
}
.qc-box {
  fill: var(--vp-c-bg-soft);
  stroke: var(--vp-c-brand-3);
  stroke-width: 1.4;
}
.qc-wallet {
  stroke: var(--wiki-accent-gold);
  stroke-width: 1.8;
}
.qc-craft {
  stroke: var(--wiki-accent-gold);
  stroke-opacity: 0.75;
}
.qc-return {
  stroke: var(--vp-c-brand-3);
  stroke-opacity: 0.6;
}
.qc-title {
  text-anchor: middle;
  font-size: 16px;
  font-weight: 700;
  fill: var(--vp-c-text-1);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.qc-wallet + .qc-title,
.qc-sub {
  text-anchor: middle;
  font-size: 11.5px;
  fill: var(--vp-c-text-2);
}
.qc-sub2 {
  text-anchor: middle;
  font-size: 10.5px;
  fill: var(--vp-c-text-3);
}
.qc-flow {
  stroke: var(--vp-c-brand-1);
  stroke-width: 1.6;
}
.qc-arrowhead {
  fill: var(--vp-c-brand-1);
}
.qc-return-flow {
  stroke: var(--wiki-accent-gold);
  stroke-opacity: 0.85;
  stroke-width: 1.6;
  stroke-dasharray: 6 4;
}
.qc-label {
  text-anchor: middle;
  font-size: 11px;
  fill: var(--vp-c-brand-1);
}
.qc-return-label {
  fill: var(--wiki-accent-gold);
}
.qc-identity {
  font-size: 14px;
  fill: var(--wiki-accent-gold);
  font-family: var(--vp-font-family-mono);
}
.qc-identity-small {
  font-size: 10.5px;
  fill: var(--vp-c-text-3);
}
</style>
