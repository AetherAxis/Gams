import { defineConfig } from 'vitepress'

const nav = [
  { text: '首页', link: '/' },
  { text: '天地法则', link: '/laws/' },
  { text: '灵气循环', link: '/qi-cycle/' },
  { text: '货品目录', link: '/catalog/goods' },
  { text: '配方谱系', link: '/catalog/recipes' },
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
      { text: '二 · 自然生态', link: '/ecosystem/' },
      { text: '三 · 资源生产', link: '/production/' },
      { text: '四 · 专业加工', link: '/crafting/' },
      { text: '五 · 修炼与丹药', link: '/growth/cultivation' },
      { text: '五 · 境界之门与灵根', link: '/growth/breakthrough' },
      { text: '五 · 知识涌现', link: '/growth/emergence' },
      { text: '五 · 生死', link: '/growth/life-death' },
      { text: '六 · 流通与经济', link: '/economy/' },
      { text: '七 · 社会组织', link: '/society/' },
    ],
  },
  {
    text: '世界目录',
    items: [
      { text: '货品全表', link: '/catalog/goods' },
      { text: '配方谱系', link: '/catalog/recipes' },
      { text: '功法与技艺', link: '/catalog/manuals' },
      { text: '境界与灵根', link: '/catalog/realms' },
      { text: '地点与禀赋', link: '/catalog/sites' },
      { text: '参数索引', link: '/catalog/params' },
    ],
  },
]

export default defineConfig({
  title: '修仙录 · 世界百科',
  description: '《修仙录》世界设定百科——天地法则、灵气循环、货品目录、配方谱系、境界天梯',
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
