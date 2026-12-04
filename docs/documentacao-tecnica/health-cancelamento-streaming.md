# Health, cancelamento e respostas em streaming

## Evidencias de 05/11/2026

O log do operador registrou GET /health com HTTP 500 depois de 5003 ms. A pilha
passou por CatalogSyncHealthCheck, CatalogSyncService.GetStatusAsync e a leitura
de catalog_files no MongoDB. O health check fazia a mesma varredura completa da
tela de sincronizacao. O cancelamento da requisicao era tratado como erro interno.

Os logs da API tambem mostraram POST /mcp cancelados durante uma resposta em
streaming. O GlobalExceptionHandler tentava definir HTTP 500 quando os cabecalhos
ja tinham sido enviados. Isso gerava StatusCode cannot be set because the response
has already started e multiplicava os registros de erro da mesma requisicao.
Swagger aparecia na pilha como middleware intermediario, sem evidencia de ser a causa.

## Correcao

- /health verifica somente a disponibilidade da raiz local .ai/. Nao instancia
  o sincronizador, nao varre arquivos e nao consulta MongoDB. Raiz disponivel
  retorna Healthy; ausente retorna Degraded. Esse resultado nao declara que os
  catalogos estao sincronizados nem valida a conexao do banco.
- A conferencia de divergencias continua completa na tela de sincronizacao.
- Cancelamento com RequestAborted sinalizado retorna 499 quando os cabecalhos
  ainda nao foram enviados. Nao grava JSON de erro nem registra excecao interna.
- Se a resposta ja comecou, a conexao e encerrada sem alterar status, cabecalhos
  ou acrescentar JSON ao streaming. Falhas reais permanecem no log original.
- Cancelamento interno do servidor, sem desconexao do cliente, permanece visivel
  como HTTP 503 com mensagem de operacao interrompida.
- O registro HTTP envolve o tratamento de excecoes para observar o resultado final
  e evitar relatar cancelamentos tratados como HTTP 500.
- Os contratos existentes de erros de dominio e erro interno foram preservados.

## Validacao

Dez testes aprovados em memoria, sem acessar a API local ou banco externo:
endpoint /health com raiz presente e ausente, verificacao de que o sincronizador
nao e chamado, cliente cancelado, streaming iniciado com diferentes excecoes,
cancelamento interno e manutencao dos contratos JSON. A API foi recompilada e
reiniciada a partir de src/backend/PeopleBudget.Orchestrator.API/bin/Debug/net9.0.
Os binarios de .validation foram usados somente pelos testes.

Evidencias locais: logs/health-errors-tests.log, logs/health-errors-api-build.log
e logs/health-errors-api.stdout.log.

Referencias oficiais:
- https://source.dot.net/Microsoft.AspNetCore.Diagnostics/ExceptionHandler/ExceptionHandlerMiddlewareImpl.cs.html
- https://learn.microsoft.com/aspnet/core/fundamentals/best-practices#do-not-modify-the-status-code-or-headers-after-the-response-body-has-started
- https://learn.microsoft.com/aspnet/core/host-and-deploy/health-checks
