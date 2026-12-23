<script setup lang="ts">
import { computed, ref, onMounted } from 'vue';
import type { Template } from './engine';
import { fold, date, unique, shuffle, clean, blocked } from './engine';
import type { SummaryCatalogItem } from '../api/types';
import { request } from '../api/client';
import { Shuffle, Plus, X } from '@lucide/vue';
const props = defineProps<{
  template: Template;
  previous?: string[];
  compact: boolean;
}>();
const selected = defineModel<string[]>({ required: true });
const sets = defineModel<Record<string, string[]>>('sets', { required: true });
const pin = defineModel<boolean>('pin');
const none = defineModel<boolean>('none');
const display = (label: string) => label.replace(/{{\w+}}/g, '…');
const pending = ref<string[]>([]),
  values = ref<Record<string, string>>({});
function suggest(items: string[]) {
  pending.value = [...items];
  values.value = {};
  if (!items.some((x) => x.includes('{{'))) confirmSet();
}
function confirmSet() {
  const result: string[] = [];
  for (const [i, label] of pending.value.entries()) {
    const name = label.replace(
      /{{(documentNumber|documentDate)}}/g,
      (_, key) => {
        const v = clean(values.value[i + key]);
        return key === 'documentDate'
          ? date(v) || '{{invalid}}'
          : v || '{{missing}}';
      },
    );
    if (blocked(name)) {
      error.value = 'Cần số hoặc ngày hợp lệ cho từng giấy tờ';
      return;
    }
    result.push(name);
  }
  selected.value = [...selected.value, ...result];
  none.value = false;
  pending.value = [];
  error.value = '';
}
function clear() {
  selected.value = [];
  none.value = false;
  pending.value = [];
}
const query = ref(''),
  title = ref(''),
  error = ref(''),
  drag = ref(-1);
const catalog = ref<SummaryCatalogItem[]>([]);
onMounted(async () => {
  try {
    catalog.value = (
      await request<{ items: SummaryCatalogItem[] }>('/api/summary/catalog')
    ).items;
  } catch {
    error.value = 'Đang dùng danh mục lưu sẵn';
  }
});
const frequencies = computed(
  () => new Map(catalog.value.map((c) => [fold(c.displayName), c.usageCount])),
);
const count = (s: string) =>
  props.template.meta?.counts[s] ?? frequencies.value.get(fold(s)) ?? 0;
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

    .slice(0, 36),
);
async function add() {
  const name = clean(query.value);
  if (!name || blocked(name)) return;
  query.value = '';
  none.value = false;
  selected.value = [...selected.value, name];
  try {
    const item = await request<SummaryCatalogItem>(
      '/api/summary/catalog/items',
      {
        method: 'POST',
        body: { displayName: name, dossierTypeHint: props.template.name },
      },
    );
    catalog.value = [...catalog.value, item];

    error.value = '';
  } catch {
    error.value = 'Chưa lưu được vào danh mục máy chủ';
  }
}
function reorder(i: number) {
  if (drag.value < 0) return;
  const a = [...selected.value];
  a.splice(i, 0, a.splice(drag.value, 1)[0]!);
  selected.value = a;
  drag.value = -1;
}
</script>
<template>
  <section>
    <div class="bar">
      <strong>Giấy tờ kèm theo · {{ selected.length }}</strong
      ><button @click="selected = shuffle(selected)" title="Alt + R">
        <Shuffle :size="14" />Đảo</button
      ><button @click="clear">Bỏ chọn</button>
    </div>
    <div class="line">
      <button
        class="chip"
        v-for="(p, i) in selected"
        :key="i"
        draggable="true"
        @dragstart="drag = i"
        @dragend="drag = -1"
        @dragover.prevent
        @drop.prevent="reorder(i)"
        @click="selected = selected.filter((_, j) => i !== j)"
      >
        {{ p }}<X :size="12" /></button
      ><label v-if="!selected.length"
        ><input type="checkbox" v-model="none" /> Không có hồ sơ kèm theo</label
      >
    </div>
    <div v-if="pending.length">
      <div v-for="(label, i) in pending" :key="i">
        {{ display(label) }}
        <input
          v-if="label.includes('documentNumber')"
          v-model="values[i + 'documentNumber']"
          placeholder="Số, ký hiệu"
        />
        <input
          v-if="label.includes('documentDate')"
          v-model="values[i + 'documentDate']"
          placeholder="Ngày dd/mm/yyyy"
        />
      </div>
      <button @click="confirmSet">Xác nhận bộ</button
      ><button @click="pending = []">Hủy</button>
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
        <button v-for="p in choices" :key="p" @click="suggest([p])">
          {{ display(p) }} <small v-if="count(p)">×{{ count(p) }}</small>
        </button>
      </div>
      <div class="line">
        <button
          v-for="(set, i) in template.meta?.common"
          :key="i"
          :title="set.join(' · ')"
          @click="
            pending = [...set];
            values = {};
          "
        >
          Bộ {{ i + 1 }} · {{ set.length }} giấy
        </button>
        <button
          v-if="!template.meta"
          @click="selected = unique([...selected, ...template.papers])"
        >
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
            title = '';
          "
        >
          Lưu bộ
        </button>
      </div>
      <label><input type="checkbox" v-model="pin" /> Ghim bộ</label>
    </details>
  </section>
</template>
