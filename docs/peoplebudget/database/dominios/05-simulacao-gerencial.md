# Dominio 05 - Simulacao gerencial

Revisao estrutural: 18/10/2026. Este guia preserva o contexto funcional do dominio. Campos, tipos e indices tem fonte unica no [catalogo auditado](../05-campos-e-indices-auditados.md). Relacoes e regras narrativas precisam ser confrontadas com o caso de uso atual antes de uma alteracao.


Cenario em que o **gestor** trabalha sua area: mexe em pessoas, cria vagas, aplica acao
salarial, define curvas de ferias e turnover, e submete para aprovacao.

Diferenca para o dominio 06: a simulacao **gerencial** e por area/gestor e opera sobre
colaboradores nominais; a de **planejamento** e corporativa e opera sobre a estrutura.

Campos herdados: ver [../01-convencoes.md](../01-convencoes.md).

---

## `SimulationManagement`

Cabecalho do cenario, com todo o controle de progresso do calculo.

**Entidade:** `SimulationManagement` (library, base `Entity`)

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagement). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Aprovacao

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagement). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

### Marcacao de alteracoes

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagement). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Esses tres campos existem para o sistema saber o que precisa recalcular.

### Progresso do calculo

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagement). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `SimulationManagementMonth`

Progresso do calculo por competencia. Uma linha por mes do cenario.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagementmonth). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indice:** `SimulationManagementId + YearMonth`.

---

## `SimulationManagementCollaborator`

O que o gestor mexeu em cada colaborador. Um documento por
funcionario x cenario, com quatro blocos de alteracao embutidos.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagementcollaborator). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indice:** `SimulationManagementId + EmployeeId + Active`.

---

## `SimulationManagementJob`

Vaga simulada: nova posicao, substituicao ou reposicao.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagementjob). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

## `SimulationManagementJobIntegration`

Status da integracao das vagas do cenario para o modulo de requisicoes.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

---

## `SimulationManagementSalaryAction`

Acao salarial coletiva aplicada a uma estrutura, mes a mes.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagementsalaryaction). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

**Indice:** cobre a combinacao completa das seis dimensoes + `SimulationManagementId`.

---

## `SimulationManagementOvertime`

Valores de hora extra por estrutura.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagementovertime). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

No repo `management` existe a entidade `OvertimeCurve`, que herda de
`SimulationManagementOvertime` - e a mesma colecao, nao um armazenamento separado.

---

## `SimulationManagementVacationCurve`

Curva de ferias: percentual de pessoas em ferias por mes.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagementvacationcurve). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

## `SimulationManagementTurnoverCurve`

Curva de turnover, mesma ideia.

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagementturnovercurve). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

Ambas tem indice que desce ate `Months.Month` - a consulta por mes dentro do array e
caminho quente.

---

## `SimulationManagementAlert` e `SimulationManagementError`

Saida do calculo. Alerta nao impede o resultado; erro sim.

`SimulationManagementAlert`:

Campos e tipos atuais: [catalogo auditado](../05-campos-e-indices-auditados.md#simulationmanagementalert). Consulte tambem os [enumeradores](../06-enumeradores-auditados.md) para status e discriminadores.

`SimulationManagementError`: `{ SimulationManagementId, Message }`.

---

## Onde fica o resultado

O resultado do calculo **nao** fica neste dominio: ele e gravado em `BudgetAllocation` e
`BudgetAllocationAccounting` (dominio 04 e 03), amarrado ao ciclo do cenario. As colecoes
`SimulationManagementCalculation*` (dominio 07) sao apenas a fila de execucao e tem TTL.
