<script setup lang="ts">
import { ref } from 'vue';
import { output, type Row, type Template } from './engine';
import { request } from '../api/client';
import { teamIdentity } from '../composables/useTeamIdentity';
const props = defineProps<{ t: Template; rows: Row[] }>();
const start = ref<number>(),
  message = ref(''),
  busy = ref(false);
async function send() {
  const m = props.t.meta,
    first = start.value;
  if (
    !m?.gid ||
    m.pool !== 'year' ||
    m.format.provisional ||
    !first ||
    !Number.isInteger(first) ||
    first < 2 ||
    !props.rows.length ||
    props.rows.length > 1000
  )
    return (message.value = 'Kiểm tra năm, sheet, mẫu và dòng đích');
  const lines = [];
  for (const [i, row] of props.rows.entries()) {
    const o = output(props.t, row, 'D');
    if (o.error) return (message.value = 'Dòng ' + (i + 1) + ' · ' + o.error);
    lines.push(o.cells[0]!);
  }
  if (
    !window.confirm(
      'Ghi ' +
        lines.length +
        ' dòng liên tiếp vào ô trống ' +
        m.year +
        ' · gid ' +
        m.gid +
        ' · D' +
        first +
        ':D' +
        (first + lines.length - 1) +
        '?\n' +
        lines.slice(0, 3).join('\n'),
    )
  )
    return;
  busy.value = true;
  try {
    const result = await request<{ lines: string[] }>('/api/entry/sheets', {
      method: 'POST',
      headers: { 'X-Entry-Session': teamIdentity.value?.id || '' },
      body: {
        year: m.year,
        gid: m.gid,
        code: props.t.code,
        templateId: m.templateId,
        formatId: m.formatId,
        start: first,
        lines,
      },
    });
    if (JSON.stringify(result.lines) !== JSON.stringify(lines)) throw Error();
    message.value = 'Đã đối chiếu ' + lines.length + ' dòng trên Sheets';
  } catch {
    message.value =
      'Chưa xác nhận ghi. Kiểm tra cấu hình, ô đích và dữ liệu trên Sheets trước khi thử lại.';
  } finally {
    busy.value = false;
  }
}
</script>
<template>
  <details>
    <summary>Ghi trích yếu vào Sheets · chỉ cột D trống</summary>
    <div class="line">
      <input
        aria-label="Dòng bắt đầu"
        type="number"
        min="2"
        placeholder="Dòng bắt đầu"
        v-model="start"
      /><button :disabled="busy" @click="send">Kiểm tra và ghi</button>
    </div>
    <small role="status">{{ message }}</small>
  </details>
</template>
