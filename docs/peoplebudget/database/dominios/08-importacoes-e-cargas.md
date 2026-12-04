# Dominio 08 - Importacoes e cargas

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


Dois caminhos distintos de entrada de dado:

1. **Importacao de arquivo** (usuario sobe um CSV/Excel pelo portal) - colecoes
   `*Import`, `*ImportError`, `Message*`.
2. **Data load da HR Platform** (carga automatica por entidade) - `RequestDataLoad*`.

Campos herdados: ver [../01-convencoes.md](../01-convencoes.md).

---

## Padrao das importacoes de arquivo

Toda importacao segue a mesma anatomia, o que torna as colecoes intercambiaveis na leitura:

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Os erros ficam sempre em uma colecao irma com `{ <Import>Id, LineNumber, Message }`.
As colecoes `Message*` sao a mensageria que fatia o arquivo em blocos, com
`{ LineNumber?, StartByte?, FileId, MessageImportControlType }` e TTL de 7 dias.

---

## Importacao de orcamento

### `BudgetCycleImport`

Campos do padrao acima, mais:

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

As alocacoes geradas guardam `BudgetCycleImportId` - da para rastrear qual importacao
criou cada linha de `BudgetAllocation`.

### `BudgetCycleImportError`

`{ BudgetCycleImportId, LineNumber, Message }`.

### `MessageBudetCycleImport`

`{ BudgetCycleImportId, LineNumber?, StartByte?, FileId, MessageImportControlType }`.
TTL 7 dias. **O nome da colecao tem a grafia `Budet` no codigo** - nao e erro de digitacao
desta documentacao.

---

## Importacao de grupos de centro de custo

### `CostCenterGroupImport`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `CostCenterGroupImportLine`

Linha ja interpretada do arquivo, antes de virar hierarquia.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `CostCenterGroupImportLineErrors`

`{ CostCenterGroupImportId, LineNumber, Message }`.

### `MessageCostCenterGroupImport`

`{ CompanyGroupId, LineNumber?, StartByte?, FileId, MessageImportControlType }`. TTL 7 dias.

---

## Importacao de beneficios

### `EmployeeBenefitPlanImport`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `EmployeeBenefitPlanImportError`

`{ EmployeeBenefitPlanImportId, LineNumber, Message }`.

### `MessageEmployeeBenefitPlanImport`

`{ EmployeeBenefitPlanImportId, LineNumber?, StartByte?, FileId, MessageImportControlType }`.
TTL 7 dias.

O resultado da importacao vira `EmployeeBenefitPlan` (dominio 10).

---

## Importacao de valores para o planejamento

Dois tipos: **nominal** (valor por funcionario) e **nao nominal** (valor por estrutura).

### `SimulationPlanningNominalImport` / `SimulationPlanningNonNominalImport`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `SimulationPlanningNominalValues`

Resultado da importacao nominal - **esta e a colecao de negocio**, nao some com TTL.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `SimulationPlanningNonNominalValues`

Mesma ideia, mas por estrutura em vez de funcionario.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Erros e mensageria

- `SimulationPlanningNominalImportError`: `{ SimulationPlanningNominalImportId, LineNumber, Message }`
- `SimulationPlanningNonNominalImportError`: `{ SimulationPlanningNonNominalImportId, LineNumber, Message }`
- `MessageSimulationPlanningNominalImport` e `MessageSimulationPlanningNonNominalImport`:
  padrao de mensageria, TTL 7 dias.

---

## Carga de dados da HR Platform (data load)

Fluxo automatico que traz as entidades da plataforma de RH para o tenant.

### `RequestDataLoad`

Um documento por entidade carregada.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `RequestDataLoadError`

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `RequestDataLoadProcessingIds`

Idempotencia da carga: indice **UNIQUE** em `CorrelationId + RecordId` impede reprocessar
o mesmo registro.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `DataLoadErrorCatalog`

Catalogo de erros, com texto nos tres idiomas.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### `DataLoadEntityTdnMap`

De/para entre entidade da carga e a documentacao no TDN.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `FileRead`

Colecao com indice declarado (`Active`) e **sem entidade nos repositorios analisados**.
Pelo nome, controla leitura de arquivo. Tratar como legado ate confirmacao no banco.
