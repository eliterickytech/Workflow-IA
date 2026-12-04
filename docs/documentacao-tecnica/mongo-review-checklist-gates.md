# Revisao MongoDB, tarefas e numeracao dos gates

## Causas confirmadas

- Cards de aprovacao usavam step-4 diretamente como rotulo. Agora recebem a sequencia
  do plano da execucao atual. A chave persistida e os registros historicos nao mudam.
- SetSteps recusava tarefas quando a ISSUE tinha criterios de aceite. A restricao
  foi removida: tarefas e criterios coexistem, com evidencias independentes.
- A captura de baseline resolvia apenas tenants, rejeitando o banco de controle
  peoplebudget mesmo quando a conexao o liberava para leitura.
- mongo_review_request esperava toda a chamada do especialista dentro do pedido MCP.
  O relato de 300 segundos era timeout da solicitacao; nao comprovava acesso negado.

## Fluxo corrigido

mongo_review_request autoriza a execucao e persiste um pedido na fila local.
Retorna status e requestId imediatamente. Chamadas repetidas enquanto ativo usam
o mesmo pedido. mongo_review_status consulta andamento e resultado sem iniciar
outra chamada; confere projeto, dono e equipe antes de ler o estado.

O consumidor exige maquina e conta de processo da origem. Cria um escopo de servicos
por trabalho e restaura a identidade do dono/projeto. O contexto DEV vem de
project_settings do projeto, relido antes da execucao. O alvo e ReviewTenant do
ambiente DEV (PeopleBudgetDEV no HR PeopleBudget), distinto de ControlDatabase.
O nome/database e enviado sem credencial no prompt. Um teste de leitura com prazo de 40 segundos
antecede a invocacao do modelo. As fases distinguem configuracao, conexao e especialista.
O pedido nao depende da duracao da chamada HTTP/MCP original. O especialista tem prazo
de 20 minutos; interrupcoes ficam registradas sem repeticao automatica do modelo.
A consulta de status espera ate 20 segundos quando ativo (limite de 30), reduzindo
voltas do modelo. As respostas nao repetem o texto da tarefa em cada consulta.

A implementacao segue a orientacao de escopos em BackgroundService da Microsoft:
https://learn.microsoft.com/dotnet/core/extensions/scoped-service.

A captura continua limitada a DEV e operacoes de leitura. O banco de controle e
aceito apenas nesse caminho de leitura; ResolveTenant continua impedindo que
scripts de escrita o escolham como tenant. completed da fila significa chamada
encerrada, nao parecer aprovado. mongo_review_check permanece obrigatorio.

O implementador deve registrar tarefas antes de editar e marcar cada uma com
arquivo/teste da revisao atual. O runtime recusa avancar ao CodeReviewer se o
checklist existente nao tiver tarefas ou alguma ainda estiver pendente. Criterios
de aceite nao sao marcados a partir de uma declaracao generica de build/testes.

M084 / 1.83.0 publica as instrucoes e a consulta de status no catalogo e cria o
indice da fila. Nao reescreve resultados nem marca retroativamente tarefas antigas.

## Prova de acesso real

Executado pelo mesmo servico de conexao do Worker, sem iniciar seus hosted services,
invocar LLM ou chamar a API do harness:

```text
dotnet run --no-build --project src/backend/PeopleBudget.Orchestrator.Worker -- --probe-product-dev hr-peoplebudget
```

Resultado observado em 03/11/2026:

```json
{"environment":"dev","database":"peoplebudget","Ok":true,"TenantCount":22,"collectionCount":13,"operation":"read-only-probe","reviewTenant":"PeopleBudgetDEV","reviewDatabase":"tenant0159a3f6aec1457ca9700341d88ce49a","reviewCollectionCount":186}
```

Esse resultado comprova conexao e leitura da base cadastrada na maquina local.
Nao e baseline das consultas alteradas e nao equivale a aprovacao do especialista.

O cadastro DEV tem campos separados para ControlDatabase (peoplebudget) e
ReviewTenant (PeopleBudgetDEV). O segundo pode ser conferido e alterado em
Configuracao de sistema > Bancos do produto > DEV. A migracao inicializa o alvo
do HR PeopleBudget apenas quando ausente, preservando credenciais e alvos personalizados.

## Verificacao do codigo

- Suite completa do backend: 5.856 aprovados, zero falhas.
- Revisao dos novos casos MongoDB apos o ultimo ajuste: 35 aprovados.
- Frontend direcionado a rotulos, checklist e tempo de aprovacao: 9 aprovados.
- Build da solucao e build do frontend aprovados.
- Migracao 1.83.0 aplicada em workflow-ai.
- Nao houve retomada automatica da atividade, revisao real do especialista com LLM ou marcacao
  retroativa de tarefas sem evidencia.
