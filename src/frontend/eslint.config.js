import js from '@eslint/js'
import globals from 'globals'
import reactHooks from 'eslint-plugin-react-hooks'
import reactRefresh from 'eslint-plugin-react-refresh'
import tseslint from 'typescript-eslint'
import { defineConfig, globalIgnores } from 'eslint/config'

export default defineConfig([
  globalIgnores(['dist']),
  {
    files: ['**/*.{ts,tsx}'],
    extends: [
      js.configs.recommended,
      tseslint.configs.recommended,
      reactHooks.configs.flat.recommended,
      reactRefresh.configs.vite,
    ],
    languageOptions: {
      globals: globals.browser,
    },
    rules: {
      // O bump do eslint-plugin-react-hooks para v7 (flat.recommended) ligou as
      // regras do React Compiler (refs/purity/immutability/set-state-in-effect)
      // como erro, flaggando ~30 padroes legitimos ja existentes (hidratacao de
      // formulario, bootstrap de auth, etc.). Rebaixadas para warn: adocao
      // incremental sem bloquear o lint. react-refresh idem (dev/HMR).
      'react-hooks/set-state-in-effect': 'warn',
      'react-hooks/refs': 'warn',
      'react-hooks/purity': 'warn',
      'react-hooks/immutability': 'warn',
      'react-refresh/only-export-components': 'warn',
      // BOM (U+FEFF) opcional dentro de regex (strip de frontmatter) e intencional.
      'no-irregular-whitespace': ['error', { skipRegExps: true }],
    },
  },
])
