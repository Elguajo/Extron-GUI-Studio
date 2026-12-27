// Run with Node and playwright available on NODE_PATH.
const { chromium } = require('playwright')
const assert = require('node:assert/strict')
const { pathToFileURL } = require('node:url')
const path = require('node:path')
const project = require('../docs/format/boardroom.openpanel.json')

async function test(browser) {
  const page = await browser.newPage()
  const errors = []
  page.on('pageerror', e => errors.push(e.message))
  page.on('console', m => { if (m.type() === 'error') errors.push(m.text()) })
  page.on('requestfailed', r => errors.push(r.url()))
  await page.goto(pathToFileURL(path.resolve(__dirname, '../docs/format/preview.html')).href)
  const load = data => page.locator('input').setInputFiles({
    name:'test.json', mimeType:'application/json', buffer:Buffer.from(JSON.stringify(data))
  })
  const state = text => page.locator('output').getByText(text, {exact:true}).waitFor({timeout:2500})
  const button = name => page.getByRole('button', {name, exact:true})
  const {targets, ...portable} = project
  await load({...portable, requires:['unknown']})
  await state('Неизвестная версия или обязательное расширение')
  await load({...portable, screens:portable.screens.filter(s => s.id !== 'audio')})
  await state('Проверьте переход open-audio')
  for (const width of [1280,390]) for (const data of [portable,project]) {
    await page.setViewportSize({width,height:900})
    await load({...data, requires:['unknown']})
    await state('Неизвестная версия или обязательное расширение')
    await load(data)
    await state('Boardroom / Home')
    for (const name of ['Audio','Lighting']) {
      await button(name).hover()
      await page.mouse.down()
      await state('Boardroom / ' + name)
      await page.mouse.up()
      await button('Home').click()
      await state('Boardroom / Home')
    }
    for (const name of ['Cancel','End now']) {
      await button('End meeting').click()
      await button(name).hover()
      await page.mouse.down()
      await state('Boardroom / Home / End meeting')
      await page.mouse.up()
      await state('Boardroom / Home')
    }
    assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth))
  }
  assert.deepEqual(errors, [])
  console.log('PASS', browser.version(), 'Boardroom, 7 transitions, 2 widths, 2 rejected inputs')
}

chromium.launch({channel:'chrome'}).then(async browser => {
  try { await test(browser) } finally { await browser.close() }
})
