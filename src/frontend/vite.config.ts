import { defineConfig, searchForWorkspaceRoot } from 'vite'
import react from '@vitejs/plugin-react'
import { dirname, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { documentationPlugin } from './build/documentation'

// Backend da API do orquestrador (ASP.NET Core). Em dev usamos o endpoint HTTPS
// com cert de desenvolvimento (secure:false ignora o cert auto-assinado) para
// evitar o 307 do UseHttpsRedirection. O front fala mesma-origem via proxy,
// entao nao ha CORS no dev.
const API_TARGET = process.env.VITE_API_TARGET ?? 'http://localhost:6678'

// /api/rag NAO tem alvo proprio aqui de proposito. O RAG roda em outro host (6679), mas quem
// encaminha e a API, no RagForwardingMiddleware. Assim o caminho exercitado em dev e o MESMO
// que roda com o Portal embutido, onde nao existe proxy de vite - configurar os dois de formas
// diferentes foi o que deixou as telas de conhecimento quebradas sem ninguem perceber.


// HTML canonico em docs/: servido em desenvolvimento e copiado para dist/manuals no build.
const FRONTEND_DIR = dirname(fileURLToPath(import.meta.url))
const DOCS_DIR = resolve(FRONTEND_DIR, '../../docs')

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), documentationPlugin(DOCS_DIR)],
  server: {
    port: 5173,
    fs: { allow: [searchForWorkspaceRoot(FRONTEND_DIR), DOCS_DIR] },
    proxy: {
      '/api': { target: API_TARGET, changeOrigin: true, secure: false },
      '/hubs': { target: API_TARGET, changeOrigin: true, secure: false, ws: true },
    },
  },
})
