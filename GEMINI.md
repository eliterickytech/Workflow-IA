# GEMINI.md

> Wrapper para **Gemini CLI**. O bootstrap real esta em [`AGENTS.md`](./AGENTS.md): leia-o primeiro e execute a secao 0 antes de qualquer outra acao. O `AGENTS.md` e gerado do banco para o projeto da sua conta e gravado aqui pela Sincronizacao do Ambiente; nao o edite nem o versione. Se ele nao existir nesta maquina, rode a Sincronizacao do Ambiente no Portal. O modelo versionado esta em `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/AGENTS.template.md`.

## Especifico do Gemini

- **Hooks** do harness sao instalados pela Sincronizacao do Ambiente em `~/.gemini/settings.json`, no perfil do usuario.
- **Skills** sao lidas de `.ai/<slug>/skills/` (projecao do banco); **MCP** entra pelo gateway `/mcp` da API. Nao cadastre nada no harness.
- Mantenha prompts neutros entre LLMs: nada especifico de Vertex ou PaLM.
