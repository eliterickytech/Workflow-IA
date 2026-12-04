# Resultado individual do checklist por etapa

O checklist inicia com todos os itens pendentes, inclusive os criterios de aceite.
A ausencia de evidencia nao representa erro. O Portal exibe relogio neutro para
pendente, visto verde para sucesso e X vermelho apenas para falha registrada.

O agente consulta `checklist_get`, identifica a propria etapa e tentativa e usa
`checklist_check` com `executionId`, `stepOrder`, `stepRunId`, `itemId`, `evidence`
e `succeeded`. O valor `true` confirma sucesso; `false` registra falha com evidencia.
O parametro omitido preserva o comportamento de sucesso dos clientes anteriores.
Itens ainda nao avaliados permanecem pendentes, mesmo se a execucao falhar.

Uma nova chamada pode corrigir um resultado na mesma tentativa. A ultima evidencia
determina o estado e as evidencias anteriores permanecem armazenadas. Uma nova
tentativa continua exigindo suas proprias evidencias. A confirmacao da finalizacao
permanece exclusiva do sistema. Falhas sao sinalizadas sem adicionar bloqueios ao
fluxo ou dispensar a decisao humana nos handoffs.

O bloco gerenciado do `plan.md` indica Pendente, Sucesso ou Erro para cada item.
As marcacoes antigas sem o campo `succeeded` continuam representando sucesso.
A migration M091 (1.90.0) atualiza as instrucoes dos tres agentes no banco,
preservando os demais textos. Os arquivos de projecao nao devem ser editados.

Validacao: testes do componente, servico, tool nativa, serializacao BSON,
sincronizacao do plano, dominio e migration. A validacao automatizada nao substitui
a verificacao visual no navegador. Uma chamada de agente ja iniciada conserva as
instrucoes e o catalogo carregados no inicio da chamada; as novas instrucoes
passam a valer nas proximas chamadas apos atualizar os servicos.

## Validacao local em 04/11/2026

- Migration 1.90.0 aplicada com sucesso na base workflow-ai.
- Frontend: 26 testes aprovados e build de producao aprovado.
- Infraestrutura: 21 testes aprovados, incluindo compatibilidade BSON e migration.
- Dominio: 10 testes aprovados.
- Servico de checklist: testes de estados, evidencias e retomada aprovados.
- A execucao DRHOPERACAO-919 estava em andamento no ExpertDeveloper. API e Worker
  foram preservados para nao interrompe-la; o registro explicito de erro por item
  requer o proximo carregamento dos binarios atualizados desses servicos.

Atualizacao posterior em 04/11/2026: depois de a execucao pausar para aprovacao,
API e Worker foram recompilados e reiniciados com os binarios atualizados. O suporte
aos resultados por item foi carregado junto com a correcao de handoff da versao
1.91.0, documentada em aprovacao-handoff-sem-reexecucao.md.
