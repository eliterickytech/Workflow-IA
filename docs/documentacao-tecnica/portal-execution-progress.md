# Progresso e tempos da execucao no Portal

## Objetivo

Identificar onde o operador espera durante uma execucao no Portal, antes de alterar limites de voltas ou atribuir a demora ao modelo. Esta entrega adiciona medicoes e visibilidade; nao comprova, sozinha, reducao de custo ou de duracao das atividades.

## O que foi instrumentado

- Uma tentativa de cada etapa registra espera por vaga, preparacao, instrucao, recuperacao de conhecimento, indice do repositorio, contexto das ferramentas, montagem do prompt, agente, CLI e gravacao do resultado.
- A primeira saida da CLI e o primeiro evento reconhecido do modelo sao medicoes diferentes. Mensagens de inicializacao e stderr nao comprovam resposta do modelo.
- As chamadas de ferramenta sao contadas por identificador distinto nos eventos reconhecidos de Claude e Gemini. Outras CLIs mostram sinais de saida sem inferir a ferramenta.
- A mesa redonda informa o agente observado durante a composicao de cada participante. Ramos do grafo possuem tentativas distintas.
- O intervalo antes da primeira tentativa inclui fila e preparacao inicial; nao deve ser interpretado como tempo exclusivo de fila.

## Contrato e armazenamento

`GET /api/executions/{id}/progress` retorna metadados das tentativas. Uma lista vazia indica ausencia de medicoes, inclusive para execucoes anteriores a esta entrega. A rota requer autenticacao e usa a mesma area RBAC das atividades.

A colecao `execution_progress` usa o identificador textual da execucao como `_id`. Cada tentativa atualiza somente sua entrada em `runs`, sem substituir o agregado principal nem os demais ramos. A consulta usa a chave primaria; nao exige indice secundario ou migration de dados antigos.

O publicador agrupa as mudancas em intervalos de dois segundos. Sem mudanca, nao escreve. Ao encerrar a tentativa, realiza uma ultima gravacao. Falha de telemetria e registrada em log e nao altera o resultado do agente. Cada operacao de escrita possui cancelamento apos dois segundos.

Nao sao persistidos prompts, pensamento, comandos, parametros ou conteudo dos arquivos. O historico mantem as ultimas 64 transicoes por tentativa e informa quantas anteriores foram omitidas. Os tempos de ramos paralelos podem se sobrepor.

## Comportamento da tela

O painel aparece na atividade ao vivo e no detalhe da execucao. Consulta o endpoint a cada dois segundos enquanto a execucao esta pendente ou rodando. Na aprovacao ou encerramento, consulta novamente e para o polling.

O relogio da tela nao altera o horario do ultimo evento. Apos 30 segundos sem evento, mostra ausencia de novos sinais sem afirmar travamento. Erro de consulta recebe aviso separado. Uma tentativa sem encerramento registrado, em execucao terminal, aparece como ultimo estado observado; a tela nao a apresenta como trabalho ainda rodando.

## Validacao e uso

- Testes exercitam eventos JSON fragmentados, duplicados e invalidos, linhas grandes, isolamento entre ramos, falha do armazenamento e persistencia concorrente em MongoDB temporario.
- Testes do painel cobrem ausencia de eventos, paralelo, fila, aprovacao, erro de consulta e execucao encerrada com ultimo estado incompleto.
- Para disponibilizar a funcionalidade, publicar API, Worker e frontend com esta versao. Uma execucao ja iniciada por um Worker antigo nao recebe instrumentacao retroativa.
- A validacao automatizada usa bancos temporarios. Nao inicia atividade real nem consome uma chamada adicional ao modelo.

## Proxima medicao

Executar atividades comparaveis no harness e no Portal com o mesmo modelo, configuracao e estado inicial dos repositorios. Comparar duracao total, tempo antes da primeira etapa, espera por vaga, preparacao de contexto, primeiro evento do modelo, validacoes, consumo novo/cache e conclusao com os mesmos criterios de aceite.

Nesta primeira entrega, a coleta detalhada das fases cobre o workflow do Portal. O harness continua usando seu tracking existente. Ainda sera necessario normalizar os dois caminhos para um comparativo automatico.

## Referencias tecnicas

- `src/backend/PeopleBudget.Orchestrator.Application/Services/ExecutionProgressScope.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliProgressObserver.cs`
- `src/frontend/src/pages/Executions/ExecutionProgressPanel.tsx`
- Contexto assincrono: https://devblogs.microsoft.com/dotnet/configureawait-faq/
- Temporizador assincrono: https://learn.microsoft.com/dotnet/api/system.threading.periodictimer.waitfornexttickasync?view=net-9.0
