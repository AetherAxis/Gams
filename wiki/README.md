# 修仙录 · 世界百科

《修仙录》的静态世界百科——VitePress 构建。

## 本地预览

```bash
cd wiki
npm install        # 首次
npm run dev        # 开发热更
npm run build      # 产出静态站（.vitepress/dist/）
npm run preview    # 本机预览构建产物
```

## 目录结构

- `index.md`：首页
- `laws.md` · `qi-cycle.md`：天地法则与灵气循环
- `ecosystem/`：自然生态（地理、植物、动物）
- `production/`：资源生产（灵植、灵兽、矿脉）
- `crafting/`：专业加工（炼丹、炼器、制符、布阵）
- `growth/`：生存与成长（修炼、境界、技艺涌现、生死）
- `economy/`：流通与经济（坊市、挂单、知识与技艺）
- `society/`：社会组织（占有、附庸、决斗、三社）
- `catalog/`：世界目录（货品、功法与技艺、境界、参数）

站内表格与图表均由 `content/` 内容包与 `.vitepress/theme/data/` 读取。
