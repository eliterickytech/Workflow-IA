# Dicionario de termos de negocio

De/para entre o vocabulario que o USUARIO digita e a colecao que responde. Existe
porque os nomes das colecoes sao em ingles tecnico e nao batem com o que se pergunta
no dia a dia — "empresa" nao e `Company`, e nao deve ser inferido apenas pelo nome da classe.

> **Status: revisado pelo dominio em 04/08/2026.** As tres ambiguidades que estavam
> marcadas foram decididas pelo usuario e viraram regra abaixo.

Revisao estrutural: 18/10/2026. As decisoes de vocabulario abaixo foram preservadas. Contagens antigas nao foram revalidadas; use o [catalogo de campos](05-campos-e-indices-auditados.md) e os [enumeradores](06-enumeradores-auditados.md) para formular a consulta atual.

## Regras de consulta

1. **Filtrar `Active: true` nas entidades com esse campo**, salvo consulta historica ou pedido explicito diferente. Nao aplicar o filtro a colecoes que nao o possuem.
2. **Responder so a partir de colecao `negocio`.** Os guias de dominio distinguem documentos de negocio, historico e processamento. `processo` e fila com TTL —
   contar ali responde "quantos calculos rodaram", nao "quantos registros existem".
3. **Nunca usar `*History` para contagem.** Sao versoes anteriores; inflam o total.
4. **Na duvida entre duas colecoes, PERGUNTAR — nunca escolher e nunca somar.** O erro
   aqui nao aparece como erro: aparece como um numero errado com cara de certo. Somar
   familias diferentes e o pior caso, porque produz um total que nao existe em lugar
   nenhum do produto.

## Organizacao

| O usuario diz | Colecao | Filtro | Observacao |
|---|---|---|---|
| **empresa**, empregador, CNPJ, pessoa juridica | `Employer` | `Active: true` | **Regra fechada:** "empresa" e SEMPRE `Employer`. Nao substituir por `Company` por semelhanca de nome. |
| **grupo de empresas**, grupo economico, holding | `CompanyGroup` | `Active: true` | Escopo mais alto; quase todo cadastro carrega `CompanyGroupId`. So responde quando o usuario disser "grupo" |
| filial, estabelecimento, unidade, matriz | `Establishment` | `Active: true` | Tem endereco e aliquotas RAT/FAP |
| departamento, lotacao, setor, area | `Department` | `Active: true` | Hierarquia por `ParentId` |
| centro de custo, CC, rateio | `CostCenter` | `Active: true` | Eixo principal de rateio e de permissao de dado |
| grupo de centro de custo | `CostCenterGroup` | `Active: true` | Tem gestor e aprovadores |
| funcao, cargo, CBO | `Function` | `Active: true` | |
| nivel de carreira, senioridade | `CarrierLevel` | `Active: true` | |
| faixa salarial, tabela salarial | `SalaryRange` | `Active: true` | |
| sindicato, convencao coletiva, piso | `Syndicate` | `Active: true` | Tem piso salarial e data-base |
| categoria de trabalhador | `EmployeeCategory` | `Active: true` | Catalogo eSocial |

**Nota sobre "empresa" (decidido em 04/08/2026):** "empresa" e sempre `Employer`, sem
perguntar. "Grupo de empresas" e `CompanyGroup`. Sao termos distintos no vocabulario do
usuario e nao se confundem — nao ha ambiguidade a resolver aqui. No tenant de dev, 19
empregadores ativos contra 9 grupos ativos.

## Pessoas e contratos

| O usuario diz | Colecao | Filtro | Observacao |
|---|---|---|---|
| **funcionario, colaborador**, empregado, headcount | `Employee` | `Active: true` | **Regra fechada:** funcionario e colaborador sao SEMPRE `Employee`, sem perguntar. E o CONTRATO de trabalho, nao a pessoa |
| pessoa, CPF | `Person` | `Active: true` | Dado pessoal; `Employee` e o vinculo |
| afastamento, licenca, atestado | `EmployeeAbsence` | `Active: true` | |
| dependente | `Dependent` | `Active: true` | |
| lider, gestor, hierarquia | `Leadership` | `Active: true` | |
| requisicao, admissao, desligamento, transferencia, promocao | `Request` | `Active: true` | ⚠ Um so tipo por campo interno — confirmar como distinguir admissao de desligamento |

**"Quantos funcionarios eu tenho" — responder direto (decidido em 04/08/2026).**
Funcionario e colaborador sao `Employee` com `Active: true`. Nao perguntar.

So vale outra consulta quando o usuario pedir EXPLICITAMENTE o quadro de uma
competencia passada — ai entra `EmployeeHistory`. Pedido explicito, nao suposicao.

## Orcamento

| O usuario diz | Colecao | Filtro | Observacao |
|---|---|---|---|
| ciclo orcamentario, orcamento, exercicio | `BudgetCycle` | `Active: true` | Tem periodo, tipo e situacao |
| premissa, formula, roteiro de calculo | `BudgetPremise` | `Active: true` | |
| grupo de premissas | `BudgetPremiseGroup` | `Active: true` | |
| alocacao, valor orcado, linha do orcamento | `BudgetAllocation` | `Active: true` | **818 mil documentos** — nunca listar sem filtro; preferir `count` |
| base de referencia, retrato, ponto de partida | `ReferenceBase` | `Active: true` | |
| trava, bloqueio de headcount, massa salarial | `BudgetCycleControlsLocks` | `Active: true` | |
| conta-corrente de trava, orcado x realizado | `CheckingAccountControlsLocks` | `Active: true` | |
| ponte, waterfall, variacao de massa | `BridgeEvent` | `Active: true` | |
| etapa do ciclo | `BudgetStep` | `Active: true` | Catalogo |

## Simulacao

| O usuario diz | Colecao | Filtro | Observacao |
|---|---|---|---|
| cenario, simulacao gerencial, simulacao do gestor | `SimulationManagement` | `Active: true` | Visao do gestor sobre a base do ciclo |
| cenario de planejamento, simulacao corporativa | `SimulationPlanning` | `Active: true` | Visao corporativa |
| vaga, posicao nova, substituicao | `SimulationManagementJob` | `Active: true` | |
| alteracao de colaborador no cenario | `SimulationManagementCollaborator` | `Active: true` | Ferias, desligamento, transferencia, mudanca de cargo |
| acao salarial, reajuste, dissidio | `SimulationManagementSalaryAction` | `Active: true` | |
| hora extra | `SimulationManagementOvertime` | `Active: true` | |
| curva de ferias | `SimulationManagementVacationCurve` | `Active: true` | Ou `VacationCurvePercent` no planejamento |
| turnover, rotatividade | `SimulationManagementTurnoverCurve` | `Active: true` | Ou `TurnoverPercent` no planejamento |
| consolidacao de cenarios | `ScenariosConsolidation` | `Active: true` | |

**"Quantas simulacoes eu tenho" — PERGUNTAR qual (decidido em 04/08/2026).**
O usuario chama de simulacao coisas diferentes: simulacao de cenario, simulacao do
gestor, simulacao de planejamento. As duas familias no banco sao
`SimulationManagement` (gerencial) e `SimulationPlanning` (planejamento). No tenant
de dev sao ~594 e ~489 ativas.

E a UNICA ambiguidade que sobrou: nas demais, o dicionario resolve sem perguntar.

**Nunca somar as duas.** A soma produz um numero que nao existe em nenhuma tela do
produto — o usuario nao teria como conferir, e o total pareceria correto.

> Atencao: cerca de 40 colecoes comecam com `SimulationManagementCalculation*` ou
> `SimulationPlanningCalculation*`. Todas sao `processo`, filas de calculo com TTL.
> **Nenhuma responde pergunta de negocio.**

## Contabilizacao

| O usuario diz | Colecao | Filtro | Observacao |
|---|---|---|---|
| conta contabil, plano de contas | `LedgerAccount` | `Active: true` | |
| grupo de contas | `LedgerAccountGroup` | `Active: true` | |
| item contabil | `AccountingItem` | `Active: true` | Segundo eixo de rateio |
| classe de valor | `ValueClass` | `Active: true` | Terceiro eixo de rateio |
| pacote de contas | `Package` | `Active: true` | |
| lote contabil | `AccountingLot` | `Active: true` | Vem da folha |
| lancamento contabil | `AccountingEntry` | `Active: true` | |
| rubrica, verba, evento de folha | `PayrollRubric` | `Active: true` | Com incidencias de INSS, IR e FGTS |

## Beneficios e tabelas

| O usuario diz | Colecao | Filtro | Observacao |
|---|---|---|---|
| plano de beneficio, beneficio, convenio | `BenefitPlan` | `Active: true` | |
| funcionario com beneficio, adesao | `EmployeeBenefitPlan` | `Active: true` | Vinculo com vigencia |
| tabela de indice, tabela parametrizada | `TableIndex` | `Active: true` | |
| faixa da tabela, composicao | `TableIndexComposition` | `Active: true` | |

## Seguranca e parametros

| O usuario diz | Colecao | Filtro | Observacao |
|---|---|---|---|
| perfil de acesso, permissao de menu | `AccessProfile` | `Active: true` | |
| permissao de dado, o que o usuario ve | `PermissionDataAccess` | `Active: true` | |
| parametro global, configuracao | `GlobalParameter` | `Active: true` | |

## Termos que NAO tem colecao

Perguntas com estes termos devem ser respondidas com "nao ha esse dado", nunca com a
colecao mais parecida:

| Termo | Por que |
|---|---|
| `Company` | Colecao existe mas esta **vazia** no tenant de dev. Use `Employer`. |
| `Position`, `Registration`, `FileRead`, `AuthorizationUsePersonalDataLog` | Marcadas como **legado**: tem indice mas nao tem entidade no codigo atual |
| folha de pagamento, holerite | O produto e de ORCAMENTO; a folha vem da HR Platform e nao e persistida aqui |
