<script setup lang="ts">
import { ref, computed } from 'vue';
import { clean, inc, date, ranges, parse } from './engine';
import type { Row, Template } from './engine';
defineEmits<{ done: [] }>();
const props = defineProps<{
  write: (s: string) => Promise<boolean>;
  t: Template;
  original: string;
}>();
const row = defineModel<Row>({ required: true });
const snippets = defineModel<string[]>('snippets', { required: true });
const left = ref(''),
  right = ref('');
const field = ref(props.t.fields[0]!.key);
const find = ref(''),
  replacement = ref(''),
  starts = ref(''),
  last = ref(''),
  count = ref('');
const result = computed(() => {
  try {
    const a = starts.value.trim().split(/\r?\n/);
    return {
      data: ranges(
        starts.value,
        last.value || (count.value ? inc(a.at(-1)!, +count.value - 1) : ''),
      ).join('\n'),
    };
  } catch (e) {
    return { error: String(e) };
  }
});
function transform(fn: (s: string) => string) {
  row.value.values[field.value] = fn(row.value.values[field.value] || '');
}
function title(s: string) {
  return clean(s)
    .toLocaleLowerCase('vi')
    .replace(/(^|\s)\p{L}/gu, (x) => x.toUpperCase());
}
</script>
<template>
  <h4>Chỉnh trường</h4>
  <div class="line">
    <select v-model="field">
      <option v-for="f in t.fields" :key="f.key" :value="f.key">
        {{ f.label }}
      </option></select
    ><input v-model="row.values[field]" />
  </div>
  <div class="line">
    <button @click="transform(clean)">Gọn khoảng trắng</button
    ><button @click="transform(title)">Viết hoa đầu từ</button
    ><button @click="transform((s) => s.toUpperCase())">CHỮ HOA</button
    ><button @click="transform((s) => s.toLowerCase())">chữ thường</button
    ><button @click="transform((s) => date(s) || s)">Định dạng ngày</button
    ><button
      :disabled="!original"
      @click="transform(() => parse(t, original)[field] || '')"
    >
      Từ một dòng
    </button>
    <button @click="row.number = inc(row.number)">
      Tăng số · {{ row.number }}
    </button>
  </div>
  <div class="line">
    <input placeholder="Tìm" v-model="find" /><input
      placeholder="Thay bằng"
      v-model="replacement"
    /><button
      :disabled="!find"
      @click="transform((s) => s.replaceAll(find, replacement))"
    >
      Thay thế</button
    ><button @click="$emit('done')">Về form</button>
  </div>
  <details>
    <summary>Tách, ghép, so sánh và lưu đoạn mẫu</summary>
    <div class="grid">
      <textarea
        v-model="left"
        placeholder="Họ và tên hoặc đoạn thứ nhất"
      ></textarea>
      <textarea v-model="right" placeholder="Tên hoặc đoạn thứ hai"></textarea>
    </div>
    <div class="line">
      <button
        @click="
          right = clean(left).split(' ').pop() || '';
          left = clean(left).split(' ').slice(0, -1).join(' ');
        "
      >
        Tách tên cuối
      </button>
      <button @click="transform(() => clean(left + ' ' + right))">
        Ghép vào trường
      </button>
      <button @click="row.number = clean(row.number).replace(/\s*\/\s*/g, '/')">
        Gọn ký hiệu
      </button>
      <span>{{ left === right ? 'Giống nhau' : 'Khác nhau' }}</span>
      <button
        :disabled="!left.trim() || snippets.includes(left)"
        @click="snippets = [...snippets, left]"
      >
        Lưu đoạn trái trên máy
      </button>
    </div>
    <div class="line" v-for="(s, i) in snippets" :key="i">
      <button @click="transform(() => s)">{{ s }}</button
      ><button @click="snippets.splice(i, 1)">Xóa</button>
    </div>
  </details>
  <h4>Tính dải tờ</h4>
  <div class="grid">
    <label
      >Tờ đầu từng dòng<textarea
        rows="6"
        v-model="starts"
        placeholder="01&#10;22&#10;47"
      ></textarea></label
    ><label
      >Cột F<textarea
        rows="6"
        readonly
        :value="result.data || result.error"
      ></textarea>
    </label>
  </div>
  <div class="line">
    <input placeholder="Tổng tờ / tờ cuối" v-model="last" /><input
      placeholder="Hoặc số tờ dòng cuối"
      v-model="count"
    /><button :disabled="!result.data" @click="write(result.data!)">
      Chép F</button
    ><button
      v-if="last"
      @click="
        starts += '\n' + inc(last);
        last = '';
      "
    >
      Tiếp {{ inc(last) }}
    </button>
  </div>
</template>
