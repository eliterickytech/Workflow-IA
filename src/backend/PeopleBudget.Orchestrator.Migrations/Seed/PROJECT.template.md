# PROJECT.md - Projeto {{PROJECT_SLUG}}

**Versao:** {{VERSION}}
**Autor:** {{AUTHOR}}
**Data:** {{DATE}}

> Este arquivo e gerado pelo orquestrador a partir do banco de dados para este projeto e gravado nesta maquina pela Sincronizacao do Ambiente. Complementa o `AGENTS.md` da raiz, que e o mesmo para todo projeto: aqui fica so o que e deste. Nao edite: a proxima sincronizacao o sobrescreve. O texto-modelo e editado no Portal, em Orquestracao > Modelos de Prompt > bootstrap.

## 1. Projeto

{{PROJECT}}

Os caminhos locais de cada subprojeto vem do bloco `CONTEXTO DA SESSAO` (cadastrados em Configuracao pessoal). Subprojeto sem caminho cadastrado nao deve ser procurado em disco: diga ao usuario.

## 2. Workflows disponiveis

{{WORKFLOWS}}

Cada workflow executa no MAF, disparado no Portal (Atividades > Executar no servidor). Nao ha skill que conduza workflow: o grafo cadastrado e o que roda.

## 3. Agentes

{{AGENTS}}

## 4. Servidores MCP

Ativos para este projeto, todos pelo gateway `/mcp` da API do orquestrador:

{{MCP_SERVERS}}

## 5. Pastas do projeto

- Os caminhos locais vem de Configuracao pessoal > Caminhos de subprojetos, no Portal.
- `.ai/{{PROJECT_SLUG}}/skills/`: skills que valem para o projeto.
- `.ai/{{PROJECT_SLUG}}/agents/` e `.ai/{{PROJECT_SLUG}}/guardrails/`: agentes e guardrails so deste projeto.
- `.ai/{{PROJECT_SLUG}}/stack/`: instrucoes tecnicas e regras de negocio de cada subprojeto.
- `data/{{PROJECT_SLUG}}/out/<ISSUE>/`: artefatos de cada atividade.
- `data/{{PROJECT_SLUG}}/memory/`: memoria do projeto; aqui o arquivo e a verdade.
