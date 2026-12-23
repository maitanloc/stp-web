import { chromium } from 'playwright'
import { preview } from 'vite'
import { mkdir } from 'node:fs/promises'
import { strict as assert } from 'node:assert'
const dir = '../../docs/smart-entry'
await mkdir(dir, { recursive: true })
const server = await preview({
  preview: { host: '127.0.0.1', port: 4179, strictPort: true },
})
const browser = await chromium.launch({
  executablePath: process.env.STP_CHROME,
})
try {
  const context = await browser.newContext({
    viewport: { width: 1366, height: 768 },
  })
  const p = await context.newPage()
  const errors = []
  p.on('pageerror', (e) => {
    errors.push(e.message)
    console.log(e.message)
  })
  await context.route('**/*', (route) => {
    const u = new URL(route.request().url())
    if (u.hostname !== '127.0.0.1' || u.pathname.startsWith('/hubs'))
      return route.abort()
    if (!u.pathname.startsWith('/api')) return route.continue()
    return route.fulfill({
      json:
        u.pathname === '/api/auth/me'
          ? {
              username: 'demo',
              displayName: 'Minh An',
              id: 'fixture',
              role: 'admin',
            }
          : u.pathname.includes('templates') || u.pathname.includes('sessions')
            ? []
            : { items: [] },
    })
  })
  await context.addInitScript((native) => {
    Object.defineProperty(navigator, 'clipboard', {
      value: {
        writeText: async (x) => {
          if (window.denied) throw Error()
          window.copied = x
        },
      },
    })
    if (!native)
      Object.defineProperty(window, 'documentPictureInPicture', {
        value: undefined,
      })
  }, !!process.env.STP_PIP)
  await p.goto('http://127.0.0.1:4179/bien-muc-nhanh')
  const first = p.locator('[data-first]')
  await first.waitFor({ timeout: 10000 })
  await p.waitForTimeout(600)
  await p
    .locator('.close[title*="tổng kết"]')
    .first()
    .click({ timeout: 600 })
    .catch(() => {})
  await first.fill('Nguyễn Minh Anh 12052001')
  await p.getByText('giấy chứng sinh', { exact: true }).first().click()
  for (const [width, height] of [
    [1920, 1080],
    [1366, 768],
    [1280, 720],
  ]) {
    await p.setViewportSize({ width, height })
    await p.waitForTimeout(260)
    await p.screenshot({ path: dir + '/' + width + '.png' })
    assert(await p.evaluate(() => document.body.scrollWidth <= innerWidth))
  }
  await p.evaluate(() => (window.denied = true))
  await first.press('Control+Enter')
  await p.locator('.fallback').waitFor()
  assert.equal(await first.inputValue(), 'Nguyễn Minh Anh 12052001')
  await p.locator('.fallback button').click()
  await p.evaluate(() => (window.denied = false))
  await first.dispatchEvent('keydown', {
    key: 'Enter',
    ctrlKey: true,
    isComposing: true,
  })
  assert.equal(await p.evaluate(() => window.copied), undefined)
  const popup = context.waitForEvent('page', { timeout: 5000 })
  console.log(
    'PiP API',
    await p.evaluate(() => !!window.documentPictureInPicture),
  )
  await p.getByTitle('Cửa sổ nổi', { exact: true }).click()
  const mini = await popup
  await mini.locator('[data-first]').waitFor({ timeout: 5000 })
  console.log(
    'Document PiP opened',
    await p.evaluate(() => !!window.documentPictureInPicture?.window),
  )
  for (const width of [380, 320]) {
    await mini.setViewportSize({ width, height: 550 })
    await mini.waitForTimeout(180)
    assert.equal(
      await mini.locator('.se').evaluate((x) => getComputedStyle(x).display),
      'flex',
    )
    if (width === 320)
      await p.evaluate(() => (document.documentElement.dataset.theme = 'dark'))
    await mini.screenshot({ path: dir + '/' + width + '.png' })
    assert(await mini.evaluate(() => document.body.scrollWidth <= innerWidth))
  }
  await mini.locator('[data-first]').fill('Lê An 29022000')
  await mini.locator('[data-first]').press('Control+Enter')
  await mini.waitForTimeout(150)
  assert.equal(await mini.locator('[data-first]').inputValue(), '')
  await mini.locator('[data-first]').fill('Lê An 29022000')
  await mini.close()
  await p.evaluate(() => (document.documentElement.dataset.theme = 'light'))
  await first.waitFor({ timeout: 4000 })
  assert.equal(await first.inputValue(), 'Lê An 29022000')
  await p.getByTitle('Cài đặt', { exact: true }).click()
  await p.getByText('Khôi phục nháp trong tab này').click()
  await p.reload()
  await first.waitFor()
  assert.equal(await first.inputValue(), 'Lê An 29022000')
  await context.setOffline(true)
  await first.press('Control+Enter')
  await p.waitForTimeout(60)
  assert.match(
    await p.evaluate(() => window.copied),
    /Lê An, sinh ngày 29\/02\/2000/,
  )
  assert.equal(await first.inputValue(), '')
  await p.locator('[aria-label="Thể loại"]').selectOption('CC')
  await first.fill('An|B; C|khác|sửa tên')
  assert.match(
    await p.locator('.result').inputValue(),
    /được sửa tên cho con B; C/,
  )
  await p.locator('[aria-label="Thể loại"]').selectOption('KS')
  await first.evaluate(el=>{
    const data=new DataTransfer()
    data.setData('text/plain','An\t01012000\nBa\t02022000')
    el.dispatchEvent(new ClipboardEvent('paste',{clipboardData:data,bubbles:true,cancelable:true}))
  })
  const paste = p.locator('textarea[placeholder*="Excel"]')
  await paste.fill(
    Array.from({ length: 1000 }, (_, i) => 'Mẫu ' + i + '\t12052001').join(
      '\n',
    ),
  )
  const ms = await p
    .getByText('Tạo bảng', { exact: true })
    .evaluate(async (b) => {
      const start = performance.now()
      b.click()
      await new Promise((r) =>
        requestAnimationFrame(() => requestAnimationFrame(r)),
      )
      return performance.now() - start
    })
  console.log('1000 rows to second frame', ms)
  await p.getByText('Chép D', { exact: true }).click()
  assert.equal(await p.evaluate(() => window.copied.split('\n').length), 1000)
  assert.deepEqual(errors, [])
  console.log('OK')
} finally {
  await browser.close()
  await server.close()
}
