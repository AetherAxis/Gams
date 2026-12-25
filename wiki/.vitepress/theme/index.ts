import DefaultTheme from 'vitepress/theme'
import type { Theme } from 'vitepress'
import './custom.css'

import GoodsCatalog from './components/GoodsCatalog.vue'
import RecipeExplorer from './components/RecipeExplorer.vue'
import ManualsTable from './components/ManualsTable.vue'
import ParamTable from './components/ParamTable.vue'
import RealmTables from './components/RealmTables.vue'
import RealmCurve from './components/RealmCurve.vue'
import QiCurve from './components/QiCurve.vue'
import QiCycleDiagram from './components/QiCycleDiagram.vue'
import SystemMapDiagram from './components/SystemMapDiagram.vue'
import SpeciesTable from './components/SpeciesTable.vue'
import CraftPipeline from './components/CraftPipeline.vue'

export default {
  extends: DefaultTheme,
  enhanceApp: ({ app }) => {
    app.component('GoodsCatalog', GoodsCatalog)
    app.component('RecipeExplorer', RecipeExplorer)
    app.component('ManualsTable', ManualsTable)
    app.component('ParamTable', ParamTable)
    app.component('RealmTables', RealmTables)
    app.component('RealmCurve', RealmCurve)
    app.component('QiCurve', QiCurve)
    app.component('QiCycleDiagram', QiCycleDiagram)
    app.component('SystemMapDiagram', SystemMapDiagram)
    app.component('SpeciesTable', SpeciesTable)
    app.component('CraftPipeline', CraftPipeline)
  },
} satisfies Theme
