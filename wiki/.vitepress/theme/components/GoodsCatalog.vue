<script setup lang="ts">
import { ref, computed, watch, onMounted } from 'vue'
import { goods, gradeLabel, type Good } from '../data/goods'
import {
  pillRecipes,
  craftRecipes,
  inputQiOf,
  talismanSplit,
  craftPriceOf,
  pillPriceOf,
  feeOf,
  markupPercent,
  type PillRecipe,
  type Recipe,
} from '../data/recipes'

const query = ref('')

const match = (g: Good) =>
  !query.value || g.name.includes(query.value) || (g.origin ?? '').includes(query.value) || (g.note ?? '').includes(query.value)

const wild = computed(() => goods.filter(g => g.kind === 'raw' && g.source === 'wild' && match(g)))
const manmade = computed(() => goods.filter(g => g.kind === 'raw' && (g.source === 'manmade' || !g.source) && match(g)))

const productOf = (name: string) => goods.find(g => g.name === name)!

const pills = computed(() =>
  pillRecipes.filter(r => match(productOf(r.product))).map(r => ({ r, g: productOf(r.product), price: pillPriceOf(r), fee: feeOf(r) }))
)
const talismans = computed(() =>
  craftRecipes.filter(r => r.kind === 'talisman' && match(productOf(r.product)))
    .map(r => ({ r, g: productOf(r.product), split: talismanSplit(r), price: craftPriceOf(r), fee: feeOf(r) }))
)
// 器与笔（craft=artifact——炼器面）；阵材/阵法（craft=formation——布阵面，2026-12-24 拍板分家）
const artifacts = computed(() =>
  craftRecipes.filter(r => r.kind === 'craft' && productOf(r.product).craft !== 'formation' && match(productOf(r.product)))
    .map(r => ({ r, g: productOf(r.product), price: craftPriceOf(r), fee: feeOf(r) }))
)
const formations = computed(() =>
  craftRecipes.filter(r => r.kind === 'craft' && productOf(r.product).craft === 'formation' && match(productOf(r.product)))
    .map(r => ({ r, g: productOf(r.product), price: craftPriceOf(r), fee: feeOf(r) }))
)

const qiOf = (crop: string, units: number) => {
  const g = goods.find(x => x.name === crop)
  return g ? g.qi * units : 0
}

/** 丹药角色（七拍「丹药那里给备注清楚，门丹还是层丹」＋十拍开脉丹＋绘符再拍补气丹）：门丹＝闯大境界、层丹＝小层层进、口粮丹＝低段对口、开脉丹＝踏入修行路、补气丹＝补自身灵气（配绘符） */
const roleLabel = (role?: string) =>
  role === 'gate' ? '门丹' : role === 'stage' ? '层丹' : role === 'ration' ? '口粮丹' : role === 'ignition' ? '开脉丹' : role === 'supplement' ? '补气丹' : ''

// ── tab 分组（2026-12-25 拍板：目录不平铺，tab 切换；默认「全部」＝原全链通读）──
type TabKey = 'all' | 'wild' | 'manmade' | 'pill' | 'artifact' | 'talisman' | 'formation'
const active = ref<TabKey>('all')

const tabs = computed(() => [
  { key: 'all' as TabKey, label: '全部', n: wild.value.length + manmade.value.length + pills.value.length + artifacts.value.length + talismans.value.length + formations.value.length },
  { key: 'wild' as TabKey, label: '野生', n: wild.value.length },
  { key: 'manmade' as TabKey, label: '人工', n: manmade.value.length },
  { key: 'pill' as TabKey, label: '丹药', n: pills.value.length },
  { key: 'artifact' as TabKey, label: '器物', n: artifacts.value.length },
  { key: 'talisman' as TabKey, label: '符箓', n: talismans.value.length },
  { key: 'formation' as TabKey, label: '阵法', n: formations.value.length },
])

// URL hash 记住当前 tab（#tab-formation 之类——刷新/分享不丢；replaceState 不污染后退历史）
const TAB_KEYS: TabKey[] = ['all', 'wild', 'manmade', 'pill', 'artifact', 'talisman', 'formation']
onMounted(() => {
  const h = location.hash.replace(/^#/, '')
  if (h.startsWith('tab-') && TAB_KEYS.includes(h.slice(4) as TabKey)) active.value = h.slice(4) as TabKey
})
watch(active, k => history.replaceState(null, '', `#tab-${k}`))
// 搜索天然跨组：输入即回「全部」看全部命中；也可点 tab 在单组内过滤
watch(query, q => { if (q && active.value !== 'all') active.value = 'all' })
</script>

<template>
  <div class="gc">
    <p v-if="goods.length === 0" class="gc-empty">
      目录暂无货品。
    </p>

    <template v-else>
    <div class="gc-bar">
      <div class="gc-tabs" role="tablist" aria-label="货品分组">
        <button v-for="t in tabs" :key="t.key" class="gc-tab" :class="{ on: active === t.key }"
          role="tab" :aria-selected="active === t.key" @click="active = t.key">
          {{ t.label }}<small>{{ t.n }}</small>
        </button>
      </div>
      <input v-model="query" class="gc-input" placeholder="搜品种 / 产地 / 用途…" />
    </div>

    <!-- 原料 · 野生（一 · 自然生态） -->
    <section v-show="active === 'all' || active === 'wild'" class="gc-sec">
      <h3>原料 · 野生 <span class="gc-ch">一 · 自然生态</span><span class="gc-n">{{ wild.length }} 种</span></h3>
      <div class="gc-scroll">
        <table>
          <thead><tr><th>品种</th><th>品阶</th><th>单位</th><th class="num">单位含灵气</th><th>来路 · 语义</th></tr></thead>
          <tbody>
            <tr v-for="g in wild" :key="g.name">
              <td class="gc-name">{{ g.name }}</td>
              <td>{{ gradeLabel(g.grade) }}</td>
              <td>{{ g.unit }}</td>
              <td class="num">{{ g.qi }}</td>
              <td class="gc-note"><em v-if="g.origin">{{ g.origin }}</em><span v-if="g.note"> — {{ g.note }}</span></td>
            </tr>
          </tbody>
        </table>
      </div>
      <p class="gc-side">野采 / 猎获（<b>杀兽即自动分解</b>，具名兽每兽 2~5 样）所得——同种同时至多 <b>3</b> 株/头在野，物种轮流出没（见 <a href="/ecosystem/flora">1.2 植物生态</a> · <a href="/ecosystem/fauna">1.3 动物生态</a>）。</p>
    </section>

    <!-- 原料 · 人工（二 · 资源生产） -->
    <section v-show="active === 'all' || active === 'manmade'" class="gc-sec">
      <h3>原料 · 人工 <span class="gc-ch">二 · 资源生产</span><span class="gc-n">{{ manmade.length }} 种</span></h3>
      <div class="gc-scroll">
        <table>
          <thead><tr><th>品种</th><th>品阶</th><th>单位</th><th class="num">单位含灵气</th><th>来路 · 语义</th></tr></thead>
          <tbody>
            <tr v-for="g in manmade" :key="g.name">
              <td class="gc-name">{{ g.name }}</td>
              <td>{{ gradeLabel(g.grade) }}</td>
              <td>{{ g.unit }}</td>
              <td class="num">{{ g.qi }}</td>
              <td class="gc-note"><em v-if="g.origin">{{ g.origin }}</em><span v-if="g.note"> — {{ g.note }}</span></td>
            </tr>
          </tbody>
        </table>
      </div>
      <p class="gc-side">培育（<a href="/production/plant">2.1 灵植培育</a>）· 宰取（<a href="/production/beast">2.2 灵兽养殖</a>）· 开采（<a href="/production/mine">2.3 矿脉采掘</a>）——产出只归劳动。</p>
    </section>

    <!-- 成品 · 丹药 -->
    <section v-show="active === 'all' || active === 'pill'" class="gc-sec">
      <h3>成品 · 丹药 <span class="gc-ch">3.1 炼丹</span><span class="gc-n">{{ pills.length }} 种 · 溢价 50%</span></h3>
      <div class="gc-scroll">
        <table>
          <thead><tr><th>品种</th><th>品阶</th><th>角色</th><th>组成（各料含灵气）</th><th class="num">含灵气</th><th class="num">丹价（石）</th><th class="num">工费</th></tr></thead>
          <tbody>
            <tr v-for="p in pills" :key="p.r.product">
              <td class="gc-name">{{ p.r.product }}<small class="gc-tier">{{ p.r.target }}</small></td>
              <td>{{ gradeLabel(p.r.grade) }}</td>
              <td class="gc-role" :class="p.g.pillRole ? `gc-role-${p.g.pillRole}` : ''">{{ roleLabel(p.g.pillRole) }}</td>
              <td class="gc-comp">
                <span v-for="(ing, i) in p.r.ingredients" :key="ing.crop">
                  <span v-if="i > 0">＋</span>{{ ing.crop }}×{{ ing.units }}<small>（{{ qiOf(ing.crop, ing.units) }}）</small>
                </span>
              </td>
              <td class="num">{{ p.g.qi }}</td>
              <td class="num">{{ p.price.toLocaleString() }}</td>
              <td class="num">{{ p.fee.toLocaleString() }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <p class="gc-side"><b>门丹</b>＝末层闯大境界之门的敲门砖——<b>一粒开门</b>（一粒化毕丹气在手即可掷；门成一粒＋末层需求整笔炼入修为、气陡升、境界跳档；门败一粒白吃归天＋跌一层、靠层丹补回）；<b>层丹</b>＝小层层进之丹（层需每缕皆须此丹——批量吃、按小层成数 92/85/75 掷进层，掷败灵气不动原地再试）；<b>口粮丹</b>＝低段层进对口来源之一（丹食全额、生食类口粮半损）；<b>开脉丹</b>＝修行之门（引气丹——一服开脉永久有效，第一颗出现前无人能修）；<b>补气丹</b>＝补自身随身灵气 850 缕（不受层段折扣，不顶层进/破门——画符配一丹正好）——手艺皆公开方试错掌握（烧废 N 炉方成，见 <a href="/crafting/alchemy">3.1 炼丹</a>）。</p>
    </section>

    <!-- 成品 · 器物 -->
    <section v-show="active === 'all' || active === 'artifact'" class="gc-sec">
      <h3>成品 · 器物 <span class="gc-ch">3.2 炼器</span><span class="gc-n">{{ artifacts.length }} 种 · 器坊出品</span></h3>
      <div class="gc-scroll">
        <table>
          <thead><tr><th>品种</th><th>品阶</th><th>组成（各料含灵气）</th><th class="num">含灵气</th><th class="num">器价（石）</th><th class="num">工费</th></tr></thead>
          <tbody>
            <tr v-for="a in artifacts" :key="a.r.product">
              <td class="gc-name">{{ a.r.product }}</td>
              <td>{{ gradeLabel(a.r.grade) }}</td>
              <td class="gc-comp">
                <span v-for="(ing, i) in a.r.ingredients" :key="ing.crop">
                  <span v-if="i > 0">＋</span>{{ ing.crop }}×{{ ing.units }}<small>（{{ qiOf(ing.crop, ing.units) }}）</small>
                </span>
              </td>
              <td class="num">{{ a.g.qi }}</td>
              <td class="num">{{ a.price.toLocaleString() }}</td>
              <td class="num">{{ a.fee.toLocaleString() }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <p class="gc-side">合炼守恒（器蕴灵＝各料之和）；品阶溢价 {{ [70, 90, 120, 160].join('/') }}%（见 <a href="/crafting/artifact">3.2 炼器</a>）。阵法/阵材不在炼器面——见 <a href="/crafting/formation">3.4 布阵</a>。</p>
    </section>

    <!-- 成品 · 符箓 -->
    <section v-show="active === 'all' || active === 'talisman'" class="gc-sec">
      <h3>成品 · 符箓 <span class="gc-ch">3.3 制符</span><span class="gc-n">{{ talismans.length }} 种 · 储能消耗品</span></h3>
      <div class="gc-scroll">
        <table>
          <thead><tr><th>品种</th><th>品阶</th><th>组成（符身＋引灵）</th><th class="num">含灵气</th><th class="num">符价（石）</th><th class="num">工费</th></tr></thead>
          <tbody>
            <tr v-for="t in talismans" :key="t.r.product" class="gc-talisman">
              <td class="gc-name">{{ t.r.product }}</td>
              <td>{{ gradeLabel(t.r.grade) }}</td>
              <td class="gc-comp">
                <template v-if="t.r.ingredients.length">
                  {{ t.r.ingredients[0].crop }}×{{ t.r.ingredients[0].units }}<small>（{{ t.split.carrier }}）</small>＋
                </template>
                <template v-else>纸身<small>（不含灵气 · 不入账）</small>＋</template>
                <span class="gc-draw">引灵<small>（{{ t.split.drawn.toLocaleString() }} · 自自身灵气引出）</small></span>
              </td>
              <td class="num">{{ t.split.total }}</td>
              <td class="num">{{ t.price.toLocaleString() }}</td>
              <td class="num">{{ t.fee.toLocaleString() }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <p class="gc-side">符不是合成物，是充了灵气的容器——用符做功归天、不是被吸收的（见 <a href="/crafting/talisman">3.3 制符</a>）。</p>
    </section>

    <!-- 成品 · 阵法（3.4 布阵——阵法/阵材归布阵，不居炼器） -->
    <section v-show="active === 'all' || active === 'formation'" class="gc-sec">
      <h3>成品 · 阵法 <span class="gc-ch">3.4 布阵</span><span class="gc-n">{{ formations.length }} 种 · 阵材与阵法</span></h3>
      <div class="gc-scroll">
        <table>
          <thead><tr><th>品种</th><th>品阶</th><th>组成（各料含灵气）</th><th class="num">含灵气</th><th class="num">阵价（石）</th><th class="num">工费</th></tr></thead>
          <tbody>
            <tr v-for="f in formations" :key="f.r.product">
              <td class="gc-name">{{ f.r.product }}<small class="gc-tier">{{ f.g.family }}</small></td>
              <td>{{ gradeLabel(f.r.grade) }}</td>
              <td class="gc-comp">
                <span v-for="(ing, i) in f.r.ingredients" :key="ing.crop">
                  <span v-if="i > 0">＋</span>{{ ing.crop }}×{{ ing.units }}<small>（{{ qiOf(ing.crop, ing.units) }}）</small>
                </span>
              </td>
              <td class="num">{{ f.g.qi }}</td>
              <td class="num">{{ f.price.toLocaleString() }}</td>
              <td class="num">{{ f.fee.toLocaleString() }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <p class="gc-side">阵旗/阵盘照炼器守恒规则合炼（工艺在器坊、归属在布阵）；护山阵任何地方可布——兽威 ×75%，嵌灵石为眼、运阵做功归天（见 <a href="/crafting/formation">3.4 布阵</a>）。</p>
    </section>
    </template>
  </div>
</template>

<style scoped>
.gc-input {
  background: var(--vp-c-bg-soft);
  border: 1px solid var(--vp-c-border);
  color: var(--vp-c-text-1);
  border-radius: 8px;
  padding: 6px 12px;
  font-size: 13px;
  width: 200px;
  margin-left: auto;
  flex-shrink: 0;
}
.gc-bar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px 10px;
  position: sticky;
  top: calc(var(--vp-nav-height, 56px) + 4px);
  z-index: 12;
  background: var(--vp-c-bg);
  padding: 8px 0 10px;
  margin: 0 0 16px;
  border-bottom: 1px solid var(--vp-c-border);
}
.gc-tabs {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
}
.gc-tab {
  appearance: none;
  border: 1px solid var(--vp-c-border);
  background: var(--vp-c-bg-soft);
  color: var(--vp-c-text-2);
  border-radius: 999px;
  padding: 4px 12px;
  font-size: 12.5px;
  line-height: 1.6;
  cursor: pointer;
  font-family: var(--vp-font-family-base);
  display: inline-flex;
  align-items: center;
  gap: 5px;
}
.gc-tab:hover {
  color: var(--vp-c-text-1);
}
.gc-tab.on {
  background: var(--vp-c-brand-soft);
  border-color: var(--vp-c-brand-soft);
  color: var(--vp-c-brand-1);
}
.gc-tab small {
  font-size: 11px;
  opacity: 0.7;
  font-variant-numeric: tabular-nums;
}
.gc-empty {
  color: var(--vp-c-text-2);
  font-size: 13.5px;
  border: 1px dashed var(--vp-c-border);
  border-radius: 10px;
  padding: 18px 20px;
  background: var(--vp-c-bg-soft);
}
.gc-sec {
  margin-bottom: 28px;
}
.gc-sec h3 {
  margin: 0 0 10px;
  padding-bottom: 6px;
  border-bottom: 1px solid var(--vp-c-border);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
  display: flex;
  align-items: baseline;
  gap: 10px;
  flex-wrap: wrap;
}
.gc-ch {
  font-size: 11.5px;
  color: var(--vp-c-brand-1);
  background: var(--vp-c-brand-soft);
  padding: 2px 8px;
  border-radius: 4px;
  font-family: var(--vp-font-family-base);
}
.gc-n {
  font-size: 12px;
  color: var(--vp-c-text-3);
  font-family: var(--vp-font-family-base);
}
.gc-scroll {
  overflow-x: auto;
}
.gc table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.9em;
}
.gc th {
  text-align: left;
  color: var(--vp-c-text-2);
  font-weight: 600;
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  white-space: nowrap;
}
.gc td {
  border-bottom: 1px solid var(--vp-c-border);
  padding: 8px 10px;
  vertical-align: top;
}
.gc .num {
  text-align: right;
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
}
.gc-name {
  font-weight: 700;
  white-space: nowrap;
  color: var(--vp-c-text-1);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.gc-talisman .gc-name {
  color: var(--vp-c-brand-1);
}
.gc-tier {
  display: block;
  font-size: 10.5px;
  color: var(--vp-c-text-3);
  font-family: var(--vp-font-family-base);
}
.gc-role {
  font-size: 0.85em;
  white-space: nowrap;
  color: var(--vp-c-text-2);
}
.gc-role-ignition {
  color: var(--vp-c-brand-1);
  font-weight: 700;
}
.gc-role-supplement {
  color: var(--vp-c-brand-1);
  font-weight: 600;
}
.gc-role-gate {
  color: var(--vp-c-brand-1);
  font-weight: 700;
}
.gc-role-stage {
  color: var(--vp-c-text-1);
  font-weight: 600;
}
.gc-comp small {
  color: var(--vp-c-text-3);
  font-size: 11px;
}
.gc-draw {
  color: var(--vp-c-brand-1);
}
.gc-note {
  color: var(--vp-c-text-2);
  font-size: 0.9em;
}
.gc-note em {
  color: var(--vp-c-text-1);
  font-style: normal;
}
.gc-side {
  color: var(--vp-c-text-3);
  font-size: 12.5px;
  margin: 8px 0 0;
}
.gc-side b {
  color: var(--vp-c-brand-1);
}
</style>
