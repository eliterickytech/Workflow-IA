import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { documentationPath } from './documentation'

describe('publicacao dos guias HTML', () => {
  const root = resolve('docs')
  it('resolve pagina, imagem e recurso compartilhado', () => {
    expect(documentationPath(root, '/manuals/manual/')).toBe(resolve(root, 'manual/index.html'))
    expect(documentationPath(root, '/manuals/manual/assets/capturas/tela.png?v=1')).toBe(resolve(root, 'manual/assets/capturas/tela.png'))
    expect(documentationPath(root, '/manuals/assets/guide.js')).toBe(resolve(root, 'assets/guide.js'))
  })
  it.each(['/manuals/../package.json', '/manuals/manual/%2e%2e/%2e%2e/config.json', '/manuals/manual/a%5c..%5cconfig.json', '/manuals/manual/%00.html', '/manuals/manual/%zz', '/manuals/peoplebudget/database/schema.json', '/manuals/manual/manual-do-usuario.md'])('nao publica caminho fora dos guias: %s', request => {
    expect(documentationPath(root, request)).toBeUndefined()
  })
})
