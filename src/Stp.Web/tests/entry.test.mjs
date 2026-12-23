import { test } from 'node:test'
import assert from 'node:assert/strict'
import templates from '../src/entry/templates.json' with { type: 'json' }
import {
  blank,
  output,
  parse,
  render,
  shuffle,
  ranges,
  tsv,
  inc,
  date,
} from '../src/entry/engine.ts'
const samples = [
  [
    'ĐKKH',
    'An | John (Paul)',
    'Về việc đăng ký kết hôn của bà An và ông John (Paul)',
  ],
  [
    'GCKH',
    'An\tB',
    'V/v đăng ký ghi chú kết hôn có thẩm quyền nước ngoài của bà An và ông B',
  ],
  [
    'GCLH',
    'An|B',
    'V/v đăng ký ghi chú ly hôn có thẩm quyền nước ngoài của bà An và ông B',
  ],
  [
    'KS',
    'Nguyễn  Minh Anh 12052001',
    'Về việc đăng ký khai sinh của ông/bà Nguyễn Minh Anh, sinh ngày 12/05/2001',
  ],
  ['KT', 'Ánh', 'Về việc đăng ký khai tử của Ánh'],
  ['QT', 'An|cho thôi', 'Về việc cho thôi quốc tịch Việt Nam của ông/bà An'],
  ['CN', 'An', 'Quyết định về việc cho nhận con nuôi của An'],
  ['CNGT', 'An|B|cha', 'Quyết định công nhận việc An là cha của B'],
  [
    'CC',
    'An||bổ sung hộ tịch',
    'Quyết định về việc chấp thuận cho công dân An được bổ sung hộ tịch',
  ],
  [
    'CC',
    'An|B;C|khác|sửa tên',
    'Quyết định về việc chấp thuận cho công dân An được sửa tên cho con B; C',
  ],
  ['TLHT', 'An|khai tử', 'Về việc xin trích lục khai tử của ông/bà An'],
  [
    'XNTTHN',
    'An|bà',
    'Về việc cấp Giấy xác nhận tình trạng hôn nhân của bà An',
  ],
]
for (const [id, line, expected] of samples)
  test(id + ' ' + line, () => {
    const t = templates.find((t) => t.id === id)
    const r = { ...blank(), values: parse(t, line) }
    assert.deepEqual(output(t, r, 'D'), { cells: [expected], error: undefined })
  })
const birth = templates.find((t) => t.id === 'KS')
test('dates and numbered fields', () => {
  assert.equal(date('29022000'), '29/02/2000')
  for (const x of ['29021900', '31042001', '29022001', '00000000'])
    assert.equal(date(x), '')
  assert.equal(
    render(
      { ...birth, body: '{{1}} / {{4}}' },
      { ...blank(), values: parse(birth, 'An 01012000') },
    ).summary,
    'An / 01/01/2000',
  )
})
test('TSV', () => {
  const cells = output(
    birth,
    {
      ...blank(),
      number: '001',
      note: '"a"\nb',
      values: parse(birth, 'An 01012000'),
    },
    'ABCDEFG',
  ).cells
  assert.equal(cells.length, 7)
  assert.equal(
    tsv([cells, ['=1', '01']]),
    '\t001\t\tVề việc đăng ký khai sinh của ông/bà An, sinh ngày 01/01/2000\t\t\t"""a""\nb"\n\'=1\t01',
  )
  assert.equal(inc('009/QĐ'), '010/QĐ')
})
test('reject internal notes and invalid subjects', () => {
  for (const manual of [
    'An [Họ tên]',
    'An {{name}}',
    'An theo mẫu HS 8923',
    'AI tạo An',
    'An ghi chú nội bộ',
    'Về việc',
  ]) {
    assert.ok(
      output(
        birth,
        { ...blank(), manual, values: parse(birth, 'An 01012000') },
        'D',
      ).error,
    )
  }
})
test('ranges', () => {
  assert.deepEqual(ranges('01\n22\n47\n57\n80\n114', ''), [
    '01-21',
    '22-46',
    '47-56',
    '57-79',
    '80-113',
    '',
  ])
  assert.throws(() => ranges('01\n01', '06'))
  assert.throws(() => ranges('22\n11', '33'))
})
test('shuffle', () => {
  const a = ['CMND', 'cmnd', 'giấy khai sinh', 'hộ khẩu']
  for (let i = 0; i < 100; i++)
    assert.deepEqual(
      new Set(shuffle(a)),
      new Set(['CMND', 'giấy khai sinh', 'hộ khẩu']),
    )
  assert.equal(a.length, 4)
})
test('year variants', () => {
  const t = templates.find((t) => t.variant === 'Thông báo' && t.from === 2002)
  assert.equal(
    render(t, { ...blank(), values: parse(t, 'A|B'), papers: ['X', 'Y'] })
      .summary,
    'Công văn thông báo kết quả giải quyết yêu cầu ghi chú ly hôn của bà A và ông B (Hồ sơ kèm theo: X, Y)',
  )
})
test('render benchmark', () => {
  const row = {
    ...blank(),
    values: parse(birth, 'An 01012000'),
    papers: birth.papers.slice(0, 5),
  }
  const times = []
  for (let i = 0; i < 10000; i++) {
    const start = performance.now()
    render(birth, row)
    times.push(performance.now() - start)
  }
  console.log('KS render p95 ms', times.sort((a, b) => a - b)[9500])
})
