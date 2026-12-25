/** 内容包 YAML 模块声明（content/*.yaml 经 config.ts 的 Vite 插件转为 ESM 默认导出）。 */
declare module '*.yaml' {
  const value: any
  export default value
}
