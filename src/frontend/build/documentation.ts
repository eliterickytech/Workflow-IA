import { copyFile, mkdir, readdir, readFile } from 'node:fs/promises'
import { extname, isAbsolute, relative, resolve, sep } from 'node:path'
import type { Plugin } from 'vite'

const folders = new Set(['manual', 'documentacao-tecnica', 'assets'])
const mime: Record<string, string> = {
  '.html': 'text/html; charset=utf-8', '.css': 'text/css; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8', '.json': 'application/json',
  '.svg': 'image/svg+xml', '.png': 'image/png', '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg', '.webp': 'image/webp', '.ttf': 'font/ttf',
  '.woff': 'font/woff', '.woff2': 'font/woff2',
}

export function documentationPath(root: string, request: string): string | undefined {
  let pathname: string
  try { pathname = decodeURIComponent(request.split('?')[0]) } catch { return }
  if (!pathname.startsWith('/manuals/') || pathname.includes('\\') || pathname.includes('\0')) return
  const segments = pathname.slice('/manuals/'.length).split('/')
  if (!folders.has(segments[0]) || segments.some(s => s === '.' || s === '..')) return
  if (pathname.endsWith('/')) segments.push('index.html')
  const target = resolve(root, ...segments)
  const rel = relative(root, target)
  if (isAbsolute(rel) || rel === '..' || rel.startsWith('..' + sep) || !mime[extname(target)]) return
  return target
}

export function documentationPlugin(root: string): Plugin {
  let output = ''
  return {
    name: 'workflow-html-documentation',
    configResolved(config) { output = resolve(config.root, config.build.outDir, 'manuals') },
    configureServer(server) {
      server.middlewares.use(async (req, res, next) => {
        if (!req.url?.startsWith('/manuals/')) return next()
        if (req.method !== 'GET' && req.method !== 'HEAD') { res.statusCode = 405; res.end(); return }
        const file = documentationPath(root, req.url)
        if (!file) { res.statusCode = 404; res.end(); return }
        try {
          const bytes = await readFile(file)
          res.setHeader('Content-Type', mime[extname(file)])
          res.setHeader('X-Content-Type-Options', 'nosniff')
          res.end(req.method === 'HEAD' ? undefined : bytes)
        } catch { res.statusCode = 404; res.end() }
      })
    },
    async closeBundle() {
      async function copy(folder: string) {
        for (const entry of await readdir(resolve(root, folder), { withFileTypes: true })) {
          const name = folder + '/' + entry.name
          if (entry.isDirectory()) await copy(name)
          else if (mime[extname(entry.name)]) {
            const target = resolve(output, name)
            await mkdir(resolve(target, '..'), { recursive: true })
            await copyFile(resolve(root, name), target)
          }
        }
      }
      for (const folder of folders) await copy(folder)
    },
  }
}
