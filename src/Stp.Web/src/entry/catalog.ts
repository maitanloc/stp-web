import type { Field, Template } from './engine';
type Counts = Record<string, number>;
type Stats = {
  rows: number;
  paperRowCounts?: Counts;
  commonSets?: { items: string[]; rows: number }[];
};
type Variant = Stats & {
  formats: Counts;
  formatId: string;
  reviewRequired: boolean;
};
type Group = Stats & { variants: Record<string, Variant> };
type Index = Record<string, Record<string, Group>>;
export type Format = {
  prefix: string;
  separator: string;
  suffix: string;
  after: string;
  provisional?: boolean;
};
type Master = Format & {
  fields: Record<string, string>;
  text: string;
  papers: string[];
};
export type Catalog = {
  schemaVersion: string;
  yearIndex: Record<string, { categories: Counts }>;
  categories: Record<string, { label: string }>;
  byYear: Index;
  placeholderByYear: Index;
  byTab: Record<string, Record<string, Counts>>;
  templates: Record<
    string,
    {
      category: string;
      action: string;
      text: string;
      fields: string[];
      flags: string[];
    }
  >;
  formats: Record<string, Format>;
  fieldDefinitions: Record<
    string,
    { label: string; type: string; choices?: string[]; join?: string }
  >;
  paperLabels: Record<string, string>;
  masterFallback: { categories: Record<string, Master> };
};
export type Match = {
  year: string;
  code: string;
  gid: string;
  pool: string;
  action: string;
  kind: string;
};
export type Metadata = {
  year: string;
  gid: string;
  kind: string;
  action: string;
  count: number;
  templateId: string;
  formatId: string;
  format: Format;
  flags: string[];
  review: boolean;
  common: string[][];
  counts: Counts;
  pool: string;
};
const kindOf = (s: string) =>
  s.match(
    /^(?:Hồ sơ |Bản )?(Quyết định|Công văn|Thông báo|Giấy chứng nhận|Trích lục|Tờ trình|Báo cáo|Kế hoạch|Giấy xác nhận|Phiếu|Đơn)/i,
  )?.[1] || 'Trích yếu';
function labels(c: Catalog, stats: Stats[]) {
  const counts: Counts = {},
    common: string[][] = [];
  for (const g of stats) {
    for (const [id, n] of Object.entries(g.paperRowCounts || {}).sort(
      (a, b) => b[1] - a[1],
    )) {
      const label = c.paperLabels[id];
      if (label) counts[label] ??= n;
    }
    for (const set of g.commonSets || []) {
      const names = set.items.map((id) => c.paperLabels[id]!).filter(Boolean);
      if (names.length && !common.some((x) => x.join('|') === names.join('|')))
        common.push(names);
    }
  }
  return { counts, common };
}
export function lookup(c: Catalog, q: Match): Template[] {
  const { year, code, gid, pool } = q;
  const name = c.categories[code]?.label || code;
  if (pool === 'master') {
    const m = c.masterFallback.categories[code];
    if (!m) return [];
    const fields = Object.entries(m.fields).map(([n, label]) => ({
      key:
        code === 'CC'
          ? ['applicant', 'childNames', 'correctionType', 'other'][+n - 1]!
          : code === 'KS' && n === '4'
            ? 'birthDate'
            : n === '1'
              ? 'fullName'
              : 'field' + n,
      label,
      slot: +n,
      required: !(code === 'CC' && ['2', '4'].includes(n)),
    }));
    return [
      {
        id: year + '-master-' + code,
        name,
        code,
        variant: 'Mẫu tổng hợp',
        version: 1,
        source: 'Cấu hình chung',
        fields,
        body: m.text,
        papers: m.papers,
        prefix: m.prefix,
        separator: m.separator,
        meta: {
          pool,
          year,
          gid: '',
          kind: '',
          action: '',
          count: 0,
          templateId: code,
          formatId: 'master',
          format: m,
          flags: [],
          review: true,
          common: [],
          counts: {},
        },
      },
    ];
  }
  const group = (pool === 'placeholder' ? c.placeholderByYear : c.byYear)[
    year
  ]?.[code];
  if (!group) return [];
  const tab = gid ? c.byTab[year]?.[gid] : undefined;
  if (gid && !tab) return [];
  const out: Template[] = [];
  for (const [id, v] of Object.entries(group.variants)) {
    const def = c.templates[id];
    if (!def || def.category !== code) continue;
    const kind = kindOf(def.text);
    if ((q.kind && q.kind !== kind) || (q.action && q.action !== def.action))
      continue;
    const fields: Field[] = def.fields
      .filter((k) => k !== 'year')
      .map((key, i) => {
        const f = c.fieldDefinitions[key]!;
        return {
          key,
          slot: i + 1,
          label: f.label,
          type: f.type,
          options: f.choices,
          join: f.join,
          required: true,
        };
      });
    const { counts, common } = labels(c, [v, group]);
    for (const [fid, n] of Object.entries(v.formats)) {
      const count = tab ? tab[id + '|' + fid] || 0 : n;
      if (!count) continue;
      const format = c.formats[fid]!;
      const flags = def.flags || [];
      const meta = {
        year,
        gid,
        kind,
        action: def.action,
        count,
        templateId: id,
        formatId: fid,
        format,
        flags,
        review:
          v.reviewRequired ||
          !!flags.length ||
          !!format.provisional ||
          pool !== 'year',
        common,
        counts,
        pool,
      };
      out.push({
        id: [year, gid, pool, id, fid].join(':'),
        code,
        name,
        version: 1,
        source: count + ' dòng · ' + year,
        fields,
        variant:
          def.action +
          ' · ' +
          count +
          ' · ' +
          def.text.replace(
            /\{\{(\w+)\}\}/g,
            (_, k) => c.fieldDefinitions[k]?.label || k,
          ) +
          ' · ' +
          (format.provisional
            ? 'dự kiến'
            : format.prefix + format.separator + format.suffix + format.after ||
              'không ngoặc'),
        body: def.text,
        papers: Object.keys(counts),
        prefix: format.prefix,
        separator: format.separator,
        meta,
      });
    }
  }
  return out.sort((a, b) => {
    const left = a.meta!,
      right = b.meta!;
    const x = group.variants[left.templateId]!,
      y = group.variants[right.templateId]!;
    return (
      (!tab && y.rows - x.rows) ||
      right.count - left.count ||
      Number(right.formatId === y.formatId) -
        Number(left.formatId === x.formatId)
    );
  });
}
