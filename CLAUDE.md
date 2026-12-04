# CLAUDE.md

> Wrapper para **Claude Code**. O bootstrap real esta em [`AGENTS.md`](./AGENTS.md): leia-o primeiro e execute a secao 0 antes de qualquer outra acao. O `AGENTS.md` e gerado do banco para o projeto da sua conta e gravado aqui pela Sincronizacao do Ambiente; nao o edite nem o versione. Se ele nao existir nesta maquina, rode a Sincronizacao do Ambiente no Portal. O modelo versionado esta em `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/AGENTS.template.md`.

## Especifico do Claude Code

- **Skills** auto-ativam pelo frontmatter de `.claude/skills/<nome>/SKILL.md`, copia materializada de `.ai/<slug>/skills/` pela Sincronizacao do Ambiente. Nao crie nem edite skill em disco: o cadastro e no Portal.
- **Hooks** do harness sao instalados pela Sincronizacao do Ambiente em `~/.claude/settings.json`, no perfil do usuario.
- **MCP** entra pelo gateway `/mcp` da API, por uma entrada so: `peoplebudget`, a ponte `ma-hooks mcp-proxy`, em `~/.claude.json`, configurado pela Sincronizacao do Ambiente. Nenhum servidor e cadastrado no harness; as tools chegam como `mcp__peoplebudget__{servidor}__{tool}`.
- **Memoria** do harness (`data/<slug>/memory/`) guarda fatos sobre o operador; conhecimento de projeto vive no banco e em `docs/`.
