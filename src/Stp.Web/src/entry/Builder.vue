<script setup lang="ts">
import { ref, computed } from 'vue';
import { request } from '../api/client';
import { blank, render } from './engine';
import type { Template } from './engine';

const props = defineProps<{ t: Template }>();
const emit = defineEmits<{ saved: [Template] }>();
const clone = (x: Template): Template => JSON.parse(JSON.stringify(x));
const draft = ref(clone(props.t)),
  message = ref(''),
  versions = ref<Template[]>([]),
  paste = ref('');
const sample = computed(
  () =>
    render(draft.value, {
      ...blank(),
      values: Object.fromEntries(
        draft.value.fields.map((f) => [
          f.key,
          f.key === 'birthDate' ? '01012000' : f.label,
        ]),
      ),
    }).summary,
);
function duplicate() {
  draft.value.id = crypto.randomUUID();
  draft.value.version = 0;
  draft.value.variant += ' (bản sao)';
  versions.value = [];
}
if (draft.value.meta || !draft.value.id) {
  const m = draft.value.meta;
  if (m) {
    draft.value.body = draft.value.body.replaceAll('{{year}}', m.year);
    draft.value.from = draft.value.to = +m.year;
    draft.value.prefix = draft.value.prefix
      .replace(/^\s*\(/, '')
      .replace(/:\s*$/, '');
    draft.value.papers = draft.value.papers.filter((s) => !s.includes('{{'));
    delete draft.value.meta;
  }
  duplicate();
}
async function save() {
  try {
    emit(
      'saved',
      await request<Template>('/api/entry/templates', {
        method: 'POST',
        body: draft.value,
      }),
    );
  } catch {
    message.value =
      'Không lưu được. Kiểm tra biến, quyền, năm và phiên bản mới nhất.';
  }
}
async function list() {
  try {
    versions.value = [
      ...(await request<Template[]>(
        '/api/entry/templates?id=' + encodeURIComponent(draft.value.id),
      )),
    ];
  } catch {
    message.value = 'Chưa tải được phiên bản';
  }
}
function add() {
  const slot = Math.max(0, ...draft.value.fields.map((f) => f.slot)) + 1;
  draft.value.fields.push({
    key: 'field' + slot,
    slot,
    label: 'Trường ' + slot,
    required: false,
  });
}
function importRow() {
  const [name, code, ...rest] = paste.value.trim().split('\t');
  if (!name || !code || !rest[5]) {
    message.value = 'Dán một dòng từ E đến AD';
    return;
  }
  const base = props.t.code === code ? props.t : undefined;
  draft.value = {
    ...clone(props.t),
    name,
    code,
    body: rest[5],
    source: 'Nhập từ E–AD',
    papers: rest.slice(6).filter(Boolean),
    fields: rest.slice(0, 5).flatMap((label, i) =>
      label
        ? [
            base?.fields.find((f) => f.slot === i + 1) || {
              slot: i + 1,
              key: 'field' + (i + 1),
              label,
              required: true,
            },
          ]
        : [],
    ),
  };
  duplicate();
}
</script>
<template>
  <section>
    <div class="line">
      <strong>Quản lý mẫu · v{{ draft.version }}</strong
      ><button @click="duplicate">Nhân bản / tạo loại</button
      ><button @click="list">Phiên bản</button>
      <button
        v-for="v in versions"
        :key="v.version"
        @click="draft = { ...clone(v), version: draft.version }"
      >
        Khôi phục v{{ v.version }}
      </button>
      <a
        download="template.json"
        :href="
          'data:application/json;charset=utf-8,' +
          encodeURIComponent(JSON.stringify(draft, null, 2))
        "
        >Xuất JSON</a
      >
    </div>
    <div class="grid">
      <label
        >Mã loại<input
          v-model="draft.code"
          :disabled="!!draft.version" /></label
      ><label>Tên loại<input v-model="draft.name" /></label
      ><label>Tên mẫu<input v-model="draft.variant" /></label
      ><label>Tác giả<input v-model="draft.author" /></label>
      <label
        >Từ năm<input
          type="number"
          :value="draft.from"
          @input="
            draft.from =
              Number(($event.target as HTMLInputElement).value) || undefined
          " /></label
      ><label
        >Đến năm<input
          type="number"
          :value="draft.to"
          @input="
            draft.to =
              Number(($event.target as HTMLInputElement).value) || undefined
          "
      /></label>
    </div>
    <textarea v-model="draft.body"></textarea>
    <div class="line" v-for="(f, i) in draft.fields" :key="f.slot">
      <button class="chip" @click="draft.body += ' {{' + f.key + '}}'">
        + {{ f.key }}</button
      ><input v-model="f.label" /><label
        ><input type="checkbox" v-model="f.required" /> Bắt buộc</label
      ><input v-model="f.fallback" placeholder="Mặc định" /><select
        v-model="f.when"
      >
        <option :value="undefined">Luôn hiện</option>
        <option
          v-for="p in draft.fields.slice(0, i)"
          :key="p.key"
          :value="p.key"
        >
          Khi có {{ p.label }}
        </option>
      </select>
      <button
        :disabled="!i"
        @click="draft.fields.splice(i - 1, 0, draft.fields.splice(i, 1)[0]!)"
      >
        ↑</button
      ><button @click="draft.fields.splice(i, 1)">Xóa</button>
    </div>
    <button @click="add">Thêm trường</button>
    <div class="line">
      <input v-model="draft.prefix" placeholder="Tiền tố giấy tờ" /><input
        v-model="draft.separator"
        placeholder="Phân cách"
      />
    </div>
    <textarea
      :value="draft.papers.join('; ')"
      @change="
        draft.papers = ($event.target as HTMLTextAreaElement).value
          .split(';')
          .map((x) => x.trim())
          .filter(Boolean)
      "
    ></textarea>
    <p>{{ sample }}</p>
    <button class="primary" @click="save">Lưu phiên bản</button>{{ message }}
    <details>
      <summary>Nhập cấu hình Sheets</summary>
      <textarea v-model="paste" placeholder="Dán một dòng E–AD"></textarea
      ><button @click="importRow">Xem trước</button>
    </details>
  </section>
</template>
