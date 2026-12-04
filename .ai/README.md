# `.ai/` — Knowledge Base Multi-LLM

Pasta **neutra** lida por todas as LLMs do ecossistema (Claude, Codex, Gemini, GitHub Copilot).
Nenhuma ferramenta "possui" esta pasta — todas referenciam a partir do `AGENTS.md` na raiz.

## Layout

Parte do que mora aqui e versionado em git; o resto e **projecao do banco** (DbToFile): so
existe na maquina depois da Sincronizacao do Ambiente, e editar o arquivo sem editar no
Portal e trabalho perdido (AGENTS.md §4).

| Pasta | Conteudo | Origem |
|---|---|---|
| [`_shared/skills/`](./_shared/skills/) | Skills reutilizaveis (`SKILL.md` com frontmatter) | git + banco (DbToFile) |
| [`_shared/templates/`](./_shared/templates/) | Templates de artefato, de prompt e de mensagem dos hooks | git + banco (DbToFile) |
| `_shared/agents/`, `_shared/instructions/`, `_shared/guardrails/` | Trio por papel: definicao, instrucao detalhada e regras hard | banco (projecao) |
| `<slug>/` (ex.: `hr-peoplebudget/`) | Por projeto: `config.json` (workflows, catalogos, triggers), `stack/` por subprojeto, agentes e guardrails do projeto | banco (projecao) |
| `hooks/` | `ma-hooks.dll` publicado, chamado pelos quatro harnesses | build local (`dotnet run --project src/backend/PeopleBudget.Orchestrator.Hooks -- publish`) |

## Convencoes

- **Caminhos relativos sempre** — nunca `C:\...` ou `/Users/...`
- **Linguagem objetiva** — agentes nao leem prosa decorativa
- **Identificadores exatos** — id de issue, nome de projeto, nome de colecao
- **Edicoes pequenas** — preferir multiplos arquivos coesos a um arquivao

## Como cada LLM enxerga

| LLM | Bootstrap | Skills |
|---|---|---|
| Claude | [`../CLAUDE.md`](../CLAUDE.md) → [`../AGENTS.md`](../AGENTS.md) | `./_shared/skills/` (auto-ativa via frontmatter `SKILL.md`) |
| Codex | [`../AGENTS.md`](../AGENTS.md) | `./_shared/skills/` (le como markdown) |
| Gemini | [`../GEMINI.md`](../GEMINI.md) → [`../AGENTS.md`](../AGENTS.md) | `./_shared/skills/` |
| GitHub Copilot | [`../.github/copilot-instructions.md`](../.github/copilot-instructions.md) → [`../AGENTS.md`](../AGENTS.md) | `./_shared/skills/` |

## Para humanos

Documentacao de dominio (regras de negocio, refinamentos tecnicos, lessons-learned, diagramas) vive em [`../docs/`](../docs/), **nao aqui**.
Esta pasta e prompt material — concisa, executiva.
