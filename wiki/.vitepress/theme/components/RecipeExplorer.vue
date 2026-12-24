<script setup lang="ts">
import { ref, computed } from 'vue'
import {
  pillRecipes,
  craftRecipes,
  inputQiOf,
  talismanSplit,
  craftPriceOf,
  pillPriceOf,
  feeOf,
  markupPercent,
  talismanRules,
  type Recipe,
  type PillRecipe,
} from '../data/recipes'
import { qiFor, goodOf } from '../data/goods'

type Tab = 'pills' | 'talismans' | 'crafts' | 'formations'
// only＝锁定单艺（炼丹/炼器/制符/布阵子页用）；缺省出四标签全览
const props = defineProps<{ only?: Tab }>()
const tab = ref<Tab>(props.only ?? 'pills')

const tabs: { key: Tab; label: string; desc: string }[] = [
  { key: 'pills', label: '丹方 · 合炼守恒', desc: '药味数＝丹阶，丹蕴灵＝各味之和；缺一味整笔不成' },
  { key: 'talismans', label: '灵符 · 绘符引灵', desc: '符含灵气＝引灵（天地直取；符身之纸不含灵气、不入账）——储能消耗品' },
  { key: 'crafts', label: '器与笔 · 合炼守恒', desc: '器蕴灵＝各料之和，不增一缕；缺料不成器' },
  { key: 'formations', label: '布阵 · 阵材组装', desc: '阵旗/阵盘照炼器守恒口径合炼（工艺在器坊、归属在布阵）；阵法＝组装成品——任何地方可布' },
]

const pills = computed(() => pillRecipes.map(r => ({ ...r, qi: goodOf(r.product)!.qi, input: inputQiOf(r), price: pillPriceOf(r), fee: feeOf(r) })))
const talismans = computed(() =>
  craftRecipes
    .filter(r => r.kind === 'talisman')
    .map(r => ({ ...r, split: talismanSplit(r), price: craftPriceOf(r), fee: feeOf(r) }))
)
// 器与笔（craft=artifact——炼器面）；阵材/阵法（craft=formation——布阵面，2026-12-24 拍板分家）
const crafts = computed(() =>
  craftRecipes
    .filter(r => r.kind === 'craft' && goodOf(r.product)!.craft !== 'formation')
    .map(r => ({ ...r, qi: goodOf(r.product)!.qi, input: inputQiOf(r), price: craftPriceOf(r), fee: feeOf(r) }))
)
const formations = computed(() =>
  craftRecipes
    .filter(r => r.kind === 'craft' && goodOf(r.product)!.craft === 'formation')
    .map(r => ({ ...r, qi: goodOf(r.product)!.qi, input: inputQiOf(r), price: craftPriceOf(r), fee: feeOf(r) }))
)
</script>

<template>
  <div class="rx">
    <div v-if="!only" class="rx-tabs">
      <button
        v-for="t in tabs"
        :key="t.key"
        :class="{ active: tab === t.key }"
        @click="tab = t.key"
      >{{ t.label }}</button>
    </div>
    <p class="rx-desc">{{ tabs.find(t => t.key === tab)!.desc }}</p>

    <!-- 丹方 -->
    <div v-if="tab === 'pills'" class="rx-list">
      <div v-for="r in pills" :key="r.product" class="rx-card">
        <div class="rx-head">
          <span class="rx-product">{{ r.product }}</span>
          <span class="rx-grade">{{ r.grade <= 0 ? '凡品' : `${r.grade} 阶` }} · {{ r.target }}</span>
        </div>
        <div class="rx-math">
          <template v-for="(ing, i) in r.ingredients" :key="ing.crop">
            <span v-if="i > 0" class="rx-plus">＋</span>
            <span class="rx-ing">{{ ing.crop }} ×{{ ing.units }}<small>（{{ qiFor(ing.crop, ing.units) }} 缕）</small></span>
          </template>
          <span class="rx-eq">＝</span>
          <span class="rx-total">{{ r.product }} 1 粒 · {{ r.qi }} 缕</span>
        </div>
        <div class="rx-meta">
          <span>溢价 50%</span>
          <span>丹价 {{ r.price.toLocaleString() }} 石</span>
          <span>工费 {{ r.fee.toLocaleString() }} 石（价−平价，市付丹师）</span>
        </div>
        <p v-if="r.note" class="rx-note">{{ r.note }}</p>
      </div>
    </div>

    <!-- 灵符（绘符引灵） -->
    <div v-else-if="tab === 'talismans'" class="rx-list">
      <div v-for="r in talismans" :key="r.product" class="rx-card talisman">
        <div class="rx-head">
          <span class="rx-product">{{ r.product }}</span>
          <span class="rx-grade">{{ r.grade }} 阶 · 符</span>
        </div>
        <div class="rx-math">
          <span v-if="r.ingredients.length" class="rx-ing">符身：{{ r.ingredients[0].crop }} ×{{ r.ingredients[0].units }}<small>（{{ r.split.carrier }} 缕）</small></span>
          <span v-else class="rx-ing">符身：纸<small>（不含灵气 · 不入账）</small></span>
          <span class="rx-plus">＋</span>
          <span class="rx-draw">引灵：天地钱包直取<small>（{{ r.split.drawn.toLocaleString() }} 缕）</small></span>
          <span class="rx-eq">＝</span>
          <span class="rx-total">{{ r.product }} 1 张 · {{ r.split.total.toLocaleString() }} 缕</span>
        </div>
        <div class="rx-meta">
          <span>溢价 {{ markupPercent(r.grade) }}%</span>
          <span>符价 {{ r.price.toLocaleString() }} 石</span>
          <span>工费 {{ r.fee.toLocaleString() }} 石</span>
        </div>
        <p class="rx-note">
          用符＝做功归天（挡兽袭/挡劫，符身报废、人一缕不得）；绘符锁灵 {{ talismanRules.lockTicks }} 息（总灵气不变）。
          <template v-if="r.note">{{ r.note }}</template>
        </p>
      </div>
      <p class="rx-side">
        符笔：器坊合造（妖筋一条＝180 缕——2026-12-24 净方拍板，朱砂/兽血不用），一支耐 {{ talismanRules.brushDurabilityDraws }} 画，磨废归天；
        绘符引灵留 {{ talismanRules.walletReserve.toLocaleString() }} 缕底，不抽干天地活气。
      </p>
    </div>

    <!-- 器与笔 / 布阵（craft=artifact 在炼器面；craft=formation 在布阵面） -->
    <div v-else class="rx-list">
      <div v-for="r in (tab === 'formations' ? formations : crafts)" :key="r.product" class="rx-card">
        <div class="rx-head">
          <span class="rx-product">{{ r.product }}</span>
          <span class="rx-grade">{{ r.grade }} 阶 · {{ goodOf(r.product)!.family }}</span>
        </div>
        <div class="rx-math">
          <template v-for="(ing, i) in r.ingredients" :key="ing.crop">
            <span v-if="i > 0" class="rx-plus">＋</span>
            <span class="rx-ing">{{ ing.crop }} ×{{ ing.units }}<small>（{{ qiFor(ing.crop, ing.units) }} 缕）</small></span>
          </template>
          <span class="rx-eq">＝</span>
          <span class="rx-total">{{ r.product }} 1 {{ goodOf(r.product)!.unit }} · {{ r.qi.toLocaleString() }} 缕</span>
        </div>
        <div class="rx-meta">
          <span>溢价 {{ markupPercent(r.grade) }}%</span>
          <span>{{ tab === 'formations' ? '阵价' : '器价' }} {{ r.price.toLocaleString() }} 石</span>
          <span>工费 {{ r.fee.toLocaleString() }} 石（价−平价，市付匠人{{ tab === 'formations' ? '/布阵者' : '' }}）</span>
        </div>
        <p v-if="r.note" class="rx-note">{{ r.note }}</p>
      </div>
    </div>
  </div>
</template>

<style scoped>
.rx-tabs {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-bottom: 10px;
}
.rx-tabs button {
  background: var(--vp-c-bg-soft);
  border: 1px solid var(--vp-c-border);
  color: var(--vp-c-text-2);
  border-radius: 8px;
  padding: 7px 16px;
  cursor: pointer;
  font-size: 14px;
}
.rx-tabs button.active {
  border-color: var(--vp-c-brand-1);
  color: var(--vp-c-brand-1);
  background: var(--vp-c-brand-soft);
  font-weight: 600;
}
.rx-desc {
  color: var(--vp-c-text-3);
  font-size: 13px;
  margin: 0 0 16px;
}
.rx-list {
  display: grid;
  gap: 12px;
}
.rx-card {
  border: 1px solid var(--vp-c-border);
  border-radius: 10px;
  padding: 12px 16px;
  background: var(--vp-c-bg-soft);
}
.rx-card.talisman {
  border-color: rgba(70, 200, 165, 0.35);
}
.rx-head {
  display: flex;
  justify-content: space-between;
  align-items: baseline;
  margin-bottom: 8px;
}
.rx-product {
  font-weight: 700;
  font-size: 16px;
  color: var(--vp-c-text-1);
  font-family: 'Noto Serif SC', 'Songti SC', serif;
}
.rx-card.talisman .rx-product {
  color: var(--vp-c-brand-1);
}
.rx-grade {
  color: var(--vp-c-text-3);
  font-size: 12px;
}
.rx-math {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px;
  font-size: 14px;
  line-height: 1.8;
}
.rx-ing {
  background: var(--wiki-accent-gold-soft);
  color: var(--wiki-accent-gold);
  border-radius: 6px;
  padding: 2px 8px;
}
.rx-draw {
  background: var(--vp-c-brand-soft);
  color: var(--vp-c-brand-1);
  border-radius: 6px;
  padding: 2px 8px;
}
.rx-ing small,
.rx-draw small {
  opacity: 0.75;
  font-size: 11px;
  margin-left: 2px;
}
.rx-plus,
.rx-eq {
  color: var(--vp-c-text-3);
}
.rx-total {
  font-weight: 600;
}
.rx-meta {
  display: flex;
  flex-wrap: wrap;
  gap: 16px;
  margin-top: 8px;
  color: var(--vp-c-text-2);
  font-size: 12.5px;
}
.rx-note {
  margin: 8px 0 0;
  color: var(--vp-c-text-3);
  font-size: 12.5px;
}
.rx-side {
  color: var(--vp-c-text-3);
  font-size: 13px;
  border-left: 2px solid var(--vp-c-brand-3);
  padding-left: 12px;
}
</style>
