import type { Metadata } from './catalog';
export type Field = {
  type?: string;
  join?: string;
  key: string;
  label: string;
  slot: number;
  required: boolean;
  options?: string[];
  fallback?: string;
  when?: string;
};
export type Template = {
  meta?: Metadata;
  id: string;
  code: string;
  name: string;
  variant: string;
  source: string;
  version: number;
  body: string;
  fields: Field[];
  papers: string[];
  prefix: string;
  separator: string;
  from?: number;
  to?: number;
  author?: string;
};
export type Values = Record<string, string>;
export type Row = {
  noPapers?: boolean;
  verified?: string;
  values: Values;
  papers: string[];
  manual: string | null;
  extra: string;
  stt: string;
  number: string;
  date: string;
  author: string;
  pages: string;
  note: string;
};
export const blank = (author = ''): Row => ({
  values: {},
  papers: [],
  manual: null,
  extra: '',
  stt: '',
  number: '',
  date: '',
  author,
  pages: '',
  note: '',
});
export const clean = (s = '') => s.trim().replace(/\s+/gu, ' ');
export const fold = (s: string) =>
  clean(s)
    .toLowerCase()
    .normalize('NFD')
    .replace(/\p{M}/gu, '')
    .replaceAll('đ', 'd');
export const unique = (a: string[]) =>
  a
    .map(clean)
    .filter((x, i, b) => x && b.findIndex((y) => fold(y) === fold(x)) === i);
export function shuffle(items: string[]) {
  const a = [...items];
  for (let i = a.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [a[i], a[j]] = [a[j]!, a[i]!];
  }
  return a;
}
export function date(s = '') {
  const m =
    clean(s).match(/^(\d{2})(\d{2})(\d{4})$/) ||
    clean(s).match(/^(\d{1,2})[./ -](\d{1,2})[./ -](\d{4})$/);
  if (!m) return '';
  const [d, n, y] = m.slice(1).map(Number) as [number, number, number];
  const p = new Date(Date.UTC(y, n - 1, d));
  return y >= 1000 && p.getUTCMonth() === n - 1 && p.getUTCDate() === d
    ? [d, n, y].map((x) => String(x).padStart(2, '0')).join('/')
    : '';
}
export const inc = (s: string, n = 1) =>
  s.replace(/\d+/, (x) =>
    String(BigInt(x) + BigInt(n)).padStart(x.length, '0'),
  );
export const tokens = (s: string) => s.split(/\t|\|/).map(clean);
export function parse(t: Template, s: string) {
  let a = tokens(s);
  if (t.code === 'KS' && a.length === 1) {
    const m = clean(s).match(/^(.+?)\s+(\d{8}|\d{1,2}[./-]\d{1,2}[./-]\d{4})$/);
    if (m && t.fields.some((f) => f.key === 'birthDate' || f.key === 'birth')) {
      const salutation = m[1]!.match(/^(ông|bà)\s+/i);
      a = t.fields.map((f) =>
        f.key === 'salutation'
          ? salutation?.[1] || ''
          : f.key === 'birthDate' || f.key === 'birth'
            ? m[2]!
            : f.key === 'fullName' || f.key === 'field1'
              ? m[1]!.slice(
                  t.fields.some((f) => f.key === 'salutation')
                    ? salutation?.[0].length || 0
                    : 0,
                )
              : '',
      );
    }
  }
  return Object.fromEntries(
    t.fields.map((f, i) => {
      const x = a[i] || '';
      return [
        f.key,
        f.key === 'birthDate' || f.type === 'date' ? date(x) || x : x,
      ];
    }),
  );
}
export const active = (f: Field, v: Values) => !f.when || !!clean(v[f.when]);
export const blocked = (s: string) =>
  /\{\{|\}\}|\[[^\]]*\]|theo mẫu hs|tham khảo mẫu|ai tạo|dữ liệu thử nghiệm|ghi chú nội bộ/i.test(
    s,
  );
export function render(t: Template, r: Row) {
  const v: Values = Object.create(null),
    missing: string[] = [];
  if (t.meta) v.year = t.meta.year;
  for (const f of t.fields) {
    if (!active(f, r.values)) continue;
    let x = clean(r.values[f.key]) || f.fallback || '';
    if (f.type === 'year' && x && !/^\d{4}$/.test(x)) missing.push(f.label);
    if (f.key === 'birth' && x && !/^\d{4}$/.test(x)) x = date(x);
    if (f.type === 'list')
      x = x
        .split(';')
        .map(clean)
        .filter(Boolean)
        .join(f.join || '; ');
    if ((f.key === 'birthDate' || f.type === 'date') && x) {
      x = date(x);
      if (!x) missing.push(f.label + ' không hợp lệ');
    }
    if (f.key === 'childNames')
      x = x.split(';').map(clean).filter(Boolean).join('; ');
    if (f.type === 'choice' && x && !f.options?.includes(x))
      missing.push(f.label);
    if (f.type !== 'choice' && f.options?.length && x) {
      const option = f.options.find((o) => fold(o) === fold(x));
      if (option) x = option;
      else if (['title', 'relation'].includes(f.key)) missing.push(f.label);
    }
    if (f.required && !x) missing.push(f.label);
    v[f.key] = x;
  }
  if (v.correctionType === 'khác') {
    v.correctionType = v.other || '';
    if (!v.other) missing.push('Nội dung khác');
  }
  const papers = (t.meta ? r.papers : unique(r.papers)).join(t.separator);
  v.attachments = papers
    ? '(' + (t.prefix ? t.prefix + ': ' : '') + papers + ')'
    : '';
  const body = t.body.replace(/\{\{(\w+)\}\}/g, (raw, k) => {
    const key = t.fields.find((f) => String(f.slot) === k)?.key || k;
    if (key === 'childNames' && t.code === 'CC')
      return v.childNames ? ' cho con ' + v.childNames : '';
    return v[key] ?? (t.fields.some((f) => f.key === key) ? '' : raw);
  });
  let summary =
    r.manual ??
    clean(
      [
        body,
        r.extra,
        t.body.includes('{{attachments}}') ? '' : v.attachments,
      ].join(' '),
    );
  if (t.meta) {
    const { format, year, review } = t.meta;
    const core = clean(body + ' ' + r.extra);
    let end = (format.after || '').replaceAll('{{year}}', year);
    if (
      end.includes(year) &&
      t.body.includes('{{year}}') &&
      core.replace(/\.$/, '').endsWith(year)
    )
      end = '';
    const block =
      papers && format.prefix && !format.provisional
        ? format.prefix + papers + format.suffix
        : '';
    const before = core + block;
    if (before.endsWith('.') && end.startsWith('.')) end = end.slice(1);
    summary = r.manual ?? before + end;
    if (!papers && !r.noPapers)
      missing.push('Chọn giấy tờ hoặc xác nhận không có');
    if (papers && (!format.prefix || format.provisional))
      missing.push('Chọn định dạng giấy tờ đã kiểm chứng');
    if (!papers && /\(\s*(?:hồ sơ\s+)?kèm(?=\s|:)/i.test(summary))
      missing.push('Danh sách giấy tờ không khớp');
    if (papers && (!summary.includes(block) || blocked(papers)))
      missing.push('Kiểm tra giấy tờ');
    if (
      (summary.match(/\(\s*(?:hồ sơ\s+)?kèm(?=\s|:)/gi) || []).length > 1 ||
      /kèm theo dự kiến/i.test(summary)
    )
      missing.push('Trùng hoặc chưa xác minh giấy tờ');
    if ((review || r.manual !== null) && r.verified !== summary)
      missing.push('Xác minh câu và giấy tờ');
  }
  const names = t.fields
    .filter((f) =>
      /name|^woman$|^man$|^party|^subject$|^child|^adoptee$|^applicant$|^parent$/.test(
        f.key.toLowerCase(),
      ),
    )
    .map((f) => v[f.key] || '');
  return { summary, papers, names, missing, values: v };
}
export const profiles: Values = {
  D: 'Trích yếu',
  P: 'Giấy tờ',
  N: 'Họ tên',
  T: 'Tên + ngày sinh',
  BCD: 'B–D',
  ABCDEFG: 'A–G',
  H: 'Từ H',
  F: 'Tờ số',
  custom: 'Tùy chỉnh',
};
export function output(t: Template, r: Row, mode: string, custom = 'D') {
  const p = render(t, r),
    key = mode === 'custom' ? custom : mode;
  const columns = [
    r.stt,
    r.number,
    date(r.date) || r.date,
    p.summary,
    r.author,
    r.pages,
    r.note,
  ];
  let cells = Array.from(key, (k) => columns['ABCDEFG'.indexOf(k)] || '');
  const errors: string[] = [];
  if (!key || (mode === 'custom' && !/^[A-G]+$/.test(key)))
    errors.push('Chọn cột A–G');
  if (key === 'P') cells = [p.papers];
  if (key === 'N' || key === 'T') {
    cells = [...p.names];
    if (key === 'T') cells.push(p.values.birthDate || '');
  }
  if (key === 'H')
    cells = [
      ...t.fields
        .filter((f) => f.key !== 'other')
        .map((f) => p.values[f.key] || ''),
      columns[1]!,
      columns[2]!,
      r.pages,
      p.papers,
      r.author,
      r.note,
    ];
  if (key.includes('D') || key === 'H' || (key === 'P' && t.meta))
    errors.push(...p.missing);
  if (key === 'H' && (r.manual !== null || r.extra))
    errors.push('Vùng H không chứa phần bổ sung hoặc sửa tay');
  if ((key.includes('C') || key === 'H') && r.date && !date(r.date))
    errors.push('Ngày văn bản sai');
  if (
    (['P', 'N', 'T', 'F'].includes(key) && cells.some((x) => !clean(x))) ||
    !cells.some(clean) ||
    (key.includes('D') && !clean(p.summary))
  )
    errors.push('Thiếu dữ liệu');
  if (
    key.includes('D') &&
    r.manual !== null &&
    p.names.filter(Boolean).some((x) => !fold(p.summary).includes(fold(x)))
  )
    errors.push('Kiểm tra lại tên trong trích yếu sửa tay');
  if (cells.some(blocked)) errors.push('Còn biến hoặc ghi chú nội bộ');
  return { cells, error: errors[0] };
}
export function tsv(rows: string[][]) {
  return rows
    .map((a) =>
      a
        .map((s) => {
          let x = s.replace(/\r\n?/g, '\n');
          if (/^\s*[=+\-@]/.test(x)) x = "'" + x;
          return /[\n\t"]/.test(x) ? '"' + x.replaceAll('"', '""') + '"' : x;
        })
        .join('\t'),
    )
    .join('\n');
}
export function ranges(text: string, last: string) {
  const a = text.trim().split(/\r?\n/).map(clean);
  return a.map((x, i) => {
    const next = a[i + 1],
      end = next !== undefined ? String(Number(next) - 1) : last;
    if (
      !/^\d+$/.test(x) ||
      +x < 1 ||
      !Number.isSafeInteger(+x) ||
      (end && (!/^\d+$/.test(end) || +end < +x))
    )
      throw Error('Kiểm tra tờ ở dòng ' + (i + 1));
    return end
      ? x + '-' + end.padStart(x.startsWith('0') ? x.length : 1, '0')
      : '';
  });
}
