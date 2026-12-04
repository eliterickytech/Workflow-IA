# Estado atual e historico da sincronizacao

Abrir a tela deve verificar o conteudo atual sem aplicar uma sincronizacao.

## Ambiente

- A consulta compara os arquivos e seus conteudos canonicos com as fontes do
  projeto e do usuario. Considera skills, anexos, copias nos harnesses, MCP,
  instrucoes, diagramas, templates, arquivos de catalogo e bootstrap.
- Grupo alinhado aparece como `Sincronizado`; arquivo ausente, alterado ou
  ultrapassado pelo banco deixa o grupo `Pendente`.
- A verificacao nao chama os runners de escrita, nao remove arquivos e nao
  salva `user_sync_control`. A inspecao de bootstrap tambem nao publica novas
  versoes no banco.
- `UserSyncControl.UpsertCatalog` atualiza os grupos sem alterar `UpdatedAt`.
  A data apresentada e a que estava persistida antes da consulta. Sem registro,
  o campo mostra `nunca sincronizado`; datas de criacao dos grupos nao servem
  como fallback.
- Durante a verificacao, a tela mostra `Verificando`. Durante uma sincronizacao
  solicitada pelo usuario, continua exibindo o progresso de execucao.
- Falta de erros nao significa que os grupos estejam sincronizados. O aviso
  de ambiente em dia e o botao Continuar exigem todos os grupos resolvidos.

## Catalogo

- `GET /api/catalog-sync/status` compara os conteudos atuais no escopo permitido
  do projeto ativo. Nao inicia runs, aplica alteracoes ou grava status de sync.
- `lastScannedAt` indica a verificacao atual. `lastSynchronizedAt` vem do ultimo
  run Apply/Seed finalizado pelo usuario naquele projeto. Dry-run nao altera
  essa informacao.
- Cada familia exibe `Sincronizado` quando nao ha divergencias ou `Pendente`
  quando ha arquivos/registros fora de sincronia.
- A simulacao descreve pendencias planejadas, sem afirmar que alinhou os itens.

As grades das duas abas nao possuem coluna de acao. Os comandos gerais ficam
no cabecalho e os detalhes de erros ficam na propria situacao do grupo.

## Evidencias automatizadas

- 194 testes de sincronizacao da infraestrutura aprovados.
- 5 testes de dominio da sincronizacao aprovados.
- 192 testes da suite completa do frontend aprovados.
- Regressao coberta: abrir/reabrir nao muda a data historica; verificar nao
  exporta arquivos nem registra run; editar arquivo apos a verificacao muda a
  familia para Pendente; dry-run nao e usado como ultima sincronizacao.

Nenhuma sincronizacao de arquivos do usuario e executada para validar esta
correcao. Os testes de escrita usam ambientes temporarios e isolados.
