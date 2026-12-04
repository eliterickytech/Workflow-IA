# Portal Admin (src/frontend)

SPA do orquestrador: React 19 + Vite + TypeScript, dados por React Query (axios) e tempo real
por SignalR. E por aqui que se enxerga execucoes, custo, gates e a configuracao de cada projeto.

## Comandos

```bash
npm run dev          # vite na 5173, proxy /api e /hubs -> API na 6678
npm test             # vitest (jsdom), uma passada
npm run test:watch   # vitest em modo watch
npm run lint         # eslint
npm run build        # tsc -b && vite build
```

A API precisa estar no ar (`dotnet run --project src/backend/PeopleBudget.Orchestrator.API`,
com `ASPNETCORE_ENVIRONMENT=Development`). O `start-workflow-ai` sobe as duas coisas.

## Organizacao

| Pasta | O que tem |
|---|---|
| `src/pages/` | Uma pasta por area do menu (Executions, Activities, Dashboard, Workflows...) |
| `src/components/` | Widgets, graficos (`charts/Charts.tsx`), terminal da CLI (`cli/`, xterm.js) |
| `src/hooks/` | Um hook por recurso da API (`useExecutions`, `useActivities`...), sobre React Query |
| `src/lib/` | Autenticacao, cliente HTTP, SignalR, RBAC e regras puras (ex.: `cost.ts`) |
| `src/types/api.ts` | Espelho dos DTOs do backend, em camelCase |

## Testes

Vitest + Testing Library, arquivos `*.test.ts(x)` ao lado do codigo. O setup
(`src/test/setup.ts`) liga os matchers do jest-dom e stuba APIs de navegador que o jsdom nao
tem (ResizeObserver). Cobertura inicial (RIC-276): login, lista de execucoes em andamento e o
grafico de atividades x custo. O CI roda lint, testes e build do Portal junto com o backend.

Para testar um componente que hoje depende da pagina inteira, extraia-o para um arquivo
proprio com props explicitas, como foi feito com `Dashboard/LiveExecutionsTable.tsx`.
