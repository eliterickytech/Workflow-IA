import { defineConfig, mergeConfig } from 'vitest/config'
import viteConfig from './vite.config'

// Rede de teste do Portal (RIC-276, item 6.5 do cronograma). jsdom porque os testes montam
// componentes React; o setup liga os matchers do jest-dom e os stubs de API de navegador que
// o jsdom nao tem.
export default mergeConfig(
  viteConfig,
  defineConfig({
    test: {
      environment: 'jsdom',
      setupFiles: ['./src/test/setup.ts'],
      include: ['src/**/*.test.{ts,tsx}', 'build/**/*.test.ts'],
      restoreMocks: true,
    },
  }),
)
