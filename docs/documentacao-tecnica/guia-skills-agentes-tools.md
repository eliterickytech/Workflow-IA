# Guia de skills, agentes e tools do HR Workflow AI

Publico: desenvolvedores e operadores do orquestrador (Portal + harness Claude Code/Copilot).
Objetivo: mostrar, para cada skill e cada agente do catalogo, como chamar, com exemplos concretos, e quais tools MCP cada skill usa.

> Fonte da verdade e o banco do orquestrador. Os arquivos citados aqui sao projecoes (Sincronizacao do Ambiente) ou seeds de migration:
> - skills: `.ai/<projeto>/skills/<nome>/SKILL.md` (copiadas para `.claude/skills/` e `.github/skills/`) e `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/skill-content/*.SKILL.txt`;
> - agentes: `.ai/_shared/agents/`, `.ai/_shared/instructions/`, `.ai/_shared/guardrails/`, `.ai/<projeto>/agents/` (overlays), `Seed/agents.json` e as migrations M048, M051, M052, M053, M055, M056, M062, M064, M067;
> - tools: `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/*.cs` (servidor proprio) e `Seed/mcp_servers.json` + M064 (terceiros).
>
> Se algo aqui divergir do Portal, vale o Portal. Skill e agente se editam em Orquestracao > Habilidades e Orquestracao > Agentes, nunca no arquivo.

---

## 1. Visao geral

### 1.1 Quatro conceitos

| Conceito | O que e | Onde vive | Executa algo? |
|---|---|---|---|
| **Agente** | Papel com persona, instrucoes, guardrails, skills e tools atribuidas (ex.: `ExecuteScriptsDB`) | colecao `agents`; espelho em `.ai/_shared/agents/` | Nao: decide e chama tools |
| **Skill** | Procedimento em texto (quando usar, ordem das chamadas, regras) | colecao `skills`; `SKILL.md` | Nao: so orienta |
| **Tool** | Operacao com schema JSON (ex.: `db_script_run`) | servidor MCP | Sim: e ela que le/grava |
| **Servidor MCP** | Conjunto de tools com transporte e credencial (ex.: `mongodb-prod`, `datadog`) | colecao `mcp_servers` | Hospeda as tools |

Regra de ouro: **a skill orienta, a tool executa, a credencial vem do banco.** Nenhuma skill le token, PAT ou connection string de variavel de ambiente: o gateway injeta a credencial cadastrada em Configuracao pessoal (Jira, Azure DevOps, Figma, Datadog) ou pelo admin do projeto (bancos do produto) no momento da chamada.

### 1.2 Fluxo de uma chamada

```mermaid
flowchart LR
  U[Usuario / operador] --> A[Agente<br/>Portal: step do workflow<br/>Harness: sessao CLI]
  A --> S[Skill<br/>procedimento SKILL.md]
  S -->|indica qual tool e a ordem| T[Tool<br/>gateway /mcp da API :6678]
  T --> G{Servidor MCP}
  G -->|proprio, em processo| N[orchestrator / mongodb-dev / mongodb-prod<br/>Jira, banco do produto, scripts, tracking]
  G -->|terceiros| X[datadog, azure-devops, figma,<br/>drawio, playwright, markitdown, microsoft-learn]
  C[(Banco do orquestrador<br/>credenciais criptografadas)] -.credencial na hora.-> G
```

### 1.3 Nome da tool em cada harness

| Harness | Formato | Exemplo |
|---|---|---|
| Claude Code | `mcp__peoplebudget__{servidor}__{tool}` | `mcp__peoplebudget__orchestrator__jira_get_issue` |
| Portal / MAF (execucao no servidor) | `{tool}` | `jira_get_issue` |
| Codex / Copilot | tool `{servidor}__{tool}` do servidor `peoplebudget` | `mongodb-prod__db_script_run` |

Mais exemplos: `mcp__peoplebudget__mongodb-prod__db_script_run`, `mcp__peoplebudget__datadog__get_datadog_dashboard`, `mcp__peoplebudget__azure-devops__repo_pull_request_write`.

A entrada unica `peoplebudget` no `.mcp.json` e a ponte `ma-hooks mcp-proxy`, autenticada com o token do harness. Nenhum servidor e cadastrado direto no harness.

### 1.4 Paridade Portal x harness

O gateway (`McpGatewayService.AnnouncedTools`) anuncia, para o servidor proprio `orchestrator`, **toda tool nativa que o perfil do usuario recebe**, mesmo que o cadastro do servidor ainda nao a liste. Fica fora apenas o que o admin **desligou** no Portal (tool com `isEnabled=false`) e o que o perfil de capacidades do projeto nao satisfaz (`requires`, ex.: `tracker:jira`, `repository:azuredevops`, `project:hr-peoplebudget`). Servidor de terceiros continua so com as tools do cadastro.

### 1.5 Servidores ativos no projeto hr-peoplebudget

| Servidor | Categoria | Credencial | Principais tools |
|---|---|---|---|
| `orchestrator` | ProjectSpecialist (proprio) | Jira: PAT pessoal (Configuracao pessoal > Integracoes) | `jira_*`, `devops_pr_context`, `mongo_review_*`, `orchestrator_db_read_*`, `product_db_*` (tenant DEV padrao), `workflow_api_*` |
| `mongodb-dev` / `mongodb-prod` | ProjectSpecialist (proprio, por ambiente) | conexao cadastrada pelo admin (Configuracao de sistema > Bancos do produto) | `product_db_*` (incl. `product_db_list_tenants`), `db_script_*` |
| `datadog` | Personal (remoto, StreamableHttp) | PAT pessoal (Configuracao pessoal > MCPs com token proprio > datadog) | 36 tools de leitura + criar monitor (rascunho) e notebook |
| `azure-devops` | Personal | PAT pessoal (Configuracao pessoal > MCPs > Azure DevOps) | `wit_*`, `repo_*`, `pipelines_*`, `wiki*`, `testplan*` |
| `figma` | Personal | token pessoal | `get_metadata`, `get_design_context`, ... |
| `drawio`, `markitdown`, `microsoft-learn`, `playwright` | Shared | sem credencial | ver skills correspondentes |

---

## 2. Como chamar

### 2.1 No harness (Claude Code)

Pre-condicoes (AGENTS.md secao 0): responder `Sim` a "Deseja utilizar o harness?", ter o bloco `CONTEXTO DA SESSAO` com usuario e projeto, `AGENTS.md` e `PROJECT.md` em dia. Com ISSUE, a **primeira acao** e registrar:

```bash
dotnet .ai/hooks/bin/ma-hooks.dll track_activity start-harness --issue RIC-301
```

So siga com `[OK] RIC-301 assumida pela sessao do harness`. Sem o registro a escrita fica bloqueada.

Tres formas de acionar uma skill:

1. **Auto-ativacao pela descricao** (frontmatter `description`). Basta pedir em linguagem natural:
   - "Extrai a lista de simulacoes de gestor do ciclo C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898 em DEV." -> `execute-scripts-db`
   - "Como esta o RH - Orcamento agora?" -> `datadog-monitoring`
2. **Slash command explicito**: `/execute-scripts-db`, `/datadog-monitoring`, `/jira-connector RIC-301`.
3. **Pedido nominal**: "Use a skill product-database-query para contar os colaboradores ativos do tenant X em DEV."

### 2.2 Agentes

**No Portal (MAF).** O agente roda como fase de um workflow: Atividades > informar a atividade > escolher o workflow (`basic`, `basico-frontend`, `sdd-simple`) > Executar no servidor. O MAF entrega ao agente as skills e tools atribuidas no cadastro e para nos gates. Subagentes aparecem para o agente do passo como tools `subagente_<nome-de-exibicao>` (ex.: `subagente_devops`, `subagente_mongo`), com um unico argumento `tarefa`; ha um so nivel de delegacao. Atividade com workflow `Harness` nao executa no servidor.

**No harness.** A sessao nao escolhe workflow (AGENTS.md secao 3). Os agentes do projeto estao na tabela 3 do `.ai/hr-peoplebudget/PROJECT.md`; a definicao (papel, instrucoes, guardrails) esta em `.ai/_shared/agents/`, `.ai/_shared/instructions/`, `.ai/_shared/guardrails/` e, para o que e do projeto, `.ai/<projeto>/agents/` e `.ai/<projeto>/guardrails/`. Leia sempre `global.guardrails.md` e o guardrail do papel. Para "acionar" um agente, peca a sessao que atue no papel seguindo essa definicao, por exemplo:

> "Atue como CodeReviewer (Revisor de Codigo) seguindo `.ai/_shared/agents/code-reviewer.agent.md`, a instrucao e o guardrail do papel, e revise o PR 4521 do hr-peoplebudget-management para a RIC-301."

Observacao: `ExecuteScriptsDB`, `DatadogMonitor` e `MongoDbSpecialist` existem no banco, mas nao tem arquivo `.agent.md` materializado nesta maquina; no harness o procedimento deles e a skill correspondente (`execute-scripts-db`, `datadog-monitoring`, `mongo-query-reviewer`). O `MongoDbSpecialist` tem ainda um caminho proprio: a tool `mongo_review_request` executa o especialista no servidor (secao 4).

### 2.3 Tool direta

Qualquer tool anunciada pode ser chamada direto pelo nome. Exemplo no Claude Code:

```json
// mcp__peoplebudget__orchestrator__jira_get_issue
{ "issueKey": "RIC-301" }
```

```json
// mcp__peoplebudget__mongodb-dev__product_db_count
{ "tenant": "PeopleBudgetDEV", "collection": "Employee", "filterJson": "{\"Active\":true}" }
```

Filtros, pipelines e projecoes das tools `product_db_*` e `orchestrator_db_read_*` vao como **texto JSON** (string), nao como objeto. Ja `parameters` de `db_script_run` e objeto.

---

## 3. Catalogo de skills

Materializadas em `.claude/skills/` para o projeto `hr-peoplebudget`: 27. Mais 4 do catalogo que so chegam a projetos com outro tracker/repositorio (`linear-connector`, `pr-github`, `pr-gitlab`, `pr-bitbucket`). Total documentado: 31.

Legenda de cada ficha: **Serve para** / **Ativa quando** / **Pedido de exemplo** / **Tools em ordem** / **Resultado** / **Cuidados**.

### 3.1 Rastreadores e integracoes

#### jira-connector
- **Serve para:** ler e atualizar o Jira pelas tools `jira_*` do servidor `orchestrator`, com o PAT do usuario.
- **Ativa quando:** ler issue, comentarios, anexos, worklogs, transicoes, JQL; comentar ou editar comentario; atualizar resumo/descricao; lancar horas; mudar status; criar issue.
- **Pedido:** "Le a RIC-301 com anexos e me resume os criterios de aceite."
- **Tools em ordem:**
  1. `jira_get_issue` `{ "issueKey": "RIC-301" }`
  2. `jira_download_attachments` `{ "issueKey": "RIC-301", "imagesOnly": false }` (ou `"attachmentIds": "10231,10232"`) -> grava em `data/hr-peoplebudget/out/RIC-301/anexos/`
  3. leitura de cada `path` devolvido
  - Outras operacoes:
    - `jira_search_issues` `{ "jql": "assignee = currentUser() AND statusCategory = \"In Progress\" ORDER BY updated DESC", "maxResults": 20 }`
    - `jira_create_comment` `{ "issueKey": "RIC-301", "body": "h3. (on) Implementacao\n\n*Data:* 26/10/2026 14:00\n..." }`
    - `jira_create_worklog` `{ "issueKey": "RIC-301", "timeSpentSeconds": 10800, "started": "2026-10-26T08:00:00-03:00", "comment": "Implementacao do filtro" }`
    - `jira_get_transitions` `{ "issueKey": "RIC-301" }` -> `jira_update_status` `{ "issueKey": "RIC-301", "transitionId": "31" }`
    - `jira_create_issue` `{ "projectKey": "DRHOPERACAO", "issueType": "Task", "summary": "...", "description": "..." }`
    - `jira_update_issue` `{ "issueKey": "RIC-301", "summary": "...", "description": "h2. Contexto\n..." }` (secao 5.3)
    - `jira_update_comment` `{ "issueKey": "RIC-301", "commentId": "884512", "body": "..." }`
    - `jira_get_worklogs`, `jira_get_myself`, `jira_weekly_report`
- **Resultado:** JSON com `key`, `summary`, `description`, `status`, `url`, `comments`, `attachments`; nas escritas, o link da issue.
- **Cuidados:** texto em **Jira Wiki Markup** (nao Markdown); toda escrita confirmada com o usuario; o link e o campo `url`, nunca montado; `jira_update_issue` substitui a descricao inteira; `jira_update_comment` so em comentario do proprio usuario. Tambem define a regra "Hotfix ou normal" usada pela `git-branch-setup`.

#### azure-devops-connector
- **Serve para:** Boards, Repos, Pipelines, Wiki e Test Plans pelo servidor `azure-devops`, com o PAT pessoal.
- **Ativa quando:** consultar/criar work item, ler codigo e branches, abrir/revisar PR, acompanhar build, ler/publicar wiki, resultados de teste.
- **Pedido:** "Qual foi o ultimo build da pipeline do hr-peoplebudget-management e por que falhou?"
- **Tools em ordem (exemplo build):** `pipelines_definition` (achar a definicao) -> `pipelines_build` -> `pipelines_build_log`. A maioria das tools agrupa operacoes no parametro `action`; uma `action` invalida devolve a lista das validas.
  - Exemplo: `mcp__peoplebudget__azure-devops__wit_work_item` com `{ "action": "get", "id": 123456 }` (ilustrativo: confira o schema anunciado).
- **Resultado:** dados do Azure DevOps; respostas paginadas trazem `continuationToken`.
- **Cuidados:** tools `_write`, `repo_create_branch` e `wiki_upsert_page` alteram o Azure: confirmar antes. Sem `az` CLI, sem REST com PAT. Organizacao/projeto vem de `devops_pr_context`.

#### linear-connector (catalogo; nao materializada no hr-peoplebudget)
- **Serve para:** ler e atualizar o Linear pelo servidor `linear` (API key pessoal). Requer `tracker:linear`.
- **Pedido:** "Le a issue ENG-42 do Linear." Tools: as do servidor `linear` (ver o cadastro).
- **Cuidados:** servidor `linear` esta inativo no seed; so aparece em projeto com Linear como tracker.

#### weekly-leader-report
- **Serve para:** relatorio semanal para a lider, com issues trabalhadas, horas, andamento e impedimentos.
- **Ativa quando:** "relatorio semanal", "report da semana", "enviar para a lider".
- **Pedido:** "Monta o relatorio semanal para a Fulana."
- **Tools:** `jira_weekly_report` `{ "start": "2026-10-19", "end": "2026-10-23", "leader": "Fulana", "template": "<conteudo do template.md da skill>" }`
- **Resultado:** campo `markdown` gravado sem edicao em `docs/weekly-reports/<fileName>` + resumo (`activities`, `totalTime`, `inProgress`, `impediments`).
- **Cuidados:** nao inventar tempo nem impedimento; layout so no `template.md` (Portal).

### 3.2 Banco de dados

#### product-database-query
- **Serve para:** leitura somente do MongoDB do produto por ambiente e por tenant.
- **Ativa quando:** investigar dados de cliente, contar, agregar, avaliar plano e indices, medir volume.
- **Pedido:** "Quantas simulacoes de gestor calculadas tem o cliente PeopleBudgetDEV no ciclo C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898?"
- **Tools em ordem:**
  1. `mongodb-dev__product_db_list_tenants` `{ "search": "PeopleBudget" }`
  2. `product_db_list_collections` `{ "tenant": "PeopleBudgetDEV" }`
  3. `product_db_count` `{ "tenant": "PeopleBudgetDEV", "collection": "SimulationManagement", "filterJson": "{\"BudgetCycleId\":{\"$binary\":{\"base64\":\"...\",\"subType\":\"03\"}}}" }`
  4. quando precisar: `product_db_find` (`limit` padrao 20, teto 200), `product_db_aggregate` (`pipelineJson`), `product_db_explain`, `product_db_explain_query` (`executionStats` padrao false), `product_db_indexes`, `product_db_stats`
- **Resultado:** JSON com o dado e o campo `query` (a consulta executada, inclusive em mongosh) para o usuario conferir.
- **Cuidados:** comece em `mongodb-dev`; avise antes de ir a `mongodb-prod`. `$out`, `$merge` e `$function` sao recusados. Dado pessoal nao vai para comentario, PR ou documento: cite ids e contagens. Correcao de dado nao e por aqui (use `execute-scripts-db`). Tenant especial `peoplebudget` = banco de controle (secao 5.4).

#### execute-scripts-db
- **Serve para:** rodar scripts de banco cadastrados no Portal (Orquestracao > Scripts de Banco) em DEV ou PROD: extracao CSV, ou escrita com dry-run e apply.
- **Ativa quando:** rodar, extrair, exportar ou corrigir dados com script do catalogo, informando `CompanyGroupId`, `TableIndexId`, `BudgetCycleId` etc.
- **Pedido:** "Extrai a lista de simulacoes de gestor do ciclo C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898 do cliente PeopleBudgetDEV em DEV."
- **Tools em ordem:** `db_script_list` -> (pergunta DEV/PROD) -> `product_db_list_tenants` -> (parametros e destino) -> `db_script_run` -> `db_script_run_wait` (repetido) -> [`db_script_run` apply] -> `db_script_run_cancel` se necessario. Exemplo completo na secao 5.1.
- **Resultado:** caminho e linhas de cada CSV (`files`); na escrita, `writes[].matched/modified/deleted` e backup.
- **Cuidados:** o AMBIENTE e o servidor chamado (`mongodb-dev` ou `mongodb-prod`), nao um argumento. GUID e convertido para CSUUID pela tool. Apply so com dry-run concluido ha menos de 60 min, mesmos parametros, mesmo script e "sim" explicito. Acesso so para perfis Desenvolvedor e Administrador. Script inativo = ainda nao convertido do mongosh antigo.

#### lote-contabil-concluir-cancelamento
- **Serve para:** concluir o cancelamento de um lote contabil do realizado travado em Cancelando (6), levando a Cancelado (7).
- **Ativa quando:** lote excluido/reenviado pelo HR Platform ficou em Cancelando e impede reprocessamento.
- **Pedido:** "O lote 300500726 do tenant tenant9f417c4b2351401cb25e261a3ed076d4 travou em Cancelando, ISSUE RIC-310."
- **Tools:** nenhuma tool MCP. Copia o anexo `concluir-cancelamento-lote.js` para `data/hr-peoplebudget/out/{issue}/`, preenche o bloco PARAMETROS (`TENANT_DB`, `LOT_CODE`, `ISSUE`, `APPLY = false`) e roda o dry-run com o executor anexo:
  ```
  SCRIPT_PATH=data/hr-peoplebudget/out/RIC-310/concluir-cancelamento-lote.js mongosh --nodb --quiet --file <pasta da skill>/dry-run-producao.js
  ```
- **Resultado:** plano das etapas 1 a 5 com numeros; o APPLY e entregue para a pessoa rodar no Studio 3T.
- **Cuidados:** o agente nunca grava em producao. **Excecao conhecida:** esta skill conecta pelas variaveis de usuario `MONGO_PROD_CONNECTIONSTRING`/`MONGO_PROD_PWD`, diferente da regra geral "credencial so do banco". Nunca imprimir a senha ou a URI.

#### mongo-query-reviewer
- **Serve para:** revisao MongoDB obrigatoria antes de todo commit Backend, como `MongoDbSpecialist`, com evidencias medidas.
- **Ativa quando:** o Backend chama o especialista (`subagente_mongo` no MAF ou `mongo_review_request` pelo gateway).
- **Pedido (Backend no harness):** "Pede a revisao MongoDB da RIC-301 para o hr-peoplebudget-management com os arquivos staged."
- **Tools em ordem:**
  1. (Backend, no inicio) `mongo_review_require` `{ "executionId": "<id>", "repositories": "hr-peoplebudget-management" }`
  2. (Backend, antes do commit) `mongo_review_request` `{ "executionId": "<id>", "task": "Revisar consultas alteradas em ... arquivos staged: ...; testes: ..." }`
  3. (Especialista) `mongo_review_begin` `{ "executionId": "<id>", "repository": "hr-peoplebudget-management", "runId": "<MongoReviewRunId>" }`
  4. Linha de base (M072): antes de o Backend alterar qualquer consulta, `mongo_review_capture` do formato atual em DEV, com cenario nomeado; a captura grava tempo e o explain executionStats (docs e keys examinados, nReturned, estagio e indice). Apoio: `product_db_indexes`, `product_db_count`, `product_db_stats`, `product_db_explain_query`
  5. Medicao em DEV: `mongo_review_capture` `{ "reviewId": "<id>", "requestJson": "{\"queryName\":\"ListByCycle\",\"environment\":\"dev\",\"tenant\":\"PeopleBudgetDEV\",\"collection\":\"SimulationManagement\",\"scenario\":\"ciclo-grande\",\"filterJson\":\"{...}\",\"limit\":50,\"samples\":11}" }`
  6. `mongo_review_submit` `{ "reviewId": "<id>", "reportJson": "{\"status\":\"no-impact\",\"summary\":\"Sem consulta MongoDB alterada\",\"recommendation\":\"\",\"queries\":[]}" }`
  7. (Devops, antes do commit) `mongo_review_check` `{ "executionId": "<id>", "repository": "hr-peoplebudget-management" }`; `mongo_review_detail` para consultar
- **Resultado:** parecer `completed`, `no-impact` ou `blocked` registrado no banco; ganho calculado pelo servidor.
- **Cuidados:** nunca benchmark em producao; nao preencher `comparison` a mao; index Git alterado depois da revisao exige nova chamada. Reducao de documentos examinados e troca COLLSCAN -> IXSCAN valem mais que a latencia DEV. No harness, o gate de entrega recusa encerrar a ISSUE quando o diff Backend altera acesso ao MongoDB sem parecer ou sem antes/depois comparaveis (mesmo ambiente, cenario e nReturned).

#### orchestrator-db-read
- **Serve para:** leitura controlada do MongoDB do **orquestrador** (agentes, skills, execucoes).
- **Pedido:** "Quais skills o agente CodeReviewer tem no banco?"
- **Tools:**
  - `orchestrator_db_read_list_collections` `{}`
  - `orchestrator_db_read_find` `{ "collection": "agents", "filterJson": "{\"name\":\"CodeReviewer\"}", "projectionJson": "{\"name\":1,\"skills\":1}", "limit": 5 }`
  - `orchestrator_db_read_count` `{ "collection": "executions", "filterJson": "{\"status\":\"Running\"}" }`
- **Cuidados:** somente leitura; colecoes sensiveis nao aparecem. O exemplo da skill usa um campo `operation`, que o schema atual nao tem: use o nome da tool.

### 3.3 Entrega (branch, PR, review)

#### git-branch-setup
- **Serve para:** criar a branch `{ISSUE}` nos repositorios impactados, da base certa (hotfix: `origin/master`/`main`; normal: `targetBranch`, `origin/develop` ou `origin/dev`).
- **Ativa quando:** antes da implementacao; no MAF quem executa e o Devops, chamado pelo Backend/Frontend.
- **Pedido:** "Cria a branch da RIC-301 no Management e no UI."
- **Tools em ordem:** `jira_get_issue` (classificar pela secao "Hotfix ou normal" da `jira-connector`) -> `devops_pr_context` `{ "repoKey": "hr-peoplebudget-management" }` (pegar `targetBranch`) -> git local (`git fetch origin --prune`, `git checkout -b RIC-301 --no-track origin/<base>`).
- **Resultado:** YAML por repositorio com `status`, `base_branch` (= destino do PR) e `base_sha`.
- **Cuidados:** sem commit nem push; nome da branch so `{ISSUE}`; classificacao ambigua -> perguntar.

#### git-pr-open
- **Serve para:** coordenar a entrega por repositorio: validar escopo (arquivo fora do `tecnico.md` aborta), descricao completa, commit, push e chamar a skill do provedor.
- **Pedido:** "Abre o PR da RIC-301 no Management."
- **Tools em ordem:** `devops_pr_context` -> (Backend) `mongo_review_check` -> skill `backend-pr-description`/`frontend-pr-description` -> `git commit` / `git push -u origin RIC-301` -> skill `pr-azure-devops` (`repo_repository`, `repo_pull_request_write`).
- **Resultado:** `ENTREGA_COMPLETA=RIC-301` com URL do PR e `entrega.md` em `data/hr-peoplebudget/out/RIC-301/`. O PR vai para a mesma base de onde a branch saiu (`branch-base.md`).
- **Etapa 7 (M073), obrigatoria apos o PR:** comentario na ISSUE com `jira_create_comment` (ou `jira_update_comment` no proprio comentario de entrega) com resumo, evidencias e o link de cada PR, um por linha; depois concluir a atividade (`ma-hooks track_activity end-activity --issue RIC-301 --status completed` ou `workflow_api_complete_execution`). Como subagente, o Devops so devolve o bloco `PRS:`; quem chamou comenta e conclui.
- **Cuidados:** sem force-push, sem `--amend`, sem `az`/`gh`/`glab`.

#### backend-pr-description / frontend-pr-description
- **Serve para:** preencher o template de PR cadastrado (backend ou frontend) com evidencias.
- **Pedido:** "Gera a descricao do PR backend da RIC-301."
- **Tools:** `devops_pr_context` `{ "repoKey": "hr-peoplebudget-management" }` (traz `prTemplateName`), `jira_get_issue` (campo `url`), git diff local.
- **Resultado:** `data/hr-peoplebudget/out/RIC-301/pr-description-backend.md` (ou `-frontend.md`).
- **Cuidados:** sem template, link, classificacao ou evidencia -> `bloqueado`; `N/A` nao encobre informacao desconhecida.

#### pr-azure-devops
- **Serve para:** publicar o PR no Azure DevOps com a descricao integral e devolver a URL real.
- **Tools em ordem:** `repo_repository` (id do repo) -> `repo_pull_request_write`:
  ```json
  { "action": "create", "repositoryId": "<id>", "project": "<azureProject>",
    "sourceRefName": "refs/heads/RIC-301", "targetRefName": "refs/heads/develop",
    "title": "RIC-301: Filtro por ciclo na exportacao", "description": "<conteudo do arquivo, sem alteracao>" }
  ```
- **Resultado:** `{azureOrganization}/{azureProject}/_git/{repoName}/pullrequest/{pullRequestId}`.
- **Cuidados:** falha ou timeout nao autoriza repetir sozinho; nunca inventar URL.

#### pr-github / pr-gitlab / pr-bitbucket (catalogo; nao materializadas no hr-peoplebudget)
- **Serve para:** o mesmo papel da `pr-azure-devops` para GitHub, GitLab (Merge Request) e Bitbucket. Requerem `repository:github|gitlab|bitbucket`; o Devops recebe so a do provedor do projeto.

#### code-review-quality-gate
- **Serve para:** parecer do CodeReviewer pelo diff do PR, criterio por criterio, com checklist em `data/{slug}/out/{ISSUE}/code-review.md` e gate do SonarQube.
- **Pedido:** "Revisa o PR 4521 da RIC-301."
- **Tools:** `jira_get_issue` (criterios), `repo_pull_request` e `repo_pull_request_thread` (azure-devops) para diff/iteracao/SHA; ferramentas de Sonar quando injetadas.
- **Resultado:** APROVADO, NECESSITA AJUSTES ou REPROVADO, com achados por severidade e arquivo:linha.
- **Cuidados:** comentario inline no diff vira pendencia; nao publica comentario no provedor nem altera codigo.

#### devops-azure-gitflow
- **Serve para:** recomendacoes DevOps (pipelines, release, rollback, observabilidade, fluxo de branches).
- **Pedido:** "Propoe uma estrategia de rollback para a pipeline do Worker."
- **Tools:** `devops_pr_context` (organizacao, projeto, `targetBranch`) e as do `azure-devops-connector` (`pipelines_definition`, `pipelines_build`, ...).
- **Cuidados:** sempre com rollback, custo, seguranca e motivo tecnico; nunca push direto em branch permanente.

### 3.4 Especificacao, documentacao e design

#### sdd-spec-writer
- **Serve para:** refinar a ISSUE em `data/{slug}/out/{ISSUE}/tecnico.md` (escopo, alteracoes, tarefas com aceite, testes), no template `.ai/_shared/templates/spec-assistant/result/tecnico.md`.
- **Pedido:** "Refina a RIC-301 em tecnico.md."
- **Tools:** nenhuma obrigatoria; usa leitura de arquivos e a `jira-connector` para os criterios. Lacunas viram `[PENDENTE: ...]`.

#### markitdown-converter
- **Pedido:** "Converte o PDF anexado da RIC-301 para Markdown."
- **Tools:** `convert_to_markdown` `{ "uri": "file:///C:/Projetos/<repo>/data/hr-peoplebudget/out/RIC-301/anexos/regra.pdf" }` (tambem `https://...` ou `data:...;base64,...`).
- **Cuidados:** saida fica em `data/<projeto>/out/<ISSUE>/`; imagem se le direto, sem converter.

#### microsoft-learn-docs
- **Pedido:** "Como configurar output caching em ASP.NET Core 9? Use a documentacao oficial."
- **Tools em ordem:** `microsoft_docs_search` `{ "query": "ASP.NET Core 9 output caching minimal API" }` -> `microsoft_docs_fetch` `{ "url": "https://learn.microsoft.com/..." }` -> `microsoft_code_sample_search` `{ "query": "output caching", "language": "csharp" }`
- **Cuidados:** respeitar o `TargetFramework` do projeto; citar o link.

#### drawio-diagrams
- **Pedido:** "Desenha o fluxo do dry-run e apply dos scripts de banco em draw.io."
- **Tools em ordem:** `get_drawio_reference` `{ "format": "mermaid" }` -> `open_drawio_mermaid` (com o Mermaid). Arquivo existente: `list_pages` -> `get_page` -> `set_page`. Icones: `search_shapes`.
- **Cuidados:** arquivo em `data/<projeto>/out/<ISSUE>/`; nomes iguais aos do codigo.

#### figma-design
- **Pedido:** "Implementa a tela deste link: figma.com/design/AbC123/Orcamento?node-id=1-23."
- **Tools em ordem:** `get_metadata` (fileKey `AbC123`, nodeId `1:23`) -> `get_design_context` -> `get_variable_defs` -> `get_code_connect_map`; `get_screenshot` para evidencia.
- **Cuidados:** token pessoal do Figma; divergencia design x regra: apontar, nao escolher.

#### tdn-business-rules-extractor
- **Pedido:** "Extrai a pagina TDN pageId 745751561 para as regras de negocio."
- **Tools:** nenhuma tool MCP; usa o utilitario .NET:
  ```
  dotnet run --project src/scripts-utils/tdn-extractor -- --page-id 745751561 --output .ai/{slug}/stack/business-rules
  ```
- **Cuidados:** precisa do cookie de sessao TDN (o agente TDN Extractor le de `TDN_COOKIE` ou pergunta); conteudo fiel, imagens em `assets/images/`.

### 3.5 Testes

#### playwright-browser
- **Pedido:** "Reproduz o bug da RIC-301 na tela de exportacao em DEV e tira evidencia."
- **Tools em ordem:** `browser_navigate` `{ "url": "https://<ambiente-dev>/..." }` -> `browser_snapshot` -> `browser_click` / `browser_type` pela `ref` -> `browser_wait_for` -> `browser_take_screenshot` -> `browser_close`. Investigacao: `browser_console_messages`, `browser_network_requests`.
- **Cuidados:** snapshot antes de agir; evidencias em `data/<projeto>/out/<ISSUE>/evidencias/`; nao testar em producao sem pedido; `browser_run_code_unsafe` so em ultimo caso.

#### cypress-new-tests-generator
- **Pedido:** "Cria specs Cypress para os criterios da RIC-301 na tela de exportacao."
- **Tools:** nenhuma tool MCP; trabalha nos repos cadastrados em Configuracao pessoal no Portal e consulta `.ai/{slug}/stack/automation-system/`.
- **Cuidados:** seletores `data-cy`/`data-testid`, sem `cy.wait(<numero>)`, segredos so por `Cypress.env()`.

### 3.6 Memoria e tracking

#### update-project-memory
- **Pedido:** "Registra a licao aprendida da RIC-301 sobre CSUUID."
- **Tools:** nenhuma tool MCP (Read/Write/Edit locais). Fatos duraveis em `<root>/data/memory/`, licoes em `<root>/data/{slug}/out/{ISSUE}/lessons-learned.md`.

#### workflow-api-tool
- **Serve para:** tracking de execucao pelas tools nativas, sem REST manual.
- **Tools:**
  - `workflow_api_start_tracking` `{ "sprint": "22", "activity": "RIC-301", "context": "backend", "projects": "hr-peoplebudget-management" }` (`projects` e texto separado por virgula)
  - `workflow_api_record_step` `{ "executionId": "<id>", "agentName": "Product Owner", "stepOrder": 1, "output": "Resumo do resultado" }`
  - `workflow_api_approve_step` `{ "executionId": "<id>", "stepOrder": 1, "approved": true, "feedback": "ok" }`
  - `workflow_api_complete_execution`, `workflow_api_fail_execution` (`reason`), `workflow_api_get_execution`, `workflow_api_list_executions` (`activity`, `status`, `fromIso`, ...)
- **Cuidados:** a skill mostra `"operation"` e `projects` como array nos exemplos; o schema atual usa o nome da tool e `projects` como texto. No harness o registro da atividade e pelo `ma-hooks track_activity`, nao por aqui.

#### workflow-tracker
- **Serve para:** referencia legada do tracking via REST (`/api/executions/...`). O caminho principal e a `workflow-api-tool`. Use so como fallback operacional; a sessao vem de `ma-hooks auth_status`, sem senha.

### 3.7 Monitoramento

#### datadog-monitoring
- **Serve para:** saude e investigacao do RH - Orcamento em producao (US1) pelo MCP `datadog`, com o PAT pessoal.
- **Ativa quando:** "como esta o RH - Orcamento", erro, lentidao, alerta, incidente, logs, metricas, APM, SLO, error tracking, criar monitor (rascunho) ou notebook.
- **Pedido:** "Como esta o RH - Orcamento agora?"
- **Tools em ordem:** `get_datadog_dashboard` (`q7h-iad-mhu`) -> `search_datadog_monitors` -> `search_datadog_incidents` -> `search_datadog_error_tracking_issues` + `search_datadog_logs` -> `apm_get_service_health` ou `aggregate_spans` -> `get_datadog_metric` -> `search_datadog_slos`. Exemplo completo na secao 5.2.
- **Resultado:** resumo de 3 a 6 linhas (verde/atencao/critico), tabela por service, queries e links.
- **Cuidados:** producao e so leitura; `create_datadog_monitor` (sempre rascunho, depois de `validate_datadog_monitor`) e `create_datadog_notebook`/`edit_datadog_notebook` so com confirmacao. Nao ha tool para apagar/alterar dashboard, error tracking ou regras de APM (cortadas por `omit_tools`).

### 3.8 Fora do catalogo (para nao confundir)

| Skill | Situacao |
|---|---|
| `workflow-basic`, `workflow-sdd-simple` | Removidas pela M024 (`DropManualWorkflowPaths`): workflow roda so no MAF. Os seeds `.SKILL.txt` ainda existem no repo. |
| `jira-report` | Skill pessoal em `~/.claude/skills/`, fora do catalogo; usa `JIRA_HOST`/`JIRA_API_TOKEN` do ambiente, o que contraria a regra do projeto. Prefira `jira-connector` + `jira_search_issues`. |

---

## 4. Catalogo de agentes

Lista do `PROJECT.md` (15 agentes). Skills e tools vem do cadastro; abaixo, o que seeds e migrations atribuem (o Portal pode ter acrescentado mais). Em todo agente, no harness: "Atue como `<Agente>` seguindo a definicao em `.ai/_shared/agents/<arquivo>.agent.md`", com o guardrail do papel.

| Agente (exibicao) | Papel | Skills | MCP / tools | Workflows |
|---|---|---|---|---|
| `ProductOwner` (PO) | Le a issue, anexos e links; contexto de negocio + criterios Dado/Quando/Entao; so avanca com certeza 100 | `jira-connector`, `update-project-memory`, `azure-devops-connector`, `drawio-diagrams`, `markitdown-converter`, `figma-design`, `playwright-browser` | orchestrator, azure-devops, markitdown, drawio, figma, playwright | Fora do SDD atual |
| `RoundtableFacilitator` (Mesa Redonda) | Conduz a mesa redonda e registra ata com decisoes | - | - (subagentes PO, Analista, Arquiteto) | Fora do SDD atual |
| `RequirementsAnalyst` (An. Requisitos) | Requisitos rastreaveis e cenarios BDD | `sdd-spec-writer`, `jira-connector` + as de PO (figma, playwright, ...) | orchestrator, azure-devops, markitdown, drawio, figma, playwright | `sdd-simple` |
| `SystemsArchitect` (Arquiteto) | Refinamento tecnico curto (onde alterar, tasks, testes DEV com dados reais) | `sdd-spec-writer`, `product-database-query`, `microsoft-learn-docs`, `jira-connector`, ... | orchestrator, azure-devops, markitdown, drawio, mongodb-dev, mongodb-prod, microsoft-learn | Fora do SDD atual |
| `ExpertDeveloper` (Backend) | Implementa backend com build/testes verdes; ciclo-jira; linha de base MongoDB; comentario de entrega com PRs | `product-database-query`, `microsoft-learn-docs`, `jira-connector`, ... | orchestrator (incl. `mongo_review_require/request`), mongodb-dev/prod, microsoft-learn; subagentes `subagente_devops`, `subagente_mongo` | `basic`, `sdd-simple` |
| `FrontendSpecialist` (Frontend) | Implementa frontend com i18n e gates; ciclo-jira; comentario de entrega com PRs | `cypress-new-tests-generator`, `figma-design`, `playwright-browser`, `microsoft-learn-docs`, ... | orchestrator, azure-devops, figma, playwright, microsoft-learn; `subagente_devops` | `basico-frontend`, `sdd-simple` |
| `DevopsEngineer` (Devops) | Branch pela base certa, commit, push e PR para a mesma base, bloco `PRS:` (subagente do Backend/Frontend); recomendacoes DevOps | `devops-azure-gitflow`, `git-branch-setup`, `git-pr-open`, `backend-pr-description`, `frontend-pr-description`, `pr-azure-devops`, `jira-connector`, `azure-devops-connector` | orchestrator (`devops_pr_context`, `mongo_review_check`), azure-devops, microsoft-learn | via subagente |
| `MongoDbSpecialist` (Mongo) | Revisao MongoDB antes do commit Backend, com linha de base e explain antes/depois | `mongo-query-reviewer`, `product-database-query` | `mongo_review_begin/submit/capture/check/detail`, `product_db_*` | via `subagente_mongo` / `mongo_review_request` |
| `CodeReviewer` (Revisor de Codigo) | Revisao fullstack pelo diff, checklist em `code-review.md`; exigido pelo gate de entrega do harness antes do PR | `code-review-quality-gate` | orchestrator, azure-devops, markitdown, drawio, microsoft-learn | quando incluido no workflow |
| `TestAutomation` | Testes automatizados Cypress (POM, evidencia por criterio) | `cypress-new-tests-generator` | - | quando incluido |
| `TestingSpecialist` (QA) | Valida criterio a criterio, relatorio de QA | - | - | quando incluido |
| `TestingValidator` (Auditor) | Audita evidencias do QA, parecer tecnico final | - | - | quando incluido |
| `ProductOwnerFinal` (Review) | Gate final de negocio, DoD, relatorio executivo, comentario no Jira | `jira-connector` | orchestrator (incl. `jira_update_issue`/`jira_update_comment`), azure-devops, markitdown, drawio | `basic`, `basico-frontend`, `sdd-simple` |
| `ExecuteScriptsDB` (Scripts de Banco) | Executa scripts do catalogo em DEV/PROD | `execute-scripts-db` | `db_script_list/get/run/run_wait/run_cancel`, `product_db_list_tenants` | nenhum workflow atual |
| `DatadogMonitor` (Monitor Datadog) | Saude e investigacao do RH - Orcamento em producao | `datadog-monitoring` | 36 tools do servidor `datadog` | nenhum workflow atual |

O SDD atual inicia no RequirementsAnalyst e reutiliza o Refinamento com certeza >= 80%. Backend e frontend seguem em paralelo por escopo, com planos e gates humanos individuais. O fluxo e a ativacao estao em [SDD com requisitos e ramos paralelos](workflow-sdd-requisitos-paralelos.md).

Notas por agente (como acionar e exemplo de pedido):

- **ProductOwner** - Portal: nao participa do SDD atual, que inicia pelo Analista de Requisitos. Harness: "Atue como ProductOwner para a RIC-301: leia a issue e os anexos e produza contexto de negocio e criterios de aceite." Tools tipicas: `jira_get_issue`, `jira_download_attachments`, `convert_to_markdown`.
- **RoundtableFacilitator** - Portal: removido do SDD atual; pode ser usado em outros workflows configurados. Harness: "Atue como Mesa Redonda e consolide as posicoes de PO, Analista e Arquiteto sobre a RIC-301 em ata."
- **RequirementsAnalyst** - Harness: "Atue como Analista de Requisitos e converta os criterios da RIC-301 em RF/RNF e Gherkin com matriz de rastreabilidade."
- **SystemsArchitect** - Harness: "Atue como Arquiteto e gere o tecnico.md da RIC-301, com plano de testes DEV usando dados reais do mongodb-dev." Tools: `product_db_find`, `product_db_indexes`, `microsoft_docs_search`. Pela M053 deixou de criar branch (isso e do Devops).
- **ExpertDeveloper** - Portal: fase de implementacao do `basic`/`sdd-simple`; pede branch e PR por `subagente_devops` `{ "tarefa": "Criar a branch da ISSUE RIC-301 nos repositorios hr-peoplebudget-management." }` e revisao por `subagente_mongo`. Harness: "Atue como Backend na RIC-301 seguindo o tecnico.md"; antes de alterar consulta, linha de base; antes do commit, `mongo_review_request`. Instrucao `ciclo-jira` (M068, M073): ler e entender a ISSUE e os anexos, comentar o plano, lancar horas sem duplicar (`jira_get_worklogs` antes de `jira_create_worklog`), comentar ao final com resumo, evidencias e o link de cada PR e concluir a atividade.
- **FrontendSpecialist** - Portal: fase de implementacao do `basico-frontend`/`sdd-simple`. Harness: "Atue como Frontend na RIC-301 a partir do frame do Figma e do tecnico.md." Delega branch/PR ao Devops e segue a mesma `ciclo-jira` do Backend; nao passa pelo MongoDbSpecialist.
- **DevopsEngineer** - Portal: chamado como subagente. Harness: "Atue como Devops: crie a branch da RIC-301 no Management" ou "abra o PR da RIC-301" (skills `git-branch-setup`, `git-pr-open`). Hotfix parte de `origin/master`/`main`; atividade normal de `origin/develop`/`dev`. O PR vai para a mesma base; como subagente, termina com o bloco `PRS:` (uma linha por repositorio com a URL real) e nao comenta nem encerra pelo chamador.
- **MongoDbSpecialist** - Portal: `subagente_mongo` do Backend. Harness: o Backend chama `mongo_review_request` `{ "executionId": "<id>", "task": "..." }`, que executa o especialista no servidor e registra a chamada.
- **CodeReviewer** - Harness: "Atue como Revisor de Codigo e revise o PR 4521 da RIC-301 com a skill code-review-quality-gate." No gate de entrega, o `code-review.md` precisa ser gravado depois da ultima alteracao do diff, antes do commit, push e PR.
- **TestAutomation / TestingSpecialist / TestingValidator** - Fora dos tres workflows atuais; no Portal so rodam se um workflow os tiver como fase. Harness: "Atue como QA e valide os criterios da RIC-301 com evidencia por criterio."
- **ProductOwnerFinal** - Portal: ultima fase dos tres workflows. Harness: "Atue como Review, valide o parecer tecnico da RIC-301 e publique o comentario de aprovacao no Jira" (`jira_create_comment` com emoji `(y)`; se ENTREGUE, pergunta antes de `jira_update_status`).
- **ExecuteScriptsDB** - Portal: a mesma capacidade fica na tela Orquestracao > Scripts de Banco (lista, converte, edita e executa com progresso). Pelo MAF so roda se um workflow tiver o agente como fase; nenhum dos workflows atuais tem. Harness: "Atue como ExecuteScriptsDB" ou `/execute-scripts-db`. Persona do cadastro: pergunta primeiro "Qual script voce quer executar?" e "Iremos executar em DEV ou PROD?".
- **DatadogMonitor** - Mesma situacao no MAF. Harness: "Atue como DatadogMonitor: como esta o RH - Orcamento?" ou `/datadog-monitoring`.

### 4.1 Gate de entrega do harness

Quando a ISSUE e conduzida pela sessao com harness, o ma-hooks confere a entrega no fim de cada turno (hook `delivery_coverage_gate`: Stop no Claude Code e no Codex, agentStop no Copilot, AfterAgent no Gemini) e no `track_activity end-activity`. As etapas sao avaliadas em ordem; a primeira pendencia volta ao agente como instrucao:

1. Cobertura do `tecnico.md`: cada tarefa e repositorio com diff, ou linha justificada em `data/{slug}/out/{ISSUE}/nao-aplicavel.md`.
2. Linha de base MongoDB: diff Backend que altera acesso ao MongoDB exige parecer do MongoDbSpecialist e capturas antes/depois comparaveis (`no-impact` libera).
3. Parecer do CodeReviewer em `code-review.md`, posterior a ultima alteracao do diff.
4. Commit, push e PR da branch da ISSUE para a mesma base de origem (`branch-base.md`, ou merge-base).
5. Comentario no tracker depois do PR, com a URL de cada PR e pelo menos 200 caracteres de resumo.
6. Fechar a atividade: enquanto a execucao estiver aberta no Portal, o gate pede o `end-activity`.

Anti-loop: no maximo 3 bloqueios seguidos para as mesmas pendencias; depois o fim de turno so avisa e o `end-activity` continua recusando (exit 5). Override: `end-activity --force-close --reason "..."` (minimo 15 caracteres), registrado na execucao. O `end-activity` tambem envia os tokens acumulados das sessoes antes de concluir. Pelo Portal (MAF) o hook nao roda: ao concluir o workflow, o MAF comenta na ISSUE os PRs do campo `prs` quando o agente ainda nao comentou.

Diagramas: [Arquitetura, orquestrador e fluxo dos agentes](../manual/11-agentes.html#arquitetura) e [Execucao da atividade: gate de entrega e tokens](processo-execucao-de-atividade.html).

Agentes que **nao** estao no catalogo do projeto:

| Agente | Situacao |
|---|---|
| `WorkflowOrchestrator` | `isActive=false` no seed; o MAF conduz o workflow. Arquivo `.ai/_shared/agents/workflow-orchestrator.agent.md` e legado. |
| `DeliveryEngineer` | `isActive=false` no seed; o papel passou ao Devops (M053). |
| `TDN Extractor` | So em arquivo (`.ai/_shared/agents/tdn-extractor.agent.md`); executa a skill `tdn-business-rules-extractor` isolado e devolve um resumo. |

---

## 5. Destaques com exemplos completos

### 5.1 ExecuteScriptsDB

**A) Extracao com BudgetCycleId (DEV, com ISSUE)**

```
Operador: /execute-scripts-db Quero a lista de simulacoes de gestor do ciclo
          C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898, cliente PeopleBudgetDEV. ISSUE RIC-301.
```

0. (se ainda nao feito) `track_activity start-harness --issue RIC-301` -> `[OK]`.
1. `mcp__peoplebudget__mongodb-dev__db_script_list` `{ "search": "simulacao gestor" }` -> mostra os ativos com `runnableHere=true`, ex.: `simulation-management.lista-simulacao-gestor` (parametros `BudgetCycleId (guid, obrigatorio)`, `Status (int[], opcional)`).
2. Agente: "Iremos executar em DEV ou PROD?" -> Operador: "DEV".
3. `mongodb-dev__product_db_list_tenants` `{ "search": "PeopleBudgetDEV" }` -> confirma `client` e `database`.
4. Resumo: script `simulation-management.lista-simulacao-gestor` v1, DEV, tenant PeopleBudgetDEV, `BudgetCycleId=C8B2...`, destino `data/hr-peoplebudget/out/RIC-301/extracoes/`. (Em PROD, pede confirmacao explicita.)
5. `mongodb-dev__db_script_run`:
   ```json
   { "script": "simulation-management.lista-simulacao-gestor", "tenant": "PeopleBudgetDEV", "mode": "extract",
     "parameters": { "BudgetCycleId": "C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898" }, "issue": "RIC-301" }
   ```
   -> `{ "runId": "<runId>", "status": "queued", "hint": "Execucao em fila. Acompanhe com db_script_run_wait ..." }`
6. Laco de `mongodb-dev__db_script_run_wait` `{ "runId": "<runId>" }` (padrao `stepPercent=5`, `timeoutSeconds=50`, maximo 110). A cada retorno, uma linha:
   ```
   5% - 1.720 de 34.400 linhas (passo simulacoes)
   10% - 3.440 de 34.400 linhas (passo simulacoes)
   ...
   100% - concluido
   ```
   Repete enquanto `status` for `queued` ou `running`; para em `succeeded`, `failed` ou `cancelled`.
7. Resultado: `files[].path` e `files[].rows`, ex.: `data/hr-peoplebudget/out/RIC-301/extracoes/<arquivo>.csv - 34.400 linhas`.

**B) Sem ISSUE: destino perguntado**

Sem ISSUE na sessao, `outputPath` e obrigatorio e precisa ser pasta absoluta:

```
Agente: Nao ha ISSUE nesta sessao. Em qual pasta (caminho absoluto) devo gravar o CSV?
Operador: C:\Temp\extracoes
```
```json
{ "script": "table-index.tabelas-e-indices", "tenant": "PeopleBudgetDEV", "mode": "extract",
  "parameters": { "CompanyGroupId": "3F2A9C10-7B44-4E1A-9D0B-1C2D3E4F5A6B" },
  "outputPath": "C:\\Temp\\extracoes" }
```
(`TableIndexId` e opcional nesse script; chaves conferidas com `db_script_list`.)

**C) Escrita: dryRun -> apply com dryRunId (PROD)**

1. `mongodb-prod__db_script_list` -> `data-fix.excluir-turnover-curve-empresas-diferentes` (`writes=true`, parametro `SimulationManagementId (guid, obrigatorio)`).
2. Confirmacao explicita de PROD.
3. `mongodb-prod__db_script_run`:
   ```json
   { "script": "data-fix.excluir-turnover-curve-empresas-diferentes", "tenant": "<cliente>", "mode": "dryRun",
     "parameters": { "SimulationManagementId": "C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898" }, "issue": "RIC-310" }
   ```
4. `db_script_run_wait` ate `succeeded`. Mostrar backup (`files` com `role` de backup) e `writes[].matched` (ex.: "deleteMany atingiria 128 documentos").
5. So com "sim" do operador:
   ```json
   { "script": "data-fix.excluir-turnover-curve-empresas-diferentes", "tenant": "<cliente>", "mode": "apply",
     "dryRunId": "<runId do dry-run>",
     "parameters": { "SimulationManagementId": "C8B2D284-DE7D-4FA1-8CD2-6F9374D6C898" }, "issue": "RIC-310" }
   ```
6. `db_script_run_wait` ate o fim -> informar `writes[].deleted`/`modified`.

Recusas do apply: script mudou, parametros diferentes ou dry-run com mais de 60 minutos. Cancelar: `db_script_run_cancel` `{ "runId": "<runId>" }`. Falha: mostrar `error` e nao repetir sem pedido.

### 5.2 DatadogMonitor

**A) Checagem de saude**

```
Operador: Como esta o RH - Orcamento agora?
```

1. `mcp__peoplebudget__datadog__get_datadog_dashboard`
   ```json
   { "dashboard_id": "q7h-iad-mhu", "include_widgets": true,
     "telemetry": { "intent": "Health check of the RH - Orcamento product; read project filters from its dashboard" } }
   ```
   Anota `env:prd`, `kube_namespace:(rh-peoplebudget OR rh-payroll-calculator)`, `service:(rh-peoplebudget-* OR rh-payroll-calculator-*)`.
2. `search_datadog_monitors`
   ```json
   { "query": "tag:(RH-PEOPLEBUDGET OR RH-PAYROLL-CALCULATOR)", "sort": "-status",
     "telemetry": { "intent": "List project monitors in alert, warn or no data" } }
   ```
3. `search_datadog_incidents` `{ "query": "state_category:live", "telemetry": { "intent": "Active incidents for the product" } }`
4. `search_datadog_error_tracking_issues` (novos e regressoes) e
   ```json
   { "query": "service:(rh-peoplebudget-* OR rh-payroll-calculator-*) env:prd status:error",
     "from": "now-1h", "to": "now", "use_log_patterns": true, "pattern_group_by": ["service"],
     "telemetry": { "intent": "Group recent error logs by service" } }
   ```
   (`search_datadog_logs`)
5. `apm_get_service_health` (ou `aggregate_spans` para taxa de erro e p95), `apm_latency_bottleneck_summary` se houver lentidao.
6. `get_datadog_metric` das metricas do dashboard (CPU, memoria, fila Pub/Sub `gcp.pubsub.subscription.num_undelivered_messages`).
7. `search_datadog_slos`.

Resposta esperada: primeira linha com o critico (se houver), resumo de 3 a 6 linhas, tabela por service, queries usadas e links do Datadog; horarios em America/Sao_Paulo. Janela: ultima 1 h comparada com 24 h. Fila alta durante calculo e esperada; problema e nao drenar.

**B) Investigacao**

```
Operador: O portal-api ficou lento entre 10h e 10h30 de hoje. Investiga.
```

1. Dashboard (filtros) -> 2. `aggregate_spans` / `apm_latency_bottleneck_summary` na janela -> 3. `search_datadog_spans` e `get_datadog_trace` de um trace lento -> 4. `search_datadog_logs` + `analyze_datadog_logs` (contagem por campo) -> 5. `search_datadog_events` (deploys e mudancas). Ignorar ruidos `502:Bad Gateway` e pull do Pub/Sub.
Conclusao: causa provavel, evidencias (links e queries), impacto (tenants, periodo) e proximo passo.
Se o operador pedir registro: mostrar a definicao e, com confirmacao, `create_datadog_notebook` com titulo `RIC-123 - Investigacao lentidao portal-api`; para monitor, `validate_datadog_monitor` e depois `create_datadog_monitor` (rascunho, nao notifica).

### 5.3 jira_update_issue

```
Operador: Acrescenta na descricao da RIC-301 a secao "Fora do escopo" com a exportacao em PDF.
```

1. Prioridade zero: `start-harness --issue RIC-301`.
2. `jira_get_issue` `{ "issueKey": "RIC-301" }` -> guardar `description` atual integral.
3. Montar o texto final preservando tudo o que existe e acrescentando a secao em Wiki Markup:
   ```
   h2. Contexto
   (texto original preservado)

   h2. Fora do escopo
   * Exportacao em PDF
   ```
4. **Mostrar o texto final ao operador** e pedir confirmacao (a descricao informada SUBSTITUI a atual).
5. `jira_update_issue`
   ```json
   { "issueKey": "RIC-301", "description": "h2. Contexto\n(texto original preservado)\n\nh2. Fora do escopo\n* Exportacao em PDF" }
   ```
   `summary` vazio = nao altera. Retorno `{ issueKey, updated }`.
6. Confirmar com o link (`url` do `jira_get_issue`).

Para corrigir um comentario proprio: `jira_get_issue` (id em `comments`) -> mostrar o novo texto -> `jira_update_comment` `{ "issueKey": "RIC-301", "commentId": "884512", "body": "h3. (on) Implementacao\n..." }`. Essas duas tools foram dadas (M067) a todo agente que ja tinha `jira_create_comment`; e a mesma escrita que o Portal faz ao publicar o refinamento.

### 5.4 product_db_* com tenant "peoplebudget" (banco de controle)

Nos servidores `mongodb-dev`/`mongodb-prod`, alem dos tenants de cliente, o valor `tenant: "peoplebudget"` le o **banco de controle**: `TenantInformation`, `IntegrationError`, `HRPlatformIntegrationError`, `IntegrationFormulatorError` (erros e retornos de integracao e dataload). O `product_db_list_tenants` devolve isso em `controlDatabase` e `controlDatabaseHint`.

```
Operador: Teve erro de integracao do HR Platform para o cliente X ontem em producao?
```

1. `mongodb-prod__product_db_list_tenants` `{ "search": "X" }` -> descobre o database do cliente e o `controlDatabase`.
2. `mongodb-prod__product_db_list_collections` `{ "tenant": "peoplebudget" }`
3. `mongodb-prod__product_db_count`
   ```json
   { "tenant": "peoplebudget", "collection": "HRPlatformIntegrationError",
     "filterJson": "{\"DateCreated\":{\"$gte\":{\"$date\":\"2026-10-25T03:00:00Z\"}}}" }
   ```
4. `mongodb-prod__product_db_aggregate`
   ```json
   { "tenant": "peoplebudget", "collection": "IntegrationError",
     "pipelineJson": "[{\"$match\":{\"DateCreated\":{\"$gte\":{\"$date\":\"2026-10-25T03:00:00Z\"}}}},{\"$group\":{\"_id\":\"$Message\",\"total\":{\"$sum\":1}}},{\"$sort\":{\"total\":-1}}]",
     "limit": 20 }
   ```
   (nomes de campo ilustrativos: confira o shape com um `product_db_find` de `limit` 1 e projecao.)
5. `product_db_find` com projecao minima para amostras. A saida marca `tenant: "(banco de controle peoplebudget)"` e traz `query` para conferencia.

Regras: somente leitura; cite ids e contagens, sem dado pessoal; o filtro pelo cliente depende do campo de tenant da colecao (confirme no shape). Pelo servidor `orchestrator`, as `product_db_*` usam o tenant DEV padrao e nao ha `product_db_list_tenants`.

---

## 6. Solucao de problemas

| Sintoma | Causa provavel | O que fazer |
|---|---|---|
| Tool nao aparece na sessao | Perfil de capacidades do projeto nao satisfaz o `requires` (ex.: `tracker:jira`, `repository:azuredevops`, `project:hr-peoplebudget`) | Conferir projeto ativo no bloco `CONTEXTO DA SESSAO` e o cadastro do projeto (tracker/repositorio) |
| Tool nao aparece | Admin desligou a tool no cadastro do servidor (`isEnabled=false`) ou o servidor esta inativo | Ver Orquestracao > Servidores MCP; nao ha caminho alternativo |
| Tool aparece mas falha "precisa do seu token" / "nao configurada para o seu usuario" | Credencial pessoal ausente ou vencida | Cadastrar/renovar em Configuracao pessoal (Integracoes para Jira; MCPs para Azure DevOps, Figma; MCPs com token proprio para datadog). Nunca usar variavel de ambiente |
| `db_script_*` recusado | Perfil sem acesso (so Desenvolvedor e Administrador) ou ambiente do banco nao cadastrado | Pedir perfil no Portal; admin cadastra em Configuracao de sistema > Bancos do produto |
| Skill nova nao existe em `.claude/skills` | Sincronizacao do Ambiente nao rodou depois da mudanca no Portal | Rodar a Sincronizacao do Ambiente; nao criar skill em disco |
| Lista de tools velha | A ponte responde a CLI do cache por 60 s e, com catalogo anunciado, so sonda mudanca a cada 5 min | Esperar o ciclo ou abrir sessao nova |
| HTTP 429 no gateway | Muitas sessoes abertas, cada uma com sua ponte | A ponte ja espera mais entre tentativas (backoff ate 5 min) e mantem a ultima lista boa; feche sessoes antigas do Claude/Copilot na maquina |
| HTTP 401 na ponte | Token do harness ausente ou vencido | Gerar em Configuracao pessoal > Token do harness e rodar a Sincronizacao do Ambiente |
| HTTP 403 | Usuario/projeto/permissao | Conferir usuario, projeto ativo e permissoes no Portal |
| `contexto indisponivel: sem token` no inicio | Credencial do harness ausente do perfil local | Mesmo procedimento do 401 |
| Servidor `peoplebudget` sem tools / API fora | API nao subiu (sessao com `Nao` ou servico parado) | Rodar `start-workflow-ai.exe` e `ma-hooks harness on --session <id>`; a ponte avisa a CLI quando a API voltar |
| Escrita bloqueada no harness | ISSUE nao registrada | `track_activity start-harness --issue <ISSUE>` e conferir `[OK]` |
| `jira_*` "JQL invalida" | Nome de status inexistente | Usar `statusCategory in ("To Do","In Progress","Done")` |
| Apply recusado | Dry-run com mais de 60 min, parametros/script diferentes | Novo dry-run com os mesmos parametros |
