<script setup lang="ts">
import { computed, ref, onMounted } from 'vue'
import type { Template } from './engine'
import { fold, unique, shuffle, clean, blocked } from './engine'
import type { SummaryCatalogItem } from '../api/types'
import { request } from '../api/client'
import { Shuffle, Plus, X } from '@lucide/vue'
const props = defineProps<{
  template: Template
  previous?: string[]
  compact: boolean
}>()
const selected = defineModel<string[]>({ required: true })
const sets = defineModel<Record<string, string[]>>('sets', { required: true })
const pin = defineModel<boolean>('pin')
const random = defineModel<boolean>('random')
const query = ref(''),
  title = ref(''),
  error = ref(''),
  drag = ref(-1)
const catalog = ref<SummaryCatalogItem[]>([])
onMounted(async () => {
  try {
    catalog.value = (
      await request<{ items: SummaryCatalogItem[] }>('/api/summary/catalog')
    ).items
  } catch {
    error.value = 'Đang dùng danh mục lưu sẵn'
  }
})
const frequencies = computed(
  () => new Map(catalog.value.map((c) => [fold(c.displayName), c.usageCount])),
)
const count = (s: string) => frequencies.value.get(fold(s)) || 0
const choices = computed(() =>
  unique([
    ...props.template.papers,
    ...Object.values(sets.value).flat(),
    ...catalog.value
      .filter(
        (c) =>
          c.dossierTypeHint === props.template.name ||
          c.dossierTypeHint === props.template.code ||
          query.value.length > 1,
      )
      .map((c) => c.displayName),
  ])
    .filter(
      (s) =>
        fold(s).includes(fold(query.value)) &&
        !selected.value.some((x) => fold(x) === fold(s)),
    )
    .sort((a, b) => count(b) - count(a))
    .slice(0, 36),
)
async function add() {
  const name = clean(query.value)
  if (!name || blocked(name)) return
  query.value = ''
  selected.value = unique([...selected.value, name])
  try {
    const item = await request<SummaryCatalogItem>(
      '/api/summary/catalog/items',
      {
        method: 'POST',
        body: { displayName: name, dossierTypeHint: props.template.name },
      },
    )
    catalog.value = [...catalog.value, item]
    selected.value = unique(
      selected.value.map((s) => (s === name ? item.displayName : s)),
    )
    error.value = ''
  } catch {
    error.value = 'Chưa lưu được vào danh mục máy chủ'
  }
}
function reorder(i: number) {
  if (drag.value < 0) return
  const a = [...selected.value]
  a.splice(i, 0, a.splice(drag.value, 1)[0]!)
  selected.value = a
  drag.value = -1
}
</script>
<template>
  <section>
    <div class="bar">
      <strong>Giấy tờ kèm theo · {{ selected.length }}</strong
      ><button @click="selected = shuffle(selected)" title="Alt + R">
        <Shuffle :size="14" />Đảo</button
      ><button @click="selected = []">Bỏ chọn</button>
    </div>
    <div class="line">
      <button
        class="chip"
        v-for="(p, i) in selected"
        :key="p"
        draggable="true"
        @dragstart="drag = i"
        @dragend="drag = -1"
        @dragover.prevent
        @drop.prevent="reorder(i)"
        @click="selected = selected.filter((x) => x !== p)"
      >
        {{ p }}<X :size="12" /></button
      ><small v-if="!selected.length">Không có hồ sơ kèm theo</small>
    </div>
    <details :open="!compact">
      <summary>Danh mục và bộ cá nhân</summary>
      <div class="line">
        <input
          v-model="query"
          placeholder="Tìm hoặc thêm giấy tờ bằng Enter"
          @keydown.enter.stop="!$event.isComposing && add()"
        /><button @click="add"><Plus :size="16" />Thêm</button>
      </div>
      <small role="alert">{{ error }}</small>
      <div class="line choices">
        <button
          v-for="p in choices"
          :key="p"
          @click="selected = [...selected, p]"
        >
          {{ p }} <small v-if="count(p)">×{{ count(p) }}</small>
        </button>
      </div>
      <div class="line">
        <button @click="selected = unique([...selected, ...template.papers])">
          Tất cả trong mẫu</button
        ><button v-if="previous" @click="selected = [...previous]">
          Như dòng trước</button
        ><button v-for="(set, k) in sets" :key="k" @click="selected = [...set]">
          {{ k }}
        </button>
      </div>
      <div class="line">
        <input v-model="title" placeholder="Tên bộ cá nhân" /><button
          :disabled="!title.trim() || !selected.length"
          @click="
            sets = { ...sets, [title.trim()]: [...selected] };
            title = ''
          "
        >
          Lưu bộ
        </button>
      </div>
      <label><input type="checkbox" v-model="pin" /> Ghim bộ</label>
      <label
        ><input type="checkbox" v-model="random" /> Tự đảo sau khi chép</label
      >
    </details>
  </section>
</template>
