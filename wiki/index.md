---
layout: home

hero:
  name: 修仙录
  text: 世界百科
  tagline: 天地是一潭沉睡的灵气，一切产出都是劳动的结果——修士是搬运工，不是水龙头。
  actions:
    - theme: brand
      text: 从天地法则读起
      link: /laws/
    - theme: alt
      text: 翻货品目录
      link: /catalog/goods

features:
  - icon: 🜂
    title: 一 · 自然生态
    details: 野草自生、游兽噬人——冷启动的活路与威胁的需求引擎。
    link: /ecosystem/
  - icon: 🜄
    title: 二 · 资源生产
    details: 灵田一年一熟、矿洞三倍出石、兽栏灵肥改土——田不自启，矿不自凝。
    link: /production/
  - icon: 🜁
    title: 三 · 专业加工
    details: 丹药合炼守恒、灵符引灵封存、器谱合造。
    link: /crafting/
  - icon: 🜃
    title: 四 · 生存与成长
    details: 三境天梯、对口来源层进与破门、知识涌现、生死与袋律。
    link: /growth/cultivation
  - icon: 🪙
    title: 五 · 流通与经济
    details: 坊市收货卖货、挂单喊价撮合——不立税（孤本书市已废·十二拍学习律）。
    link: /economy/
  - icon: ⚔️
    title: 六 · 社会组织
    details: 占有五条、附庸岁贡、决斗赌身家、三社义仓——没有村长，全部涌现。
    link: /society/
---

<QiCycleDiagram />

> 任意时刻恒等式可核：**立账之盘 == 钱包余额 + 全部载体持有 + 全部修士持有（灵气＋修为）**。
> 货品目录逐味重立（已入册 33 味 · 四艺首品俱通＋青锋剑＋皮丹＋聚灵阵＋层段丹线＋万魂幡＋妖兽肉：辟谷丹/凝元丹/固元丹/筑基丹/培元丹/九转金丹/碧穗参/垂柳芝/寒泉莲/赤阳果/紫髓芝/玉髓莲/符笔/火球符/护山阵/聚灵阵/青锋剑/万魂幡/火狐皮/蛟龙皮/妖丹/妖兽肉）· 7 诀 · 3 境 15 层 · 一地聚居——见[世界目录](/catalog/goods)。

<SystemMapDiagram />

::: tip 数据从哪来
本站是《修仙录》的**世界百科**（静态内容目录）；规则正文的唯一规格源是仓库根的
`DESIGN.md`（配套 C# 经济实验室 `QiCycle/`，`dotnet test` 就是总账）。
站内所有表格与图表共用一份数据模块（`wiki/.vitepress/theme/data/`），
镜像 DESIGN.md 附录 A/B——改规则先改 DESIGN.md 与代码，再同步这里。
:::
