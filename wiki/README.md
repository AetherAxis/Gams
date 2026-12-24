# 修仙录 · 世界百科（wiki/）

《修仙录》的静态内容目录网站——VitePress 构建。

## 本地跑

```bash
cd wiki
npm install        # 首次
npm run dev        # 开发热更（浏览器打开提示的地址）
npm run build      # 产出静态站（.vitepress/dist/）
npm run preview    # 本机预览构建产物
```

## 结构

```
wiki/
  index.md                    首页（灵气循环图 + 系统架构图）
  laws.md  qi-cycle.md        总纲
  ecosystem/                  一 · 自然生态（geography/flora/fauna）
  production/                 二 · 资源生产（plant/beast/mine）
  crafting/                   三 · 专业加工（alchemy/artifact/talisman/formation）
  growth/                     四 · 生存与成长（四子页）
  economy/                    五 · 流通与经济（market/orders/knowledge）
  society/                    六 · 社会组织（possession/vassal/duel/guilds）
  catalog/                    世界目录：货品（1→3 闭环，含配方）/功法/境界/地点/参数
  .vitepress/config.ts        导航、侧栏、本地搜索
  .vitepress/theme/custom.css 日/夜双主题（宣纸 × 墨玉）
  .vitepress/theme/data/      ★ 站内唯一数据源（镜像 DESIGN.md 附录A/B）
  .vitepress/theme/components/ 交互组件（表格/图表都从 data/ 读数）
```

## 维护纪律（数据不双轨）

- 站内所有表格与图表共用 `theme/data/` 一份数据模块——**不另抄一份**。
- 数据模块镜像 `DESIGN.md` 附录A/B 与 `QiCycle/`（C# 目录是计算真源）：
  **改规则先改 DESIGN.md 与 C#，再同步本站数据模块**，然后 `npm run build` 复核。
- 页面正文是百科口径的摘要（「是什么」）；规则正文的「为什么」与判例日志
  仍以 `DESIGN.md` 为唯一规格源，本站只链接不复制。
