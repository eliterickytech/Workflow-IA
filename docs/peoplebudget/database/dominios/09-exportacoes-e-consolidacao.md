# Dominio 09 - Exportacoes e consolidacao

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


Saida de dados: relatorio que o usuario baixa, consolidacao de cenarios e integracao com
sistemas externos (Gesplan). Inclui tambem a central de processamento e o billing.

Campos herdados: ver [../01-convencoes.md](../01-convencoes.md).

---

## `ExportQueue`

Pedido de exportacao. Guarda o filtro aplicado, o progresso do fatiamento e o link final.

**Entidade:** `ExportQueue` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#exportqueue). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Subdocumento `FilterExport`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#exportqueue). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indice:** `Active + UserName` (a tela lista as exportacoes do proprio usuario).

---

## `ExportQueueConsolidated`

Junta varias exportacoes em um arquivo unico.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

## `ExportQueueIds` e `ExportQueueCostCenterIds`

Controle de fatiamento. TTL 7 dias.

- `ExportQueueIds`: `{ CorrelationId, ExportQueueId, ToComposeFile }`
- `ExportQueueCostCenterIds`: `{ CorrelationId, ExportQueueId }`

`ToComposeFile` marca as fatias que entram na montagem do arquivo final.

---

## Consolidacao de cenarios

### `ScenariosConsolidationExport`

Execucao da consolidacao, inclusive o envio para o sistema externo.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#exportqueueids). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `ScenariosConsolidation`

O dado consolidado em si: uma linha por estrutura x conta x competencia. **Colecao de
negocio** - e a partir dela que se compara cenarios.

**Entidade:** `ScenariosConsolidation` (worker-product, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#exportqueueids). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Repare que aqui a estrutura vem por **codigo**, nao por id - o destino e um sistema
externo que nao conhece os Guids do PeopleBudget.

### `ScenariosConsolidationCopy`

Copia da consolidacao entre ciclos.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#exportqueueids). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `ScenariosConsolidationExportError`

`{ ScenariosConsolidationExportId, Message }`.

### `ScenariosConsolidationExportIds`

`{ ScenariosConsolidationExportId, ToComposeFile, SaveAllocation }`. TTL 7 dias.

### `ScenarioCosolidationExportProcessingIntegrationIds`

Controle da integracao externa item a item. TTL 7 dias. (A grafia `Cosolidation` sem o
segundo `n` e do codigo.)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#exportqueueids). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `ProcessingCenter`

Central de processamento: visao unica das rotinas em execucao no tenant. E a colecao que
alimenta a tela de acompanhamento.

**Entidade:** `ProcessingCenter` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

`ProcessOriginId` e a chave para pular da central para o objeto real - mas o tipo do objeto
depende de `Routine`.

---

## `Billing`

Consumo por processo, para faturamento.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#billing). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indice:** `ExecutionId + ProcessId`.
