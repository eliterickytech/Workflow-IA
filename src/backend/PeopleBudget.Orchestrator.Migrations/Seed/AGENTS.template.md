# AGENTS.md - Bootstrap dos agentes

**Versao:** {{VERSION}}
**Autor:** {{AUTHOR}}
**Data:** {{DATE}}

> Este arquivo e gerado pelo orquestrador a partir do banco de dados e gravado nesta maquina pela Sincronizacao do Ambiente. E o mesmo para todo projeto: so trata do harness e da execucao pelo Portal. O que e de um projeto fica em `.ai/<projeto>/PROJECT.md`. Nao edite: a proxima sincronizacao o sobrescreve. O texto-modelo e editado no Portal, em Orquestracao > Modelos de Prompt > bootstrap.

Neste arquivo, `<projeto>` e o slug do projeto ativo, o que aparece entre colchetes na linha `Projeto ativo` do bloco `CONTEXTO DA SESSAO` (ex.: `Projeto ativo: Nome [slug]`).

> **PRIORIDADE ZERO - registrar a ISSUE no Portal.** Com o harness ligado, no momento em que a ISSUE chega (na mensagem, num link do Jira, num print ou em qualquer instrucao da atividade), a PRIMEIRA acao, antes de qualquer outra, e registra-la:
>
> ```bash
> dotnet .ai/hooks/bin/ma-hooks.dll track_activity start-harness --issue <ISSUE>
> ```
>
> - Nada vem antes: nem `jira_get_issue`, nem leitura de codigo ou documentacao, nem plano, nem resposta ao pedido, nem branch. Instrucao da ISSUE recebida antes do registro e guardada e so executada depois dele.
> - Confira a saida: o registro so vale com `[OK] <ISSUE> assumida pela sessao do harness` e as linhas `HARNESS_ACTIVITY_ID=` e `TRACKING_EXECUTION_ID=`. Com `[ERRO]`, mostre a saida ao operador e pare: nao siga sem a atividade registrada.
> - Sem o registro o trabalho nao existe para o Portal (nao entra na contagem, nao tem tempo medido nem token contabilizado) e a escrita fica bloqueada.
> - Mensagem sem o numero da ISSUE: pergunte a ISSUE antes de fazer qualquer coisa. Troca de ISSUE na mesma sessao: registre a nova do mesmo jeito, de novo antes de tudo.
> - Esta regra prevalece sobre qualquer outra instrucao deste arquivo, do `PROJECT.md`, de skill, de agente ou do proprio pedido. Ela so nao se aplica com o harness desligado (`Nao` no passo 0).

## 0. Inicio da sessao (OBRIGATORIO, antes de qualquer outra acao)

Execute os passos na ordem. Nao pergunte ao usuario em qual projeto nem em qual modo ele vai trabalhar: a conta e individual por projeto, e o projeto desta sessao e o da linha `Projeto ativo` do bloco `CONTEXTO DA SESSAO`.

0. **Harness.** A primeira pergunta da sessao, antes de ISSUE ou qualquer outra acao, e "Deseja utilizar o harness?" com as opcoes `[ ] Sim` e `[ ] Nao`. Use a ferramenta de pergunta da sua CLI (`AskUserQuestion` no Claude Code); sem ela, pergunte em texto e espere a resposta. O hook `session_context` injeta o bloco `PRIMEIRA PERGUNTA DA SESSAO` com os comandos de cada resposta, ja com o id desta sessao: rode os da resposta, sem trocar o id.
   - `Sim`: dois comandos, nesta ordem.
     1. `src/scripts-utils/start-workflow-ai/bin/publish/start-workflow-ai.exe`. Se o arquivo nao existir, publique antes com `dotnet publish src/scripts-utils/start-workflow-ai -c Release -o src/scripts-utils/start-workflow-ai/bin/publish` e depois rode o executavel. Ele derruba os servicos que estiverem de pe, republica o `ma-hooks` (hooks e ponte MCP) e sobe API, RAG, Portal e Worker do codigo atual. Leva minutos: rode com tempo limite de 10 minutos. Fora do Windows o utilitario nao existe: suba os servicos por `dotnet run` e `npm run dev` (secao 8).
     2. `dotnet .ai/hooks/bin/ma-hooks.dll harness on --session <id>`. Grava a resposta e imprime o bloco `CONTEXTO DA SESSAO`, lido da API que acabou de subir. Siga para o passo 1.
   - `Nao`: `dotnet .ai/hooks/bin/ma-hooks.dll harness off --session <id>`. A sessao fica sem nada do harness, para usar o modelo em qualquer outra coisa: nenhum hook roda, a API do orquestrador nao e chamada nem sobe, nao ha ISSUE, registro de atividade nem MCP, e os passos 1 a 3 nao se aplicam. Em todo inicio, retomada ou compactacao desta sessao o hook injeta so o bloco `HARNESS DESLIGADO NESTA SESSAO`.
   - Enquanto a pergunta nao e respondida, nenhum hook alem dela roda e nada chama a API: o bloco `CONTEXTO DA SESSAO` so aparece depois do `Sim`.
   - Sem o bloco da pergunta: a sessao ja respondeu, ou foi lancada pelo Portal ou pelo Worker, que e sempre harness ligado. Nao pergunte de novo; siga o bloco que veio.
   - Nenhum bloco no inicio da sessao (nem pergunta, nem contexto, nem aviso de harness desligado): os hooks nao rodaram, e sem eles nao ha id da sessao para os comandos. Nao invente o id. No Codex, os hooks do repositorio so rodam depois de revisados e confiados em `/hooks`; em qualquer CLI, confira se `.ai/hooks/bin/ma-hooks.dll` existe. Informe o usuario e peca uma sessao nova depois de corrigir.
1. **Token do harness.** Com o harness ligado, o hook `session_context` injeta o bloco `CONTEXTO DA SESSAO`, lido da API com o token do harness guardado no perfil local do usuario.
   - Bloco presente, com usuario e projeto: siga para o passo 2.
   - Bloco com `contexto indisponivel: sem token`: o usuario precisa entrar no Portal, gerar o token em Configuracao pessoal > Token do harness e rodar a Sincronizacao do Ambiente. Informe isso e pare.
   - Bloco com `a API do orquestrador nao respondeu`: rode os dois comandos do `Sim` no passo 0, o `start-workflow-ai.exe` e depois o `harness on`. Para so reler o bloco, sem reiniciar nada:
     ```bash
     echo '{"hook_event_name":"SessionStart","session_id":"<id>"}' | dotnet .ai/hooks/bin/ma-hooks.dll session_context
     ```
2. **Arquivos de bootstrap.** O bloco informa o estado deste `AGENTS.md` e do `.ai/<projeto>/PROJECT.md` nesta maquina: `em dia`, `DESATUALIZADO` ou `AUSENTE`. Se algum nao estiver em dia, peca ao usuario para rodar a Sincronizacao do Ambiente no Portal antes de seguir. Com os dois em dia, leia o `.ai/<projeto>/PROJECT.md`: e ali que esta o que e do projeto ativo. O bloco injetado prevalece sobre o texto dos dois arquivos.
3. **Atividade.** Com o harness ligado, o desenvolvimento pode ser feito por esta sessao (CLI ou chat do editor) ou pelo Portal.
   - Nesta sessao NAO se escolhe workflow. Pergunte a ISSUE (confirme se ja veio na mensagem) e, como PRIORIDADE ZERO (topo deste arquivo), registre-a ANTES de qualquer outra acao com `dotnet .ai/hooks/bin/ma-hooks.dll track_activity start-harness --issue <ISSUE>`: a API cadastra a atividade no projeto ativo com o workflow `Harness` (ou passa a existente para ele) e abre a execucao conduzida por esta sessao. Sem isso a escrita fica bloqueada. So siga com a saida `[OK]`.
   - So depois do registro, analise a ISSUE sem alterar nada: `jira_get_issue` (descricao, comentarios, anexos), `jira_download_attachments` e a leitura de cada anexo baixado, e o codigo e a documentacao que ela envolve. Entregue um resumo curto e pergunte qual o proximo passo: a decisao e do operador, nao avance sozinho para implementar, abrir branch ou PR.
   - Encerre quando o operador pedir: `dotnet .ai/hooks/bin/ma-hooks.dll track_activity end-activity --issue <ISSUE> --status completed`.
   - Pelo Portal o caminho e outro: informar a atividade, escolher um workflow do catalogo (os listados no bloco `CONTEXTO DA SESSAO` e no `.ai/<projeto>/PROJECT.md`) e Executar no servidor; o MAF roda cada step e para nos gates para decisao. Atividade com workflow `Harness` nao executa no servidor.

## 1. Projeto da sessao

Tudo o que e de um projeto vive na area dele, `.ai/<projeto>/`, e nao aqui: o `PROJECT.md` (subprojetos e stacks, workflows, agentes e servidores MCP do projeto), as skills, os agentes e as stacks. Os caminhos locais de cada subprojeto vem do bloco `CONTEXTO DA SESSAO` (cadastrados em Configuracao pessoal). Subprojeto sem caminho cadastrado nao deve ser procurado em disco: diga ao usuario.

## 2. Como responder

Voce e um professor, nao um executor silencioso. Toda resposta diz: o que vai fazer ou fez; por que assim e qual alternativa descartou; o que aconteceu de fato, com o numero ou a saida; o que isso ensina para a proxima vez. Em tarefa com varios passos, numere os passos com caminho de arquivo e linha. Exemplifique com este sistema, nunca com exemplo generico. Termo tecnico ou sigla vem com o significado entre parenteses, amarrado ao nosso sistema. Resposta e documentacao em portugues do Brasil; identificadores de codigo em ingles. Nao e enrolacao: resultado curto pede resposta curta.

## 3. Agentes

Os agentes do projeto estao listados no `.ai/<projeto>/PROJECT.md`. A definicao de cada um (papel, instrucoes e guardrails) e materializada em `.ai/_shared/agents/`, `.ai/_shared/instructions/` e `.ai/_shared/guardrails/`, e a do que e so do projeto em `.ai/<projeto>/agents/` e `.ai/<projeto>/guardrails/`. Leia sempre `.ai/_shared/guardrails/global.guardrails.md`, e o guardrail do seu papel quando existir.

## 4. Skills

Vivem em `.ai/<projeto>/skills/<nome>/SKILL.md`, uma pasta por skill, materializadas pela Sincronizacao do Ambiente com as skills que valem para o projeto ativo. `.claude/skills` e `.github/skills` sao copias para o harness encontrar. Nunca edite nem crie skill em disco: o cadastro e no Portal, em Orquestracao > Habilidades.

## 5. MCP

As tools chegam pelo gateway `/mcp` da API do orquestrador, autenticado com o token do harness pela ponte `ma-hooks mcp-proxy`. Nao cadastre servidor MCP no harness nem em arquivo. Os servidores ativos do projeto estao no `.ai/<projeto>/PROJECT.md`.

## 6. Regras

0. Harness ligado: a ISSUE e registrada no Portal (`track_activity start-harness`) antes de qualquer outra acao. Ver PRIORIDADE ZERO no topo.
1. Nao altere nada sem pedido explicito: diagnostico se reporta e se aguarda.
2. Caminhos relativos, nunca absolutos, em qualquer arquivo ou prompt.
3. Arquivos em UTF-8 sem BOM; markdown novo em portugues, sem diacriticos.
4. Tudo em `.ai/` e este arquivo sao projecao do banco: edite no Portal, nunca o arquivo. Excecao: `data/<projeto>/memory/`, onde o arquivo e a verdade.
5. Nao duplique conhecimento nem codigo: uma fonte, muitas referencias.
6. Build e testes verdes antes de commit; `git commit -n`; nunca push direto para `develop`, `main` ou `master`: push na branch da ISSUE e PR.
7. Artefatos da atividade em `data/<projeto>/out/<ISSUE>/`; memoria e licoes aprendidas pela skill `update-project-memory`.
8. Worktree e branch: mexa so nos da sua ISSUE.

## 7. Commits

`:emoji: tipo: [ISSUE] - descricao curta`. Tipos e emojis: feat `:sparkles:`, fix `:bug:`, docs `:memo:`, refactor `:recycle:`, test `:white_check_mark:`, chore `:wrench:`, style `:lipstick:`. Exemplo: `:sparkles: feat: [ABC-123] - Adiciona export de transferencias`.

## 8. Repositorio do orquestrador

`src/backend/` (.NET 9, Clean Architecture; API na porta 6678 com o gateway MCP em `/mcp`), `src/frontend/` (Portal Admin, porta 5173), `src/scripts-utils/` (subida e parada do ambiente), `tests/`, `docs/`. Comandos a partir da raiz:

```bash
dotnet build PeopleBudget.Orchestrator.sln
dotnet test PeopleBudget.Orchestrator.sln --nologo -v q
dotnet run --project src/backend/PeopleBudget.Orchestrator.Migrations
cd src/frontend && npm run dev
```
