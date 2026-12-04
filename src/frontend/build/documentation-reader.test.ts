import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { afterEach, describe, expect, it, vi } from 'vitest'

const script = readFileSync(resolve('../../docs/assets/guide.js'), 'utf8')
function mount() {
  document.body.innerHTML = '<form class="search-form"><input id="doc-search"><button>Buscar</button></form><div id="search-results" hidden></div><button data-print>Imprimir</button><details><summary>Metodo</summary>Contrato</details>'
  document.body.dataset.searchRoot = '../'
  Object.assign(window, { WORKFLOW_DOCS_INDEX: [
    { title: 'Execução e memória', text: 'recuperacao', kind: 'Modulo', url: 'manual/execucao.html' },
    { title: '<img src=x onerror=alert(1)>', text: 'seguranca', kind: 'Tecnica', url: 'documentacao-tecnica/seguranca.html' },
  ] })
  window.eval(script)
}
afterEach(() => { document.body.innerHTML = ''; vi.restoreAllMocks() })
describe('leitor dos guias HTML', () => {
  it('busca sem acento e resolve links locais dos dois guias', () => {
    mount()
    const input = document.querySelector('input')!
    input.value = 'execucao'
    document.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }))
    expect(document.querySelector('#search-results')?.getAttribute('hidden')).toBeNull()
    expect(document.querySelector('#search-results a')).toHaveAttribute('href', '../manual/execucao.html')
  })
  it('trata os titulos do indice como texto sem inserir HTML', () => {
    mount()
    document.querySelector('input')!.value = 'seguranca'
    document.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }))
    expect(document.querySelector('#search-results img')).toBeNull()
    expect(document.querySelector('#search-results a')?.textContent).toContain('<img')
  })
  it('expande os metodos antes de imprimir o documento', () => {
    mount()
    const print = vi.spyOn(window, 'print').mockImplementation(() => {})
    document.querySelector<HTMLButtonElement>('[data-print]')!.click()
    expect(document.querySelector('details')?.open).toBe(true)
    expect(print).toHaveBeenCalledOnce()
  })
})
