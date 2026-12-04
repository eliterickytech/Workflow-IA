// Validacao visual com fixtures: nenhuma requisicao chega ao backend.
// Uso: node scripts/validate-po-style.mjs [modulo-playwright] [url-local]
import assert from 'node:assert/strict'
import { mkdir, writeFile } from 'node:fs/promises'
import { resolve } from 'node:path'
import { pathToFileURL, fileURLToPath } from 'node:url'

const { chromium } = await import(
  process.argv[2] ? pathToFileURL(resolve(process.argv[2])).href : 'playwright'
)
const origin = process.argv[3] ?? 'http://127.0.0.1:5173'
assert.ok(
  ['localhost', '127.0.0.1', '[::1]'].includes(new URL(origin).hostname),
  'Use somente o Portal local',
)
const output = fileURLToPath(new URL('../../../docs/assets/po-style/', import.meta.url))
await mkdir(output, { recursive: true })
const project = {
  id: '11111111-1111-1111-1111-111111111111',
  name: 'HR PeopleBudget',
  slug: 'hr-peoplebudget',
  description: 'Orquestracao de atividades',
  isActive: true,
  createdAt: '2026-11-02T12:00:00Z',
}
const user = {
  id: '22222222-2222-2222-2222-222222222222',
  email: 'visual@example.test',
  displayName: 'Usuario Demonstracao',
  roles: [],
  squads: [],
  isActive: true,
  isAdministrator: true,
  isGlobalAdmin: true,
  projectId: project.id,
}
const browser = await chromium.launch({ channel: 'chrome', headless: true })
const results = []
try {
  for (const scenario of [
    { name: 'light', dark: false, density: 'regular', width: 1440 },
    { name: 'dark', dark: true, density: 'compact', width: 1440 },
    { name: 'mobile-light', dark: false, density: 'regular', width: 390 },
    { name: 'mobile-dark', dark: true, density: 'comfy', width: 390 },
  ]) {
    const context = await browser.newContext({ viewport: { width: scenario.width, height: 1000 } })
    await context.addInitScript(
      (settings) => {
        localStorage.setItem('pbo-token', 'fixture-visual-sem-credencial')
        localStorage.setItem('pbo-tweaks', JSON.stringify(settings))
      },
      { primary: '#0c9abe', dark: scenario.dark, density: scenario.density, wfStyle: 'solid' },
    )
    const page = await context.newPage()
    const errors = []
    page.on('pageerror', (error) => errors.push(error.message))
    const calls = new Set()
    await page.route('**/hubs/**', (route) =>
      route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ error: 'Hub desativado na validacao visual' }),
      }),
    )
    await page.route('**/api/**', async (route) => {
      const path = new URL(route.request().url()).pathname
      calls.add(path)
      let data = []
      if (path === '/api/users/me') data = user
      else if (path === '/api/users/me/projects')
        data = [
          {
            projectId: project.id,
            projectName: project.name,
            projectSlug: project.slug,
            role: 'admin',
          },
        ]
      else if (path === '/api/projects')
        data = [
          project,
          {
            ...project,
            id: '33333333-3333-3333-3333-333333333333',
            name: 'Portal Integracoes',
            slug: 'portal',
            isActive: false,
          },
        ]
      else if (path === '/api/notifications')
        data = { items: [], total: 0, unreadCount: 0, page: 1, pageSize: 20 }
      else if (path === '/api/config')
        data = { environment: 'Development', projectName: project.name, projectSlug: project.slug }
      else if (path.includes('/preflight'))
        data = { locked: false, exempt: true, allPresent: true, items: [], providers: [] }
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify(data),
      })
    })
    await page.goto(`${origin}/projects`)
    await page.getByRole('heading', { name: 'Projetos', exact: true }).waitFor()
    await page.getByRole('cell', { name: 'HR PeopleBudget', exact: true }).waitFor()
    await page.evaluate(() => document.fonts.ready)
    await page.screenshot({
      path: resolve(output, `projects-${scenario.name}.png`),
      fullPage: true,
    })
    await page.getByRole('button', { name: 'Novo projeto', exact: true }).click()
    await page
      .getByRole('textbox', { name: 'Nome do projeto', exact: true })
      .fill('Projeto de exemplo')
    await page
      .getByRole('textbox', { name: 'Funcionalidade do projeto', exact: true })
      .fill('Validacao dos componentes compartilhados')
    await page.getByRole('button', { name: 'Pesquisar opções: Rastreador de issues' }).click()
    await page.getByRole('searchbox', { name: 'Pesquisar opções', exact: true }).fill('jira')
    await page.getByRole('searchbox', { name: 'Pesquisar opções', exact: true }).press('ArrowDown')
    await page.keyboard.press('Enter')
    assert.match(
      await page.getByRole('combobox', { name: 'Rastreador de issues', exact: true }).inputValue(),
      /jira/i,
    )
    const metrics = await page
      .getByRole('textbox', { name: 'Nome do projeto', exact: true })
      .evaluate((element) => {
        const style = getComputedStyle(element)
        return {
          height: element.getBoundingClientRect().height,
          color: style.color,
          background: style.backgroundColor,
          font: style.fontFamily,
          brand: getComputedStyle(element.closest('.rt-app'))
            .getPropertyValue('--color-brand-01-base')
            .trim(),
        }
      })
    assert.equal(
      metrics.height,
      { compact: 36, regular: 44, comfy: 48 }[scenario.density],
      'Altura do campo nao respeita a densidade',
    )
    assert.match(metrics.font, /Roboto/)
    assert.equal(metrics.brand, '#0c9abe')
    assert.notEqual(metrics.color, metrics.background)
    const overflows = await page.locator('.modal').evaluate((element) => {
      const rect = element.getBoundingClientRect()
      return (
        rect.width > innerWidth ||
        rect.left < -1 ||
        rect.right > innerWidth + 1 ||
        element.scrollWidth > element.clientWidth + 1
      )
    })
    assert.equal(overflows, false, 'Modal com overflow horizontal')
    await page.screenshot({ path: resolve(output, `form-${scenario.name}.png`), fullPage: true })
    await page.getByRole('button', { name: 'Cancelar', exact: true }).click()
    await page.getByRole('button', { name: 'Customizar aparência', exact: true }).click()
    await page.getByRole('button', { name: '#8753de', exact: true }).click()
    await page.waitForFunction(
      () =>
        getComputedStyle(document.querySelector('.rt-app'))
          .getPropertyValue('--color-brand-01-base')
          .trim() === '#8753de',
    )
    await page
      .getByRole('group', { name: 'Densidade', exact: true })
      .getByRole('button', { name: 'compact', exact: true })
      .click()
    assert.equal(
      await page
        .locator('.po-select')
        .first()
        .evaluate((element) => element.getBoundingClientRect().height),
      36,
    )
    assert.equal(
      await page
        .getByRole('switch', { name: 'Tema escuro', exact: true })
        .getAttribute('aria-checked'),
      String(scenario.dark),
    )
    await page.getByRole('switch', { name: 'Tema escuro', exact: true }).click()
    assert.equal(
      await page.locator('.rt-app').evaluate((element) => element.classList.contains('theme-dark')),
      !scenario.dark,
    )
    assert.deepEqual(errors, [], 'Erro JavaScript na pagina')
    results.push({
      ...scenario,
      metrics,
      apiInterceptada: [...calls],
      errors,
      horizontalOverflow: overflows,
      appearanceControls: 'cor-densidade-tema-verificados',
    })
    await context.close()
  }
} finally {
  await browser.close()
}
await writeFile(
  resolve(output, 'report.json'),
  JSON.stringify({ mode: 'fixtures-sem-backend', results }, null, 2) + '\n',
)
console.log(
  `Validacao visual: ${results.length} cenarios aprovados; capturas em docs/assets/po-style/`,
)
