# hr-workflow-ai

Orquestrador de agentes para o ecossistema **HR PeopleBudget** (TOTVS HR People Management). Coordena workflows de desenvolvimento assistido por IA — refinamento técnico, geração de código, revisão, testes e documentação — sobre os repositórios irmãos do ecossistema.

**Stack:** .NET 9 · Microsoft Agent Framework (`Microsoft.Agents.AI` 1.0) · Microsoft.Extensions.AI · Azure OpenAI · MongoDB · Serilog

---

## Instalacao na maquina (do zero)

O sistema roda **na maquina do usuario**, nao em servidor: Portal (`http://localhost:5173`),
API (`http://localhost:6678`) e Worker sobem localmente. O roteiro abaixo e feito **uma vez**;
depois, o dia a dia e so executar o `start-workflow-ai.exe`.

### 1. Pre-requisitos

| Pre-requisito | Comando de verificacao | Versao minima |
|---|---|---|
| Node.js | `node -v` | 20 |
| .NET SDK | `dotnet --version` | 9 |
| Git | `git -v` | qualquer versao atual |
| Azure CLI | `az --version` | qualquer versao atual |
| Uma LLM instalada | `copilot --version` ou `claude --version` | a CLI que voce usa |

A estrategia de execucao e **100% CLI**: o orquestrador chama a CLI instalada na maquina
(Copilot, Claude, Codex ou Gemini), nao uma API de LLM. Sem CLI autenticada, nada executa.

### 2. Criar os tokens de acesso (PATs)

Sao dois: um do **rastreador** (onde vivem as ISSUEs) e um do **repositorio** (onde vive o
codigo) — podem ser o mesmo quando o produto e o mesmo (Azure DevOps com Work Items, GitHub
com Issues). Nomes canonicos das variaveis em
[`IntegrationEnvironment.cs`](./src/backend/PeopleBudget.Orchestrator.Shared/Integrations/IntegrationEnvironment.cs):

| Papel | Integracao | Variaveis |
|---|---|---|
| Rastreador | Jira | `JIRA_HOST` · `JIRA_API_TOKEN` · `JIRA_USER` |
| Rastreador | Linear | `LINEAR_HOST` · `LINEAR_API_TOKEN` |
| Rastreador / Repositorio | Azure DevOps | `AZURE_DEVOPS_HOST` · `AZURE_DEVOPS_EXT_PAT` · `AZURE_DEVOPS_ORG` |
| Rastreador / Repositorio | GitHub | `GITHUB_HOST` · `GITHUB_TOKEN` |
| Repositorio | Bitbucket | `BITBUCKET_HOST` · `BITBUCKET_TOKEN` |

GitLab nao e suportado hoje — as integracoes reconhecidas sao exatamente essas cinco.

### 3. Login no Azure CLI

```powershell

winget install Microsoft.AzureCLI

az login

# atalho: fixa organizacao e projeto
az devops configure --defaults organization=https://dev.azure.com/totvstfs project=HR-PeopleBudget

# conferencia
az repos list -o table
```

### 4. Cadastrar as credenciais em variaveis de ambiente

```powershell
[Environment]::SetEnvironmentVariable("JIRA_HOST", "https://jiraproducao.totvs.com.br", "User")
[Environment]::SetEnvironmentVariable("JIRA_API_TOKEN", "{jira_pat}", "User")
[Environment]::SetEnvironmentVariable("AZURE_DEVOPS_EXT_PAT", "{devops_pat}", "User")
```

Feche e reabra o terminal (e o VSCode) depois de gravar. A variavel de ambiente atende o
trabalho pelo **chat do VSCode**; a execucao pelo **Portal** usa o PAT cadastrado em
Configuracao pessoal, que o orquestrador injeta na sessao. Mantenha o mesmo token nos dois
lugares.

### 5. Baixar o repositorio

Um comando: cria a pasta com o nome certo e ja posiciona na branch `develop`.

```powershell
cd c:\projetos
git clone -b develop https://totvstfs@dev.azure.com/totvstfs/HR-PeopleBudget/_git/hr-peoplebudget-instructions workflow-ai
cd c:\projetos\workflow-ai
```

Deixe o projeto no mesmo nivel dos demais repositorios — assim os caminhos relativos que ja
vem no `config.json` funcionam sem edicao:

```
c:\projetos\
  workflow-ai\                     <- este repositorio
  hr-peoplebudget\
    hr-peoplebudget-management\
    hr-peoplebudget-ui\
    ...
```

### 6. Instalar as dependencias do Portal

```powershell
cd c:\projetos\workflow-ai\src\frontend
npm install
```

Sem `node_modules` o vite nao sobe, e o `start-workflow-ai.exe` avisa da falta.

### 7. Publicar os utilitarios de subida e encerramento

```powershell
cd c:\projetos\workflow-ai

dotnet publish src\scripts-utils\start-workflow-ai -c Release -o src\scripts-utils\start-workflow-ai\bin\publish
dotnet publish src\scripts-utils\close-workflow-ai -c Release -o src\scripts-utils\close-workflow-ai\bin\publish

Copy-Item src\scripts-utils\start-workflow-ai\bin\publish\start-workflow-ai.exe src\scripts-utils\start-workflow-ai\ -Force
Copy-Item src\scripts-utils\close-workflow-ai\bin\publish\close-workflow-ai.exe src\scripts-utils\close-workflow-ai\ -Force
```

Ambos sao single-file self-contained (win-x64): nao exigem runtime .NET instalado. Se o exe estiver em execucao, o
publish/copia falha — feche a janela antes.

### 8. Apontar os projetos no config.json

Em [`.ai/hr-peoplebudget/config.json`](./.ai/hr-peoplebudget/config.json), o bloco
`projects.path` diz onde cada repositorio do ecossistema esta na maquina. Seguindo a
hierarquia do passo 5, nao ha nada a mudar; caso contrario, ajuste so os caminhos. O agente
enxerga (e altera) apenas o que estiver mapeado ali.

### 9. Executar

```powershell
src\scripts-utils\start-workflow-ai\start-workflow-ai.exe
```

O utilitario, nesta ordem: (a) atualiza a si mesmo quando os fontes estao mais novos que o
executavel; (b) publica `ma-hooks` (guardrails), binario externo que apodrece em silencio;
(c) sobe **API** (6678), **RAG** (6679), **Portal/vite** (5173) e **Worker**, cada um em sua propria janela de
console, que permanece aberta.

O MCP proprio nao aparece nessa lista desde a RIC-253: as tools do orquestrador sao atendidas
dentro da propria API, pelo gateway `/mcp`. Nao ha executavel de MCP a publicar.

| Servico | Endereco | Papel |
|---|---|---|
| Portal Admin | `http://localhost:5173` | a tela; ponto de entrada do usuario |
| API | `http://localhost:6678` | enfileira as execucoes |
| RAG | `http://localhost:6679` | busca de conhecimento; a API chama em `Rag:BaseUrl` |
| Worker | sem porta | consome a fila; sem ele nada executa |

Opcoes: `start-workflow-ai.exe [api] [rag] [front] [worker]` sobe so o que for listado;
`--no-publish` pula a republicacao dos binarios; `--root=<caminho>` aponta outro checkout;
`--desktop` (legado, sai junto com o Desktop) so publica o pacote completo, sem subir nada. Para encerrar tudo e liberar as
portas, rode `close-workflow-ai.exe`.

Se a publicacao do `ma-hooks` falhar, o utilitario avisa em vermelho. O restante do ambiente sobe
assim mesmo, mas os guardrails seguem com o binario antigo — ou com nenhum, e ai nenhum hook roda
nos harnesses (no Copilot, toda ferramenta passa a ser negada).

## Usar pelo chat do VSCode

Abra `c:\projetos\workflow-ai` como workspace e converse com o agente **de dentro dela**: e o
diretorio de trabalho que faz a CLI carregar `AGENTS.md`, guardrails, skills e o gate de
workflow. Chat aberto em outra pasta nao tem esse contexto.

1. **Escolha o modelo.** Tarefa simples ou spec ja assertiva: modelo menos potente resolve.
   Tarefa complexa, com discovery ou multiplos repositorios: GPT 5.5, GPT 5.6 Terra ou Opus 4.8.
2. **Troque Default Approvals por ByPass Approvals.** Dispensa a confirmacao por tool call —
   nao os gates do workflow, que continuam passando por voce.

### Teste rapido (tres perguntas)

| # | Pergunte no chat | O que prova |
|---|---|---|
| 1 | "Consegue acessar meu JIRA? Busque a atividade DRHOPERACAO-53" | PAT do rastreador valido |
| 2 | "Consegue acessar meu DEVOPS? Qual o ultimo PR do Management?" | `az login` + PAT do repositorio |
| 3 | "Consegue enxergar os meus projetos? Management, Frontend, Library, etc?" | caminhos do `config.json` (passo 8) |

Se 1 ou 2 falhar, confira se o **mesmo** PAT da variavel de ambiente esta cadastrado em
Configuracao pessoal no Portal.

## Como trabalhar

Refinamento de negocio e refinamento tecnico acontecem no Portal, em `/spec_assistant` — nao
no chat. O desenvolvimento comeca no chat, sempre pelo mesmo dialogo de quatro tempos:

1. **Voce:** "Vamos iniciar uma atividade DRHOPERACAO-53";
2. **Agente:** em qual contexto? `hr-peoplebudget`, `workflow` ou `AppMeuRH`;
3. **Agente:** confirma a atividade (ISSUE + objetivo curto);
4. **Agente:** qual workflow?

| Workflow | O que faz | Quando usar |
|---|---|---|
| `basic` | 5 etapas, com ramificacao backend/frontend | documentacao completa, sem discovery |
| `middle` | as 5 etapas + Step 3.5 de branch automation | quando quer as branches `{ISSUE}` criadas nos repos impactados |
| `SDD - Fullstack` | Mesa Redonda + SDD oficial (spec/plan/tasks/progress) + branch automation | demanda ampla ou em aberto, que precisa de consenso antes de codar |

A partir dai os agentes conduzem o desenvolvimento e voce entra nos gates, aprovando cada
etapa e fazendo o code review.

## Quick start (desenvolvimento)

```bash
# Build
dotnet build PeopleBudget.Orchestrator.sln

# Test (use a ferramenta PowerShell; na Bash o testhost falha)
dotnet test PeopleBudget.Orchestrator.sln --nologo -v q

# Rodar API avulsa (exige ASPNETCORE_ENVIRONMENT=Development, senao cai em Production)
dotnet run --project src/backend/PeopleBudget.Orchestrator.API

# Rodar o host de RAG (a API repassa /api/rag para ele; sem ele, 503 com instrucao)
dotnet run --project src/backend/PeopleBudget.Orchestrator.RAG.Api
```

Configuração local: copie `.env.example` para `.env` e ajuste. Config principal em [`.ai/<slug>/config.json`](./.ai/<slug>/config.json).
Manual do usuario em [`docs/manual/`](./docs/manual/), servido pelo Portal em `/help`.

## Estrutura

```
Workflow-IA/
├── AGENTS.md              ⭐ bootstrap dos agentes, GERADO do banco por projeto (nao versionado; modelo em src/backend/.../Migrations/Seed/AGENTS.template.md)
├── CLAUDE.md              → wrapper Claude
├── GEMINI.md              → wrapper Gemini
├── .claude/ .codex/ .gemini/   so a configuracao de hook de cada harness
├── .github/
│   ├── copilot-instructions.md   → wrapper Copilot
│   └── hooks/                    → hooks do Copilot
├── .ai/                   ⭐ knowledge base (multi-LLM)
│   ├── _shared/skills/    skills reutilizaveis (padrao SKILL.md) — versionadas
│   ├── _shared/templates/ templates de artefato e de mensagem de hook
│   └── ...                agents, instructions, guardrails e config.json: projecao do banco
│                          (so existem depois da Sincronizacao do ambiente no Portal)
├── docs/                  documentacao humana
│   ├── architecture/      ADRs e desenhos
│   ├── guias/             guias de uso
│   ├── project-workflow/  documentacao por projeto do backend
│   ├── workflow/          guias de execucao dos workflows
│   └── ...                manual, notebooklm, peoplebudget, sdd, technical, weekly-reports
├── src/
│   ├── backend/           .NET 9 + Microsoft Agent Framework (13 projetos)
│   ├── frontend/          Portal Admin (React 19 + Vite)
│   └── scripts-utils/     start-workflow-ai / close-workflow-ai (sobem e encerram o ambiente)
├── tests/                 xUnit (unitarios + integracao com Mongo2Go)
└── data/                  saidas por ISSUE em <slug>/out/{ISSUE}/
```

## Para LLMs / agentes

Comece sempre por [`AGENTS.md`](./AGENTS.md) — gerado do banco para o projeto da sua conta pela Sincronização do Ambiente (num clone novo ele só existe depois dela; o modelo versionado está em `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/AGENTS.template.md`). É o single source of truth lido por Claude, Codex, Gemini e GitHub Copilot. Cada LLM tem um wrapper curto na raiz (ou em `.github/` no caso do Copilot) que aponta pra lá.

Knowledge base e guardrails ficam em [`.ai/`](./.ai/). Documentação de domínio em [`docs/`](./docs/).

## Ecossistema de repositórios

| Repo | Caminho | Papel |
|---|---|---|
| **hr-workflow-ai** | `.` | **este repo** — orquestrador |
| hr-peoplebudget-ui | `../hr-peoplebudget-ui` | Frontend Angular |
| hr-peoplebudget-library | `../hr-peoplebudget-library` | Building blocks .NET |
| hr-peoplebudget-management | `../hr-peoplebudget-management` | API .NET (CQRS) |
| hr-peoplebudget-worker* | `../hr-peoplebudget-worker*` | Workers .NET (3) |
| hr-peoplebudget-migrations | `../hr-peoplebudget-migrations` | Migrations MongoDB |
| hr-peoplebudget-ui-test | `../hr-peoplebudget-ui-test` | E2E Cypress |

## Histórico

A versao legada (v2.0.0, dez/2025) foi substituida por esta implementacao .NET/MAF.

---

**Mantido por** Ricardo Macedo Perdigão · **Versão** 4.0.0
#   W o r k f l o w - I A  
 