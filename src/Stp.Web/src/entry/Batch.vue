<script setup lang="ts">
import { computed, ref, shallowRef, watch } from 'vue';
import SheetsWrite from './SheetsWrite.vue';
import { blank, output, parse, render, shuffle, tokens, tsv } from './engine';
import type { Template, Row } from './engine';
const props = defineProps<{
  t: Template;
  base: Row;
  write: (s: string) => Promise<boolean>;
  mode: string;
  custom: string;
}>();
const text = ref(''),
  rows = ref<Row[]>([]),
  selected = ref(new Set<number>()),
  filter = ref('all'),
  scroll = ref(0),
  message = ref('');
const grid = ref<HTMLElement>(),
  previous = shallowRef<string[]>([]);
const mapping = ref<string[]>([]);
const incoming = defineModel<string | undefined>('incoming', {
  required: true,
});
watch(
  incoming,
  (s) => {
    if (s) {
      text.value = s;
      incoming.value = '';
    }
  },
  { immediate: true },
);
const keys = ['number', 'date', 'author', 'pages', 'note', 'stt'] as const;
const labels = ['Ký hiệu', 'Ngày', 'Tác giả', 'Tờ', 'Ghi chú', 'STT'];
const columns = computed(() => [
  ...props.t.fields.map((f) => [f.key, f.label]),
  ...keys.map((k, i) => [k, labels[i]]),
]);
watch(
  text,
  (s) =>
    (mapping.value = tokens(s.split('\n')[0] || '').map(
      (_, i) => columns.value[i]?.[0] || '',
    )),
  { immediate: true },
);
function save() {
  previous.value = [...previous.value.slice(-8), JSON.stringify(rows.value)];
}
function undo() {
  const a = previous.value.pop();
  if (a) {
    rows.value = JSON.parse(a);
    selected.value.clear();
  }
}
function load() {
  if (
    !text.value.trim() ||
    (rows.value.length &&
      !window.confirm('Thay bảng hiện tại bằng nội dung đã dán?'))
  )
    return;
  save();
  rows.value = text.value
    .split(/\r?\n/)
    .filter((x) => x.trim())
    .map((line) => {
      const r = blank(props.t.author);
      if (
        mapping.value.length === 1 &&
        mapping.value[0] === props.t.fields[0]?.key
      )
        r.values = parse(props.t, line);
      else
        tokens(line).forEach((x, i) => {
          const k = mapping.value[i];
          if (!k) return;
          if (keys.some((v) => v === k)) Object.assign(r, { [k]: x });
          else r.values[k] = x;
        });
      return r;
    });
  selected.value.clear();
  filter.value = 'all';
  if (grid.value) grid.value.scrollTop = 0;
}
const preview = computed(() => rows.value.map((r) => render(props.t, r)));
const duplicates = computed(() => {
  const seen = new Set<string>(),
    dup = new Set<string>();
  for (const p of preview.value) {
    if (seen.has(p.summary)) dup.add(p.summary);
    seen.add(p.summary);
  }
  return dup;
});
const indices = computed(() =>
  rows.value
    .map((_, i) => i)
    .filter(
      (i) =>
        filter.value === 'all' ||
        (filter.value === 'missing'
          ? preview.value[i]!.missing.length
          : duplicates.value.has(preview.value[i]!.summary)),
    ),
);
const visible = computed(() => {
  const start = Math.max(0, Math.floor(scroll.value / 44) - 3);
  return indices.value.slice(start, start + 18).map((i, j) => ({
    i,
    r: rows.value[i]!,
    top: (start + j) * 44,
    p: preview.value[i]!,
  }));
});
const targets = computed(() =>
  indices.value.filter((i) => !selected.value.size || selected.value.has(i)),
);
const change = ref('date');
const plan = computed(() =>
  targets.value.map((i) => {
    const r = rows.value[i]!,
      k = change.value;
    const after = { ...r, values: { ...r.values } };
    if (k === 'papers') after.papers = [...props.base.papers];
    else if (k === 'shuffle') after.papers = shuffle(r.papers);
    else if (k === 'date' || k === 'author') after[k] = props.base[k];
    else after.values[k] = rows.value[targets.value[0]!]!.values[k] || '';
    return { i, after };
  }),
);
function apply() {
  if (
    !plan.value.length ||
    !window.confirm('Ghi đè trường đã chọn cho ' + plan.value.length + ' dòng?')
  )
    return;
  save();
  const updates = plan.value;
  updates.forEach(({ i, after }) => (rows.value[i] = after));
}
function confirmRows() {
  if (
    !targets.value.length ||
    !window.confirm(
      'Đã kiểm tra ' +
        targets.value.length +
        ' dòng và xác nhận không có giấy tờ ở các dòng chưa chọn giấy?',
    )
  )
    return;
  save();
  const checked = preview.value;
  for (const i of [...targets.value]) {
    const r = rows.value[i]!;
    r.noPapers = !r.papers.length;
    r.verified = checked[i]!.summary;
  }
}
async function copy(mode: string) {
  const list = [];
  for (const i of targets.value) {
    const p = output(props.t, rows.value[i]!, mode, props.custom);
    if (p.error) {
      message.value = 'Dòng ' + (i + 1) + ' · ' + p.error;
      return;
    }
    list.push(p.cells);
  }
  if (list.length && (await props.write(tsv(list))))
    message.value = 'Đã chép ' + list.length + ' dòng';
}
</script>
<template>
  <section>
    <textarea
      rows="3"
      v-model="text"
      placeholder="Dán từ Excel hoặc nhập mỗi hồ sơ một dòng"
    ></textarea>
    <div class="line">
      <select v-for="(_, i) in mapping" :key="i" v-model="mapping[i]">
        <option value="">Bỏ qua</option>
        <option v-for="[k, label] in columns" :value="k" :key="k">
          {{ i + 1 }} · {{ label }}
        </option>
      </select>
      <button class="primary" @click="load">Tạo bảng</button
      ><button @click="undo">Hoàn tác</button>
    </div>
    <div class="line">
      <select v-model="filter" @change="grid!.scrollTop = 0">
        <option value="all">Tất cả</option>
        <option value="missing">Thiếu trường</option>
        <option value="dup">Trùng</option>
      </select>
      <button @click="selected = new Set(selected.size ? [] : indices)">
        Chọn / bỏ tất cả</button
      ><strong>{{ targets.length }} / {{ rows.length }} dòng</strong>
      <button @click="copy('D')">Chép D</button
      ><button @click="copy('ABCDEFG')">Chép A–G</button
      ><button @click="copy(mode)">Chép theo tùy chọn</button>{{ message }}
    </div>
    <button @click="confirmRows">
      Xác nhận dữ liệu và giấy tờ các dòng chọn
    </button>
    <SheetsWrite
      v-if="t.meta?.gid"
      :t="t"
      :rows="targets.map((i) => rows[i]!)"
    />
    <div
      ref="grid"
      style="overflow: auto; height: 330px"
      @scroll="scroll = grid!.scrollTop"
    >
      <div
        :style="{ height: indices.length * 44 + 'px', position: 'relative' }"
      >
        <div
          v-for="{ i, r, top, p } in visible"
          :key="i"
          :style="{ top: top + 'px' }"
          class="record"
        >
          <input type="checkbox" :value="i" v-model="selected" />{{ i + 1 }}
          <input
            v-for="f in t.fields"
            :key="f.key"
            v-model="r.values[f.key]"
            :placeholder="f.label"
            @focus="save"
          />
          <span
            :class="{ warn: p.missing.length || duplicates.has(p.summary) }"
            :title="p.summary"
            >{{ p.summary }}</span
          >
          <input
            v-for="(k, j) in keys"
            :key="k"
            v-model="r[k]"
            :placeholder="labels[j]"
            @focus="save"
          />
        </div>
      </div>
    </div>
    <details>
      <summary>Điền xuống và cập nhật hàng loạt</summary>
      <select v-model="change">
        <option value="date">Ngày từ form</option>
        <option value="author">Tác giả từ form</option>
        <option value="papers">Giấy tờ từ form</option>
        <option value="shuffle">Đảo từng bộ</option>
        <option v-for="f in t.fields" :key="f.key" :value="f.key">
          Điền xuống · {{ f.label }}
        </option>
      </select>
      <p v-for="{ i, after } in plan.slice(0, 3)" :key="i">
        {{ i + 1 }} · {{ after.date }} {{ after.author }}
        {{ render(t, after).summary }}
      </p>
      <button @click="apply">Áp dụng {{ plan.length }} dòng</button>
    </details>
  </section>
</template>
