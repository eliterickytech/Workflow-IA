// Fixtures isoladas; nenhuma chamada de API ou hub chega ao backend.
import assert from 'node:assert/strict'
import { mkdir, writeFile } from 'node:fs/promises'
import { resolve } from 'node:path'
import { pathToFileURL, fileURLToPath } from 'node:url'
const { chromium } = await import(process.argv[2] ? pathToFileURL(resolve(process.argv[2])).href : 'playwright')
const origin = process.argv[3] ?? 'http://127.0.0.1:5173'
assert.ok(['localhost', '127.0.0.1', '[::1]'].includes(new URL(origin).hostname))
const output = fileURLToPath(new URL('../../../docs/assets/stage-checklists/', import.meta.url))
await mkdir(output, { recursive: true })
const id = '11111111-1111-1111-1111-111111111111'
const project = { id, name: 'HR PeopleBudget', slug: 'hr-peoplebudget', isActive: true }
const names = ['ExpertDeveloper', 'CodeReviewer', 'ProductOwnerFinal']
const titles = [
  ['Criar a branch a partir da base correta', 'Definir os criterios de aceite do desenvolvimento',
    'Conferir no diff se os criterios planejados foram implementados', 'Validar alteracoes de acesso a dados com o especialista MongoDB',
    'Abrir PR seguindo os templates do projeto', 'Escrever o resumo no tracker com o link do PR'],
  ['Validar se todos os itens planejados foram desenvolvidos', 'Validar ausencia de comentarios inline no codigo',
    'Conferir os testes implementados e a aderencia da cobertura'],
  ['Validar se todos os agentes finalizaram suas tarefas', 'Escrever o resumo de negocio da entrega', 'Tarefa finalizada'],
]
const stages = names.map((agentName, index) => ({
  agentName, stepOrder: index + 4, stepRunId: index < 2 ? `run-${index}` : null,
  checkedCount: index === 0 ? 6 : index === 1 ? 1 : 0,
  items: titles[index].map((title, item) => ({ id: index === 0 && item === 1 ? 'acceptance-plan' : `${index}-${item}`, title,
    checked: index === 0 || index === 1 && item === 0,
    evidence: index === 0 || index === 1 && item === 0 ? 'Evidencia demonstrativa da revisao atual; fixture sem execucao real.' : null,
    systemOnly: index === 2 && item === 2, notApplicable: false,
  })),
}))
const execution = { id, workflowId: id, issue: 'DEMO-1', workflowName: 'Backend', activity: 'Demonstracao dos checklists',
  status: 'AwaitingApproval', context: '', projects: ['Worker-Products'], steps: [], actions: [], artifacts: [],
  plannedSteps: stages.map(s => ({ order: s.stepOrder, agentName: s.agentName, requiresApproval: true })),
  stepRuns: stages.slice(0, 2).map((s, index) => ({ id: s.stepRunId, stepOrder: s.stepOrder, agentName: s.agentName,
    startedAt: '2026-11-03T03:00:00Z', endedAt: index === 0 ? '2026-11-03T03:02:00Z' : null,
    durationSeconds: index === 0 ? 120 : null, retries: 0, tokensUsed: 0, costUsd: 0, failed: false,
    outputSummary: 'Relato demonstrativo da tentativa, recolhido no historico.' })),
  totalTokens: 0, totalCostUsd: 0, startedAt: '2026-11-03T03:00:00Z', duration: '00:02:00',
}
const browser = await chromium.launch({ channel: 'chrome', headless: true })
const results = []
try {
  for (const scenario of [{ name: 'light', dark: false, width: 1440 }, { name: 'dark', dark: true, width: 1440 },
    { name: 'mobile-light', dark: false, width: 390 }, { name: 'mobile-dark', dark: true, width: 390 }]) {
    const context = await browser.newContext({ viewport: { width: scenario.width, height: 1000 } })
    await context.addInitScript(dark => {
      localStorage.setItem('pbo-token', 'fixture-sem-credencial')
      localStorage.setItem('pbo-tweaks', JSON.stringify({ primary: '#0c9abe', dark, density: 'regular', wfStyle: 'solid' }))
    }, scenario.dark)
    const page = await context.newPage()
    const errors = []
    page.on('pageerror', error => errors.push(error.message))
    await page.route('**/hubs/**', route => route.fulfill({ json: { error: 'Hub desativado na fixture' } }))
    await page.route('**/api/**', async route => {
      const path = new URL(route.request().url()).pathname
      let data = []
      if (path === '/api/users/me') data = { id, email: 'demo@example.test', displayName: 'Demonstracao', roles: [], squads: [],
        isActive: true, isAdministrator: true, isGlobalAdmin: true, projectId: id }
      else if (path === '/api/users/me/projects') data = [{ projectId: id, projectName: project.name, projectSlug: project.slug, role: 'admin' }]
      else if (path === '/api/projects') data = [project]
      else if (path === '/api/config') data = { environment: 'Development', projectName: project.name, projectSlug: project.slug }
      else if (path === '/api/notifications') data = { items: [], total: 0, unreadCount: 0, page: 1, pageSize: 20 }
      else if (path === `/api/executions/${id}`) data = execution
      else if (path === `/api/executions/${id}/checklist`) data = { executionId: id, issue: 'DEMO-1',
        criteriaSource: 'Issue', isComplete: false, pendingCount: 5, updatedAt: '2026-11-03T03:02:00Z', items: [
          { id: 'ac-1', kind: 'Criterion', title: 'Arquivo completo em exportacoes repetidas', checked: false, isFixed: false, order: 100 },
          { id: 'step-1', kind: 'Step', title: 'Preparar branch hotfix e Mongo repetidos', checked: true, isFixed: false, order: 140 },
        ], stages, stagePolicyVersion: 1 }
      else if (path.includes('/preflight')) data = { locked: false, exempt: true, allPresent: true, items: [], providers: [] }
      await route.fulfill({ json: data })
    })
    await page.goto(`${origin}/executions/${id}`)
    await page.getByRole('region', { name: 'Checklist de ProductOwnerFinal' }).waitFor()
    await page.evaluate(() => document.fonts.ready)
    for (const [index, name] of names.entries()) {
      const panel = page.getByRole('region', { name: `Checklist de ${name}` })
      assert.equal(await panel.locator('ol > li').count(), index === 0 ? 6 : 3)
      assert.ok(await panel.evaluate(element => element.scrollWidth <= element.clientWidth + 1), `${name}: overflow`)
    }
    assert.equal(await page.getByText('Checklist obrigatório', { exact: true }).count(), 0)
    assert.equal(await page.getByRole('img', { name: 'Atendido', exact: true }).count(), 7)
    assert.equal(await page.getByRole('img', { name: 'Não atendido', exact: true }).count(), 5)
    assert.equal(await page.getByRole('region', { name: /^Histórico de / }).count(), 0)
    assert.equal(await page.getByText('Preparar branch hotfix e Mongo repetidos').count(), 0)
    assert.ok((await page.locator('.exec-stat').filter({ hasText: 'Etapas executadas' }).innerText()).includes('2/3'))
    for (const [index, name] of names.entries()) {
      const heading = page.getByRole('button', { name: `Etapa ${index + 1} de 3 — ${name}` })
      await heading.click()
      const history = page.getByRole('region', { name: `Histórico de ${name}`, exact: true })
      assert.ok(await history.isVisible())
      if (index < 2) assert.ok((await history.innerText()).includes('Worker-Products'))
      await heading.click()
      assert.equal(await history.count(), 0)
    }
    const green = await page.locator('.stage-checklist-mark.met').first().evaluate(element => getComputedStyle(element).color)
    const red = await page.locator('.stage-checklist-mark.unmet').first().evaluate(element => getComputedStyle(element).color)
    assert.notEqual(green, red)
    assert.deepEqual(errors, [])
    await page.evaluate(() => window.scrollTo(0, 0))
    await page.screenshot({ path: resolve(output, `${scenario.name}.png`), fullPage: true })
    results.push({ scenario: scenario.name, items: [6, 3, 3], green, red, errors })
    await context.close()
  }
} finally { await browser.close() }
await writeFile(resolve(output, 'report.json'), JSON.stringify({ fixture: true, results }, null, 2))
console.log(JSON.stringify(results))
