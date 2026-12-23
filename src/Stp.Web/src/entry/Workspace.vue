<script setup lang="ts">
import {
  computed,
  ref,
  watch,
  nextTick,
  onMounted,
  onBeforeUnmount,
} from 'vue';
import {
  Pin,
  ArrowRight,
  Copy,
  Undo2,
  History,
  Settings2,
  ExternalLink,
  PictureInPicture2,
  ArrowLeftRight,
  PanelLeft,
  Command,
  RotateCcw,
} from '@lucide/vue';
import { request } from '../api/client';
import { teamIdentity } from '../composables/useTeamIdentity';
import { useVoiceInput } from '../composables/useVoiceInput';
import { shallowRef } from 'vue';
import { lookup, type Catalog } from './catalog';
import SheetsWrite from './SheetsWrite.vue';
const catalog = shallowRef<Catalog>();

import {
  active,
  blank,
  date,
  fold,
  inc,
  output,
  parse,
  profiles,
  render,
  shuffle,
  tsv,
} from './engine';
import type { Row, Template, Values } from './engine';
import Papers from './Papers.vue';
import Batch from './Batch.vue';
import Builder from './Builder.vue';
import Toolbox from './Toolbox.vue';
import { useMini } from './mini';
import './workspace.css';
const { host, compact, toggle } = useMini();
watch(host, () => focus());
const account = teamIdentity.value?.id;
const key = 'stp.entry.3.' + account;
function read<T>(suffix: string, fallback: T): T {
  try {
    return (
      JSON.parse(sessionStorage.getItem(key + suffix) || 'null') ?? fallback
    );
  } catch {
    return fallback;
  }
}
const status = ref(''),
  manualCopy = ref(''),
  busy = ref(false),
  root = ref<HTMLElement>();
let timer: number;
function notify(msg: string) {
  status.value = msg;
  clearTimeout(timer);
  timer = window.setTimeout(() => (status.value = ''), 3300);
}
const templates = ref<Template[]>(read('.templates', []));
function merge(list: Template[]) {
  const byId = new Map([...templates.value, ...list].map((x) => [x.id, x]));
  templates.value = Array.from(byId.values());
  if (account)
    sessionStorage.setItem(key + '.templates', JSON.stringify(templates.value));
}
onMounted(async () => {
  try {
    const c = await request<Catalog>('/api/entry/catalog');
    if (!c.byYear) throw Error();
    catalog.value = c;
    if (!state.value.id) choose(variants.value[0]?.id || '');
    focus();
  } catch {
    notify('Chưa tải được nguồn JSON');
  }
  try {
    const all: Template[] = [];
    for (;;) {
      const page = await request<Template[]>(
        '/api/entry/templates?skip=' + all.length,
      );
      all.push(...page);
      if (page.length < 100) break;
    }
    merge(all);
  } catch {
    notify('Dùng mẫu đã tải trên máy');
  }
});
const initial = {
  id: '',
  code: 'KS',
  gid: '',
  kind: '',
  action: '',
  pool: 'year',
  year: '2002',
  box: '',
  file: '',
  row: blank(),
  line: '',
  pins: [] as string[],
};
const state = ref(read('.draft', initial));
const row = computed({
  get: () => state.value.row,
  set: (x) => (state.value.row = x),
});
const categories = computed(() =>
  state.value.pool === 'admin'
    ? [...new Map(templates.value.map((x) => [x.code, x.name])).entries()]
    : Object.entries(catalog.value?.categories || {}).map(([code, c]) => [
        code,
        c.label,
      ]),
);
const candidates = computed(() => {
  const { year, code, pool, gid } = state.value;
  if (pool === 'admin')
    return templates.value.filter(
      (x) =>
        x.code === code && (x.from || 0) <= +year && (x.to || 9999) >= +year,
    );
  return catalog.value
    ? lookup(catalog.value, { year, code, pool, gid, kind: '', action: '' })
    : [];
});
const tabs = computed(() => {
  const { year, code } = state.value,
    c = catalog.value;
  return Object.entries(c?.byTab[year] || {})
    .filter(([, map]) =>
      Object.keys(map).some(
        (pair) => c?.templates[pair.split('|')[0]!]?.category === code,
      ),
    )
    .map(([gid]) => gid);
});
const kinds = computed(() => [
  ...new Set(candidates.value.map((x) => x.meta?.kind).filter(Boolean)),
]);
const operations = computed(() => [
  ...new Set(
    candidates.value
      .filter((x) => !state.value.kind || x.meta?.kind === state.value.kind)
      .map((x) => x.meta?.action)
      .filter(Boolean),
  ),
]);
const variants = computed(() =>
  candidates.value.filter(
    (x) =>
      (!state.value.kind || state.value.kind === x.meta?.kind) &&
      (!state.value.action || state.value.action === x.meta?.action),
  ),
);
const t = computed<Template>(
  () =>
    variants.value.find((x) => x.id === state.value.id) || {
      id: '',
      code: state.value.code,
      name: '',
      source: 'Chưa có dữ liệu',
      fields: [],
      body: '',
      version: 0,
      variant: '',
      papers: [],
      prefix: '',
      separator: '',
    },
);
const current = computed(() => render(t.value, row.value));
const prefsDefault = {
  snippets: [] as string[],
  syncHistory: false,
  restore: false,
  auto: false,

  pin: false,
  mode: 'D',
  columns: 'D',
  sets: {} as Record<string, Record<string, string[]>>,
  links: {} as Values,
  shortcuts: {
    next: 'Ctrl+Enter',
    summary: 'Alt+C',
    shuffle: 'Alt+R',
    prev: 'Alt+D',
    clear: 'Alt+N',
    mini: 'Alt+M',
    tools: 'Ctrl+K',
    undo: 'Ctrl+Z',
    redo: 'Ctrl+Shift+Z',
  } as Values,
};
function getPrefs() {
  try {
    return account ? JSON.parse(localStorage.getItem(key) || 'null') : null;
  } catch {
    return null;
  }
}
const prefs = ref<typeof prefsDefault>({ ...prefsDefault, ...getPrefs() });
const sets = computed({
  get: () => prefs.value.sets[t.value.code] || {},
  set: (v) => (prefs.value.sets[t.value.code] = v),
});
const history = ref<{ id: string; row: Row }[]>([]);
const voice = useVoiceInput({ onFinal: (s) => split(s), onError: notify });
async function sync(
  kind: 'history' | 'draft' | 'preferences',
  method: 'GET' | 'PUT' | 'DELETE',
  body?: unknown,
) {
  if (!account) return;
  if (method === 'DELETE' && !window.confirm('Xóa dữ liệu này trên tài khoản?'))
    return;
  if (
    method === 'GET' &&
    !window.confirm('Thay dữ liệu trong phiên bằng bản trên tài khoản?')
  )
    return;
  try {
    const data = await request<string[]>('/api/entry/account/' + kind, {
      method,
      headers: { 'X-Entry-Session': account },
      body,
    });
    if (method === 'GET') {
      if (!data?.length) return notify('Chưa có bản lưu');
      const items = data.map((s) => JSON.parse(s));
      if (kind === 'history') history.value = items;
      else if (kind === 'draft' && items[0]?.year && items[0]?.row)
        state.value = items[0];
      else if (kind === 'preferences')
        prefs.value = { ...prefsDefault, ...items[0], syncHistory: false };
      else return notify('Mẫu chưa tải');
    }
    if (kind !== 'history' || method !== 'PUT') notify('Đã cập nhật');
  } catch {
    notify('Chưa đồng bộ được ' + kind);
  }
}
const previous = computed(() => history.value.find((x) => x.id === t.value.id));
const signatures = computed(
  () =>
    new Set(
      history.value
        .filter((x) => x.id === t.value.id)
        .map((x) => render(t.value, x.row).summary),
    ),
);
const duplicate = computed(() => signatures.value.has(current.value.summary));
const page = ref('form'),
  settings = ref(false),
  collapsed = ref(false),
  search = ref('');
const back: string[] = [],
  forward: string[] = [];
let snapshot = JSON.stringify(state.value);
watch(
  state,
  () => {
    const s = JSON.stringify(state.value);
    if (s === snapshot) return;
    back.push(snapshot);
    if (back.length > 120) back.shift();
    forward.length = 0;
    snapshot = s;
  },
  { deep: true },
);
function undo(redo = false) {
  const target = (redo ? forward : back).pop();
  if (!target) return;
  (redo ? back : forward).push(snapshot);
  snapshot = target;
  state.value = JSON.parse(target);
}
function persist() {
  if (!account) return;
  try {
    if (prefs.value.restore)
      sessionStorage.setItem(key + '.draft', JSON.stringify(state.value));
    else sessionStorage.removeItem(key + '.draft');
  } catch {
    notify('Không thể lưu nháp');
  }
}
watch(state, persist, { deep: true });
watch(
  prefs,
  () => {
    persist();
    if (account)
      try {
        localStorage.setItem(key, JSON.stringify(prefs.value));
      } catch {
        notify('Không lưu được tùy chọn');
      }
  },
  { deep: true },
);
onBeforeUnmount(() => {
  persist();
  clearTimeout(timer);
});
function choose(id: string) {
  const next = variants.value.find((x) => x.id === id);
  const old = state.value.id;
  if (old !== id) {
    const same =
      old.split(':').slice(0, -1).join(':') ===
        id.split(':').slice(0, -1).join(':') && id.includes(':');
    if (!same) {
      row.value = blank(next?.author);
      state.value.pins = [];
      state.value.line = '';
    }
    row.value.manual = null;
    row.value.verified = '';
  }
  state.value.id = next?.id || '';
  focus();
}
function filterBy(
  key: 'year' | 'gid' | 'code' | 'pool' | 'kind' | 'action',
  value: string,
) {
  const s = state.value;
  if (key === 'year') {
    s.gid = '';
    s.pool = 'year';
  }
  if (key === 'pool') s.gid = '';
  if (key !== 'action') {
    s.action = '';
    if (key !== 'kind') s.kind = '';
  }
  s[key] = value;
  if (
    key === 'pool' &&
    value === 'admin' &&
    !categories.value.some((x) => x[0] === s.code)
  )
    s.code = categories.value[0]?.[0] || '';
  choose(variants.value[0]?.id || '');
}
function saved(x: Template) {
  merge([x]);
  filterBy('pool', 'admin');
  filterBy('code', x.code);
  choose(x.id);
  page.value = 'form';
}
function pin(k: string) {
  const a = state.value.pins;
  state.value.pins = a.includes(k) ? a.filter((x) => x !== k) : [...a, k];
}
function focus() {
  nextTick(() =>
    root.value?.querySelector<HTMLInputElement>('[data-first]')?.focus(),
  );
}
function reset(advance = false) {
  const old = row.value,
    n = blank(t.value.author);
  for (const k of state.value.pins) {
    if (k in n) Object.assign(n, { [k]: old[k as keyof Row] });
    else n.values[k] = old.values[k] || '';
  }
  if (advance && prefs.value.auto) n.number = inc(old.number);
  if (prefs.value.pin) n.papers = [...old.papers];
  row.value = n;
  state.value.line = '';
  focus();
}
function restore(x = previous.value) {
  if (x) {
    row.value = JSON.parse(JSON.stringify(x.row));
    if (
      row.value.manual ===
      render(t.value, { ...row.value, manual: null }).summary
    )
      row.value.manual = null;
    state.value.line = '';
    page.value = 'form';
  }
}
const incoming = ref<Values>({});
function pasteLine(e: ClipboardEvent) {
  const s = e.clipboardData?.getData('text/plain').trimEnd();
  if (!s || !/[\r\n]/.test(s)) return;
  e.preventDefault();
  incoming.value[t.value.id] = s;
  page.value = 'batch';
}
function split(s: string) {
  state.value.line = s;
  const parsed = parse(t.value, s);
  for (const [k, x] of Object.entries(parsed))
    if (x || !state.value.pins.includes(k)) row.value.values[k] = x;
  row.value.manual = null;
}
function swap() {
  const [a, b] = t.value.fields.filter((f) =>
    /Name|^woman$|^man$|^party/.test(f.key),
  );
  if (a && b) {
    const v = row.value.values;
    [v[a.key], v[b.key]] = [v[b.key] || '', v[a.key] || ''];
  }
}
async function write(s: string) {
  if (busy.value) return false;
  busy.value = true;
  manualCopy.value = '';
  try {
    await (host.value || window).navigator.clipboard.writeText(s);
    notify('Đã sao chép');
    return true;
  } catch {
    manualCopy.value = s;
    nextTick(() =>
      root.value
        ?.querySelector<HTMLTextAreaElement>('.fallback textarea')
        ?.select(),
    );
    return false;
  } finally {
    busy.value = false;
  }
}
async function copy(advance = false, mode = prefs.value.mode) {
  if (!t.value.id || !variants.value.some((x) => x.id === t.value.id))
    return notify('Chọn mẫu phù hợp với năm');
  const o = output(t.value, row.value, mode, prefs.value.columns);
  if (o.error) return notify(o.error);
  const rendered = current.value.summary;
  const saved = JSON.stringify(state.value);
  if (!(await write(tsv([o.cells])))) return;
  const entry = JSON.parse(saved);
  const snapshotRow = {
    id: entry.id,
    row: { ...entry.row, manual: rendered },
  };
  history.value.unshift(snapshotRow);
  if (prefs.value.syncHistory) void sync('history', 'PUT', snapshotRow);
  if (history.value.length > 1000) history.value.pop();
  if (saved !== JSON.stringify(state.value)) return;
  if (advance) reset(true);
}
const actions: Record<string, () => unknown> = {
  next: () => copy(true),
  summary: () => copy(false, 'D'),
  shuffle: () => (row.value.papers = shuffle(row.value.papers)),
  prev: () => restore(),
  clear: () => reset(),
  mini: () => toggle(),
  tools: () => {
    page.value = page.value === 'tools' ? 'form' : 'tools';
    search.value = '';
    nextTick(() =>
      root.value?.querySelector<HTMLInputElement>('[data-command]')?.focus(),
    );
  },
  undo: () => undo(),
  redo: () => undo(true),
};
const labels: Values = {
  next: 'Chép và nhập tiếp',
  summary: 'Chép trích yếu',
  shuffle: 'Đảo giấy tờ',
  prev: 'Dòng trước',
  clear: 'Tạo mới',
  mini: 'Cửa sổ nổi',
  tools: 'Công cụ',
  undo: 'Hoàn tác',
  redo: 'Làm lại',
};
function keys(e: KeyboardEvent) {
  if (e.isComposing || e.keyCode === 229) {
    e.stopPropagation();
    return;
  }
  if (
    e.target &&
    (e.target as HTMLElement).matches('textarea,input:not([data-step])') &&
    e.ctrlKey &&
    e.key.toLowerCase() === 'z'
  )
    return;
  if (e.key === 'Escape') {
    page.value = 'form';
    settings.value = false;
    manualCopy.value = '';
    return;
  }
  const chord = [
    e.ctrlKey ? 'Ctrl' : '',
    e.altKey ? 'Alt' : '',
    e.shiftKey ? 'Shift' : '',
    e.key,
  ]
    .filter(Boolean)
    .join('+');
  const id = Object.keys(actions).find(
    (k) => prefs.value.shortcuts[k]?.toLowerCase() === chord.toLowerCase(),
  );
  if (
    id &&
    (['form', 'tools'].includes(page.value) || id === 'tools' || id === 'mini')
  ) {
    e.preventDefault();
    e.stopPropagation();
    actions[id]!();
    return;
  }
  if (
    e.key === 'Enter' &&
    !e.ctrlKey &&
    page.value === 'form' &&
    (e.target as HTMLElement).matches('input[data-step]')
  ) {
    e.preventDefault();
    const fields = Array.from(
      root.value!.querySelectorAll<HTMLInputElement>('input[data-step]'),
    ).filter((x) => x.offsetWidth);
    fields[
      fields.indexOf(e.target as HTMLInputElement) + (e.shiftKey ? -1 : 1)
    ]?.focus();
  }
}
const hint = computed(() => {
  if (t.value.code !== 'ĐKKH') return '';
  const y = +state.value.year;
  return [2007, 2008, 2011, 2012, 2013, 2014].includes(y)
    ? 'Số/UBT'
    : [2015, 2016].includes(y)
      ? '01:01/' + y
      : '';
});
const flagNames: Values = {
  manualText: 'Nhập tay theo văn bản',
  freeValue: 'Giá trị tự do',
  checkEnding: 'Kiểm tra phần kết',
  sourceWording: 'Kiểm tra câu gốc',
  placeholder: 'Chưa biên',
  unspecifiedRole: 'Chưa xác định vai trò',
  singleParty: 'Một bên',
};
const meta = {
  number: 'Số, ký hiệu',
  date: 'Ngày văn bản',
  author: 'Tác giả',
  pages: 'Tờ số',
  stt: 'STT',
  note: 'Ghi chú',
};
function importYears(s: string) {
  for (const line of s.split(/\r?\n/)) {
    const [year, id, url] = line.split('\t');
    const file = (id || url || '').match(/[-\w]{25,}/)?.[0];
    if (!file || !year) continue;
    for (const y of year === '1986-1989'
      ? [1986, 1987, 1988, 1989]
      : [Number(year)])
      if (y >= 1986 && y <= 2026) prefs.value.links[y] = file;
  }
}
const link = computed(() => {
  const id = prefs.value.links[state.value.year]?.match(/[-\w]{25,}/)?.[0];
  return (
    (id
      ? 'https://docs.google.com/spreadsheets/d/'
      : 'https://sheets.google.com/') +
    (id
      ? id + '/edit' + (state.value.gid ? '#gid=' + state.value.gid : '')
      : '')
  );
});
const preview = computed(() =>
  output(t.value, row.value, prefs.value.mode, prefs.value.columns),
);
const value = (e: Event) => (e.target as HTMLInputElement).value;
</script>
<template>
  <div class="entry-anchor" :class="{ collapsed }">
    <button v-if="host" class="btn" @click="toggle">
      Đưa cửa sổ nổi về đây
    </button>
    <Teleport :to="host?.document.body || 'body'" :disabled="!host">
      <div
        ref="root"
        tabindex="-1"
        class="se"
        :class="{ compact, detached: host }"
        @keydown="keys"
      >
        <header class="line">
          <button
            title="Thu gọn thanh bên"
            v-if="!compact"
            @click="collapsed = !collapsed"
          >
            <PanelLeft :size="16" />
          </button>
          <select
            aria-label="Năm"
            :value="state.year"
            @change="filterBy('year', value($event))"
          >
            <option v-for="y in Object.keys(catalog?.yearIndex || {})" :key="y">
              {{ y }}
            </option>
          </select>
          <select
            aria-label="Thể loại"
            :value="state.code"
            @change="filterBy('code', value($event))"
          >
            <option
              v-for="[code, name] in categories"
              :key="code"
              :value="code"
            >
              {{ name }}
              {{
                state.pool === 'year'
                  ? catalog?.yearIndex[state.year]?.categories[code!] || '—'
                  : ''
              }}
            </option>
          </select>
          <select
            aria-label="Mẫu"
            :value="t.id"
            @change="choose(value($event))"
            style="max-width: 220px"
          >
            <option v-if="!t.id" value="">Chưa có dữ liệu</option>
            <option v-for="v in variants" :key="v.id" :value="v.id">
              {{ v.variant }}
            </option>
          </select>
          <template v-if="!compact"
            ><input v-model="state.box" placeholder="Hộp cũ" /><input
              v-model="state.file"
              placeholder="Hồ sơ số"
            /><a :href="link" target="_blank" rel="noopener"
              ><ExternalLink :size="14" /> Sheets</a
            ></template
          >
          <button title="Cửa sổ nổi" @click="toggle">
            <PictureInPicture2 :size="16" /><span v-if="!compact"
              >Cửa sổ nổi</span
            >
          </button>
          <button title="Cài đặt" @click="settings = !settings">
            <Settings2 :size="16" />
          </button>
        </header>
        <section v-if="settings">
          <div class="line">
            <label
              ><input type="checkbox" v-model="prefs.restore" /> Khôi phục nháp
              trong tab này</label
            ><label
              ><input type="checkbox" v-model="prefs.auto" /> Tăng số văn
              bản</label
            >
            <button @click="history = []">Xóa lịch sử</button
            ><button
              v-if="teamIdentity?.role === 'admin'"
              @click="
                page = 'builder';
                settings = false;
              "
            >
              Quản lý mẫu
            </button>
            <button @click="settings = false">Đóng</button>
          </div>
          <label
            >Liên kết Sheets năm {{ state.year
            }}<input
              v-model="prefs.links[state.year]"
              placeholder="Dán URL hoặc ID"
          /></label>
          <details>
            <summary>Nhập liên kết năm từ cấu hình</summary>
            <textarea
              placeholder="Dán A–C từ Cấu hình nhập liệu"
              @change="importYears(value($event))"
            ></textarea>
          </details>
          <details v-if="account">
            <summary>Bản lưu riêng trên máy chủ</summary>
            <label
              ><input type="checkbox" v-model="prefs.syncHistory" /> Lưu lịch sử
              khi sao chép thành công (gồm dữ liệu cá nhân)</label
            >
            <div class="line">
              <button @click="sync('draft', 'PUT', state)">Lưu nháp</button
              ><button @click="sync('draft', 'GET')">Mở nháp</button
              ><button @click="sync('draft', 'DELETE')">Xóa nháp</button>
            </div>
            <div class="line">
              <button @click="sync('preferences', 'PUT', prefs)">
                Lưu tùy chọn và bộ</button
              ><button @click="sync('preferences', 'GET')">
                Tải tùy chọn và bộ</button
              ><button @click="sync('preferences', 'DELETE')">
                Xóa tùy chọn
              </button>
            </div>
            <div class="line">
              <button @click="sync('history', 'GET')">
                Tải 50 dòng đã chép</button
              ><button @click="sync('history', 'DELETE')">
                Xóa lịch sử máy chủ
              </button>
            </div>
          </details>
          <details>
            <summary>Phím tắt</summary>
            <div class="grid">
              <label v-for="(label, k) in labels" :key="k"
                >{{ label }}<input v-model="prefs.shortcuts[k]"
              /></label>
            </div>
          </details>
        </section>
        <div class="line filters">
          <select
            aria-label="Nguồn"
            :value="state.pool"
            @change="filterBy('pool', value($event))"
          >
            <option value="year">Theo năm</option>
            <option value="placeholder">Khung chưa biên</option>
            <option value="master">Cấu hình chung</option>
            <option value="admin">Mẫu quản trị</option>
          </select>
          <input
            v-if="state.pool === 'year'"
            aria-label="GID"
            list="entry-tabs"
            placeholder="gid sheet"
            :value="state.gid"
            @change="
              filterBy(
                'gid',
                value($event).match(/(?:gid=|^)(\d+)/)?.[1] ||
                  value($event).trim(),
              )
            "
          />
          <datalist id="entry-tabs">
            <option v-for="tab in tabs" :key="tab" :value="tab" />
          </datalist>
          <select
            v-if="kinds.length"
            :value="state.kind"
            aria-label="Loại văn bản"
            @change="filterBy('kind', value($event))"
          >
            <option value="">Loại văn bản</option>
            <option v-for="k in kinds" :key="k">{{ k }}</option>
          </select>
          <select
            v-if="operations.length"
            :value="state.action"
            aria-label="Nghiệp vụ"
            @change="filterBy('action', value($event))"
          >
            <option value="">Nghiệp vụ</option>
            <option v-for="a in operations" :key="a">{{ a }}</option>
          </select>
        </div>
        <nav class="line">
          <button :class="{ chip: page === 'form' }" @click="page = 'form'">
            Nhập nhanh
          </button>
          <button
            v-if="!compact"
            :class="{ chip: page === 'batch' }"
            @click="page = 'batch'"
          >
            Hàng loạt
          </button>
          <button @click="page = 'tools'">
            <Command :size="14" /> Công cụ <kbd v-if="!compact">Ctrl K</kbd>
          </button>
          <button @click="page = 'history'">
            <History :size="14" /> {{ history.length }}
          </button>
          <small v-if="!compact">{{ t.code }} · {{ t.source }}</small>
        </nav>
        <section v-if="!t.id">
          Chưa có dữ liệu phù hợp. Kiểm tra năm, loại và gid hoặc chọn nguồn
          khác.
        </section>
        <div v-if="t.id" v-show="page === 'form'" class="work">
          <section>
            <div class="bar">
              <strong>Thông tin văn bản</strong
              ><button
                v-if="
                  t.fields.filter((f) =>
                    /Name|^woman$|^man$|^party/.test(f.key),
                  ).length > 1
                "
                @click="swap"
              >
                <ArrowLeftRight :size="14" /> Đổi vị trí
              </button>
            </div>
            <label
              >Nhập một dòng<input
                data-first
                @paste="pasteLine"
                data-step
                :value="state.line"
                :placeholder="
                  t.code === 'KS'
                    ? 'Nguyễn Minh Anh 12052001'
                    : t.fields.map((f) => f.label).join(' | ')
                "
                @input="
                  !($event as InputEvent).isComposing && split(value($event))
                "
                @compositionend="split(value($event))"
            /></label>
            <template v-for="f in t.fields" :key="f.key">
              <label
                v-if="
                  active(f, row.values) &&
                  (f.key !== 'other' || row.values.correctionType === 'khác')
                "
                >{{ f.label }}{{ f.required ? ' *' : '' }}
                <span class="line"
                  ><input
                    data-step
                    v-model="row.values[f.key]"
                    :placeholder="
                      f.key === 'birthDate' || f.type === 'date'
                        ? 'dd/mm/yyyy'
                        : t.code === 'GCLH'
                          ? 'Có thể ghi tên nước ngoài trong ngoặc'
                          : f.fallback
                    "
                    @blur="
                      (f.key === 'birthDate' || f.type === 'date') &&
                      (row.values[f.key] =
                        date(row.values[f.key]) || row.values[f.key] || '')
                    " /><button
                    :title="'Ghim ' + f.label"
                    :class="{ chip: state.pins.includes(f.key) }"
                    @click.prevent="pin(f.key)"
                  >
                    <Pin :size="14" /></button
                ></span>
                <span class="line" v-if="f.options"
                  ><button
                    v-for="x in f.options"
                    :key="x"
                    :class="{ chip: row.values[f.key] === x }"
                    @click.prevent="row.values[f.key] = x"
                  >
                    {{ x }}
                  </button></span
                >
              </label>
            </template>
            <details :open="!compact">
              <summary>Thông tin bổ sung</summary>
              <div class="grid">
                <label v-for="(label, k) in meta" :key="k"
                  >{{ label
                  }}<span class="line"
                    ><input
                      data-step
                      :placeholder="k === 'number' ? hint : ''"
                      v-model="row[k]"
                      @blur="
                        k === 'date' && (row.date = date(row.date) || row.date)
                      " /><button
                      :title="'Ghim ' + label"
                      :class="{ chip: state.pins.includes(k) }"
                      @click.prevent="pin(k)"
                    >
                      <Pin :size="13" /></button></span
                ></label>
              </div>
              <label
                >Nội dung thêm<input data-step v-model="row.extra"
              /></label>
            </details>
          </section>
          <div class="right">
            <section>
              <div class="bar">
                <strong>Trích yếu</strong
                ><small
                  :class="{ warn: duplicate || current.missing.length }"
                  >{{
                    duplicate
                      ? 'Trùng trong lịch sử'
                      : current.missing[0] || 'Đủ trường'
                  }}</small
                ><button title="Khôi phục theo mẫu" @click="row.manual = null">
                  <RotateCcw :size="14" />
                </button>
              </div>
              <div v-if="t.meta?.review || row.manual !== null">
                <small class="warn"
                  >{{ t.meta?.flags.map((f) => flagNames[f] || f).join(' · ') }}
                  {{
                    t.meta?.format.provisional ? 'Định dạng dự kiến' : ''
                  }}</small
                >
                <label
                  ><input
                    type="checkbox"
                    :checked="
                      !!row.verified && row.verified === current.summary
                    "
                    @change="
                      row.verified =
                        row.verified === current.summary ? '' : current.summary
                    "
                  />
                  Đã đối chiếu câu và giấy tờ</label
                >
              </div>
              <textarea
                aria-label="Trích yếu"
                class="result"
                :value="current.summary"
                @input="row.manual = value($event)"
                rows="3"
              ></textarea>
              <small v-if="row.manual !== null" class="warn"
                >Đang sửa tay · khôi phục để tự cập nhật</small
              >
            </section>
            <SheetsWrite v-if="t.meta?.gid" :t="t" :rows="[row]" />
            <Papers
              :key="t.id"
              :template="t"
              :compact="compact"
              :previous="previous?.row.papers"
              v-model="row.papers"
              v-model:sets="sets"
              v-model:pin="prefs.pin"
              v-model:none="row.noPapers"
            />
          </div>
        </div>
        <KeepAlive :max="5"
          ><Batch
            v-if="t.id && page === 'batch'"
            :key="t.id"
            :t="t"
            :base="row"
            v-model:incoming="incoming[t.id]"
            :write="write"
            :mode="prefs.mode"
            :custom="prefs.columns"
        /></KeepAlive>
        <Builder
          v-if="page === 'builder' && teamIdentity?.role === 'admin'"
          :key="t.id"
          :t="t"
          @saved="saved"
        />
        <section v-if="page === 'history'">
          <strong>Lịch sử trong phiên</strong>
          <p v-if="!previous">Chưa sao chép văn bản nào.</p>
          <button
            v-for="(h, i) in history.filter((x) => x.id === t.id)"
            :key="i"
            @click="restore(h)"
          >
            {{ render(t, h.row).summary }}
          </button>
        </section>
        <section v-if="t.id && page === 'tools'">
          <input data-command v-model="search" placeholder="Tìm lệnh" />
          <div class="line">
            <button
              v-for="(label, k) in labels"
              :key="k"
              v-show="fold(label).includes(fold(search))"
              @click="actions[k]!()"
            >
              {{ label }} <kbd>{{ prefs.shortcuts[k] }}</kbd>
            </button>
          </div>
          <button v-if="voice.supported.value" @click="voice.toggle()">
            {{
              voice.listening.value
                ? 'Dừng nghe'
                : 'Đọc một dòng bằng giọng nói'
            }}
          </button>
          <Toolbox
            :write="write"
            :t="t"
            v-model="row"
            :original="state.line"
            v-model:snippets="prefs.snippets"
            @done="page = 'form'"
          />
        </section>
        <div v-if="manualCopy" class="fallback">
          <strong>Clipboard bị từ chối · chọn và sao chép thủ công</strong
          ><textarea readonly :value="manualCopy"></textarea
          ><button @click="manualCopy = ''">Đóng</button>
        </div>
        <div role="status" v-if="status" class="notice">{{ status }}</div>
        <footer v-if="t.id && (page === 'form' || page === 'batch')">
          <div class="line">
            <select v-model="prefs.mode" aria-label="Kiểu sao chép">
              <option v-for="(name, k) in profiles" :key="k" :value="k">
                {{ compact && k === 'D' ? 'Cột D' : name }}
              </option>
            </select>
            <input
              v-if="prefs.mode === 'custom'"
              v-model="prefs.columns"
              placeholder="VD BDF"
            />
            <small
              v-if="!['D', 'P', 'N', 'T', 'F'].includes(prefs.mode)"
              class="warn"
              >Kiểm tra cột đích và công thức trước khi dán</small
            >
            <details v-if="page === 'form' && !compact">
              <summary>Xem trước Sheets</summary>
              <pre>{{ tsv([preview.cells]) }}</pre>
            </details>
          </div>
          <div v-if="page === 'form'" class="line">
            <button title="Dòng trước" @click="restore()">
              <History :size="16" /><span v-if="!compact">Dòng trước</span>
            </button>
            <button title="Hoàn tác" @click="undo()">
              <Undo2 :size="16" />
            </button>
            <button v-if="!compact" @click="reset()">Xóa ô chưa ghim</button>
            <button title="Sao chép" @click="copy()">
              <Copy :size="15" /><span v-if="!compact">Sao chép</span>
            </button>
            <button class="primary" :disabled="busy" @click="copy(true)">
              {{ compact ? 'Chép và tiếp' : 'Sao chép và nhập tiếp' }}
              <kbd v-if="!compact">{{ prefs.shortcuts.next }}</kbd><ArrowRight
                :size="15"
              />
            </button>
          </div>
        </footer>
      </div>
    </Teleport>
  </div>
</template>
