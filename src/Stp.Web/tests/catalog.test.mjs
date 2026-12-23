import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync, existsSync } from 'node:fs';
import vm from 'node:vm';
import { lookup } from '../src/entry/catalog.ts';
import { blank, render, parse, output, shuffle } from '../src/entry/engine.ts';
const path =
  process.env.STP_CATALOG ||
  new URL('../../../.private/entry.json', import.meta.url);
const c = existsSync(path) ? JSON.parse(readFileSync(path, 'utf8')) : null;
const q = {
  year: '2002',
  code: 'KS',
  pool: 'year',
  gid: '',
  kind: '',
  action: '',
};
test('all private year, tab and format associations', { skip: !c }, () => {
  const ids = new Set(),
    formats = new Set();
  let rows = 0,
    matched = 0,
    other = 0;
  for (const year of Object.keys(c.yearIndex)) {
    for (const pool of ['year', 'placeholder']) {
      for (const code of Object.keys(
        (pool === 'year' ? c.byYear : c.placeholderByYear)[year] || {},
      )) {
        const list = lookup(c, { ...q, year, pool, code });
        for (const t of list) {
          if (pool === 'year') rows += t.meta.count;
          ids.add(t.meta.templateId);
          formats.add(t.meta.formatId);
          assert.equal(t.meta.year, year);
          const r = blank();
          r.noPapers = true;
          for (const f of t.fields)
            r.values[f.key] =
              f.options?.[0] ||
              (f.type === 'date'
                ? '01012000'
                : f.type === 'year'
                  ? '2000'
                  : 'An');
          const s = render(t, r).summary;
          assert(!s.includes('{{'), t.id);
          r.verified = s;
          assert.equal(output(t, r, 'D').cells[0], s);
        }
      }
    }
    for (const [gid, map] of Object.entries(c.byTab[year] || {})) {
      for (const pair of Object.keys(map)) {
        const id = pair.split('|')[0],
          code = c.templates[id].category;
        const found = lookup(c, { ...q, year, gid, code }).some(
          (t) => t.meta.templateId + '|' + t.meta.formatId === pair,
        );
        if (found) matched++;
        else other++;
      }
    }
  }
  console.log({
    rows,
    templates: ids.size,
    formats: formats.size,
    matched,
    other,
  });
  assert.equal(rows, c.summary.mappedRows);
  assert.equal(ids.size, Object.keys(c.templates).length);
  assert.equal(lookup(c, { ...q, year: '1986' }).length, 0);
  assert.equal(lookup(c, { ...q, gid: 'not-a-tab' }).length, 0);
});
test(
  'no implicit gender, year suffix, no auto papers, exact clipboard',
  { skip: !c },
  () => {
    const t = lookup(c, q)[0];
    const r = blank();
    r.values = parse(t, 'An 29022000');
    assert.ok(output(t, r, 'D').error);
    r.values.salutation = 'bà';
    assert.ok(output(t, r, 'D').error);
    r.papers = ['Bản sao 01, 02', 'Giấy 02'];
    const expected =
      'Về việc đăng ký giấy khai sinh của bà An, sinh ngày 29/02/2000 (kèm Bản sao 01, 02; Giấy 02). Năm 2002';
    assert.deepEqual(output(t, r, 'D'), {
      cells: [expected],
      error: undefined,
    });
    assert.equal(render(t, r).summary, expected);
    assert.equal(shuffle(['X', 'X', 'Y']).length, 3);
    r.extra = '(kèm X)';
    assert.ok(output(t, r, 'D').error);
  },
);
test('Apps Script preserves formulas, layout, existing data and exact text', () => {
  let writes = 0,
    lines = [],
    formula = '',
    empty = true,
    header = 'Trích yếu';
  const context = vm.createContext({ SpreadsheetApp: { flush() {} } });
  vm.runInContext(
    readFileSync(
      new URL('../../../integrations/sheets/Code.gs', import.meta.url),
      'utf8',
    ),
    context,
  );
  const sheet = {
    getRange(row, col) {
      assert.equal(col, 4);
      return {
        getDisplayValue: () => header,
        isPartOfMerge: () => false,
        canEdit: () => true,
        isBlank: () => empty,
        getFormulas: () => [[formula]],
        getDataValidations: () => [[null]],
        setValues: (x) => {
          writes++;
          lines = x;
        },
        getDisplayValues: () => lines,
      };
    },
  };
  const target = { first: 5, last: 9, headerRow: 4, header };
  const go = () =>
    context.writeConfirmed(sheet, target, {
      start: 5,
      lines: ['An (kèm A; B)', 'Bình'],
    });
  formula = '=A1';
  assert.throws(go);
  formula = '';
  empty = false;
  assert.throws(go);
  empty = true;
  header = 'Ghi chú';
  assert.throws(go);
  header = target.header;
  assert.equal(writes, 0);
  assert.deepEqual(Array.from(go()), ['An (kèm A; B)', 'Bình']);
  assert.equal(writes, 1);
});
