import { resolve, dirname } from 'node:path'
import { fileURLToPath } from 'node:url'
import { load as parseYaml } from 'js-yaml'
import { defineConfig } from 'vitepress'

/** 仓库根（content/ 内容包所在——wiki 之外的一级） */
const repoRoot = resolve(dirname(fileURLToPath(import.meta.url)), '../..')

/**
 * 内容包 YAML → ESM 插件（2026-12-25 架构拍板）：content/*.yaml＝货品/配方/物种唯一正本，
 * 本站直接 import（data/*.ts 转发）——改 YAML 即热更，不再手工镜像。
 */
const contentYaml = {
  name: 'content-pack-yaml',
  transform(code: string, id: string) {
    if (!id.endsWith('.yaml') || !id.includes('/content/')) return null
    return { code: `export default ${JSON.stringify(parseYaml(code))}`, map: { mappings: '' } }
  },
}

const nav = [
  { text: '首页', link: '/' },
  { text: '天地法则', link: '/laws/' },
  { text: '灵气循环', link: '/qi-cycle/' },
  { text: '货品目录', link: '/catalog/goods' },
]

const sidebar = [
  {
    text: '总纲',
    items: [
      { text: '天地法则', link: '/laws/' },
      { text: '灵气循环', link: '/qi-cycle/' },
    ],
  },
  {
    text: '六大系统',
    items: [
      {
        text: '一 · 自然生态',
        link: '/ecosystem/',
        collapsed: false,
        items: [
          { text: '1.1 地理环境', link: '/ecosystem/geography' },
          { text: '1.2 自然植物生态', link: '/ecosystem/flora' },
          { text: '1.3 自然动物生态', link: '/ecosystem/fauna' },
        ],
      },
      {
        text: '二 · 资源生产',
        link: '/production/',
        collapsed: false,
        items: [
          { text: '2.1 灵植培育', link: '/production/plant' },
          { text: '2.2 灵兽养殖', link: '/production/beast' },
          { text: '2.3 矿脉采掘', link: '/production/mine' },
        ],
      },
      {
        text: '三 · 专业加工',
        link: '/crafting/',
        collapsed: false,
        items: [
          { text: '3.1 炼丹', link: '/crafting/alchemy' },
          { text: '3.2 炼器', link: '/crafting/artifact' },
          { text: '3.3 制符', link: '/crafting/talisman' },
          { text: '3.4 布阵', link: '/crafting/formation' },
        ],
      },
      {
        text: '四 · 生存与成长',
        collapsed: false,
        items: [
          { text: '4.1 修炼与丹药', link: '/growth/cultivation' },
          { text: '4.2 境界之门与灵根', link: '/growth/breakthrough' },
          { text: '4.3 知识涌现', link: '/growth/emergence' },
          { text: '4.4 生死', link: '/growth/life-death' },
        ],
      },
      {
        text: '五 · 流通与经济',
        link: '/economy/',
        collapsed: false,
        items: [
          { text: '5.1 坊市经营', link: '/economy/market' },
          { text: '5.2 挂单撮合', link: '/economy/orders' },
          { text: '5.3 知识与技艺', link: '/economy/knowledge' },
        ],
      },
      {
        text: '六 · 社会组织',
        link: '/society/',
        collapsed: false,
        items: [
          { text: '6.1 占有与名分', link: '/society/possession' },
          { text: '6.2 附庸制', link: '/society/vassal' },
          { text: '6.3 决斗', link: '/society/duel' },
          { text: '6.4 三社义仓', link: '/society/guilds' },
        ],
      },
    ],
  },
  {
    text: '世界目录',
    items: [
      { text: '货品目录（1→3 闭环）', link: '/catalog/goods' },
      { text: '功法与技艺', link: '/catalog/manuals' },
      { text: '境界与灵根', link: '/catalog/realms' },
      { text: '参数索引', link: '/catalog/params' },
      { text: '命名规范', link: '/catalog/naming' },
    ],
  },
]

export default defineConfig({
  srcExclude: ['README.md'],
  vite: {
    plugins: [contentYaml as never],
    server: { fs: { allow: [repoRoot] } },
  },
  title: '修仙录 · 世界百科',
  description: '《修仙录》世界设定百科——天地法则、灵气循环、货品目录（1→3 闭环）、境界天梯',
  head: [
    ['meta', { name: 'theme-color', content: '#0e1216' }],
    ['link', { rel: 'icon', type: 'image/svg+xml', href: '/favicon.svg' }],
  ],
  themeConfig: {
    siteTitle: '修仙录 · 世界百科',
    nav,
    sidebar,
    outline: { level: [2, 3], label: '本页导航' },
    docFooter: { prevPage: '上一页', nextPage: '下一页' },
    returnToTopLabel: '回到顶部',
    sidebarMenuLabel: '目录',
    darkModeSwitchLabel: '日/夜主题',
    lightModeSwitchTitle: '切换到宣纸（日间）',
    darkModeSwitchTitle: '切换到墨玉（夜间）',
    externalLinkIcon: false,
    lastUpdated: { text: '最后更新' },
    search: {
      provider: 'local',
      options: {
        translations: {
          button: { buttonText: '搜索', buttonAriaLabel: '搜索' },
          modal: {
            noResultsText: '无法找到相关结果',
            resetButtonTitle: '清除查询条件',
            footer: { selectText: '选择', navigateText: '切换', closeText: '关闭' },
          },
        },
      },
    },
  },
})
