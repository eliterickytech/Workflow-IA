# Diagramas ER

Revisao estrutural: 18/10/2026. Os diagramas sao uma visao funcional inferida, sem validacao de cardinalidade em dados de cliente. Confira nomes e campos no [catalogo auditado](05-campos-e-indices-auditados.md); entidades auxiliares podem ser subdocumentos, nao colecoes independentes.

Diagramas em Mermaid. Como o MongoDB nao tem chave estrangeira declarada, **todo
relacionamento aqui foi inferido dos campos `*Id` das entidades** - eles sao referencias
por `Guid`, resolvidas na aplicacao, nunca pelo banco.

Convencao usada nos diagramas:

- `||--o{` = um para muitos
- `}o--o{` = muitos para muitos (normalmente via colecao de ligacao)
- `..>` em fluxogramas = dependencia de processo, nao de dado

## 1. Visao geral - os cinco eixos

O modelo inteiro gira em torno de cinco eixos. Entender esta figura resolve a maioria das
duvidas de navegacao.

```mermaid
erDiagram
    CompanyGroup ||--o{ Employer : "agrupa"
    Employer ||--o{ Establishment : "possui"
    Employer ||--o{ Department : "possui"
    CompanyGroup ||--o{ CostCenter : "possui"
    CompanyGroup ||--o{ AccountingItem : "possui"
    CompanyGroup ||--o{ ValueClass : "possui"
    CompanyGroup ||--o{ LedgerAccount : "possui"

    Person ||--o{ Employee : "e contratada como"
    Employer ||--o{ Employee : "emprega"
    Establishment ||--o{ Employee : "aloca"
    Department ||--o{ Employee : "lota"
    CostCenter ||--o{ Employee : "custeia"
    Function ||--o{ Employee : "exerce"
    Syndicate ||--o{ Employee : "representa"

    CompanyGroup ||--o{ BudgetCycle : "orca"
    BudgetCycle ||--o{ BudgetAllocation : "contem"
    Employee ||--o{ BudgetAllocation : "origina"
    BudgetAllocation ||--o{ BudgetAllocationAccounting : "detalha por conta"
    LedgerAccount ||--o{ BudgetAllocationAccounting : "classifica"

    BudgetCycle ||--o{ SimulationManagement : "cenario gerencial"
    BudgetCycle ||--o{ SimulationPlanning : "cenario de planejamento"
    ReferenceBase ||--o{ SimulationPlanning : "parte de"
```

Leitura em uma frase: **grupo de empresas** define a estrutura, **pessoa + contrato**
definem quem custa, **ciclo orcamentario** define o periodo, `BudgetAllocation` e a linha
que junta tudo, e as **simulacoes** produzem versoes alternativas dessa linha.

## 2. Estrutura organizacional

```mermaid
erDiagram
    CompanyGroup ||--o{ Employer : "Employers[]"
    CompanyGroup ||--o{ Establishment : "Establishments[]"
    Employer ||--o{ Establishment : "EmployerId"
    Employer ||--o{ Department : "EmployerId"
    Establishment ||--o{ Department : "EstablishmentId"
    Department ||--o| Department : "ParentId"
    CostCenter ||--o{ Department : "CostCenterId"
    CompanyGroup ||--o{ CostCenter : "CompanyGroupId"
    CompanyGroup ||--o{ CostCenterGroup : "CompanyGroupId"
    CostCenterGroup ||--o| CostCenterGroup : "ParentGroupId"
    CostCenterGroup }o--o{ CostCenter : "CostCenterGroupCostCenter"
    Employer ||--o{ Function : "EmployerId"
    Employer ||--o{ CarrierLevel : "EmployerId"
    Employer ||--o{ SalaryRange : "EmployerId"
    Employer ||--o{ Syndicate : "EmployerId"
    Employer ||--o{ TributaryAllocation : "EmployerId"
    Establishment ||--o{ TributaryAllocation : "EstablishmentId"
```

## 3. Pessoas e contratos

```mermaid
erDiagram
    Person ||--o{ Employee : "PersonId"
    Employee ||--o{ Dependent : "EmployeeId"
    Employee ||--o{ EmployeeAbsence : "EmployeeId"
    Employee ||--o{ EmployeeCostCenterHistory : "EmployeeId"
    Employee ||--o{ EmployeeBenefitPlan : "EmployeeId"
    Employee ||--o{ Leadership : "EmployeeSubordinateId / EmployeeLeaderId"
    Employee ||--o{ Request : "EmployeeId"
    Employee ||--o{ EmployeeHistory : "ParentEntityId"
    Person ||--o{ PersonHistory : "ParentEntityId"
    Function ||--o{ Request : "FunctionId"
    CarrierLevel ||--o{ Request : "CareerLevelId"
    SalaryRange ||--o{ Request : "SalaryRangeId"
```

## 4. Contabilizacao

```mermaid
erDiagram
    AccountingLot ||--o{ AccountingEntry : "AccountingLotId"
    AccountingEntry ||--o{ AccountingEntryDetail : "AccountingEntryId"
    Employee ||--o{ AccountingEntryDetail : "EmployeeId"
    PayrollRubric ||--o{ AccountingEntryDetail : "PayrollRubricId"
    LedgerAccount ||--o{ AccountingEntry : "CreditAccountId / DebitAccountId"
    LedgerAccountGroup ||--o{ LedgerAccountGroupComposition : "LedgerAccountGroupId"
    LedgerAccount ||--o{ LedgerAccountGroupComposition : "LedgerAccountId"
    CostCenter ||--o{ LedgerAccountGroupComposition : "CostCenterId"
    AccountingItem ||--o{ LedgerAccountGroupComposition : "AccountingItemId"
    ValueClass ||--o{ LedgerAccountGroupComposition : "ValueClassId"
    AccountingLotProcessing ||--o{ AccountingLotProcessingIds : "AccountingLotId"
    Package }o--o{ LedgerAccount : "LedgerAccountIds[]"
```

## 5. Ciclo orcamentario e alocacao

```mermaid
erDiagram
    BudgetCycle ||--o{ BudgetAllocation : "BudgetCycleId"
    BudgetCycle ||--o| BudgetPremiseGroup : "BudgetPremiseGroupId"
    BudgetPremiseGroup }o--o{ BudgetPremise : "BudgetPremiseRecipes[]"
    BudgetCycle ||--o{ BudgetCycleStep : "Steps[] (embutido)"
    BudgetStep ||--o{ BudgetCycleStep : "BudgetStepId"
    BudgetCycle ||--o| ReferenceBase : "ReferenceBaseId"
    BudgetCycle ||--o{ Package : "BudgetCycleId"
    BudgetAllocation ||--o{ BudgetAllocationAccounting : "BudgetAllocationId"
    BudgetAllocation }o--|| Employee : "EmployeeId"
    BudgetAllocation }o--o| EmployeeHistory : "EmployeeHistoryId"
    BudgetAllocation }o--o| BudgetCycleImport : "BudgetCycleImportId"
    ReferenceBase ||--o{ ReferenceBaseStructureAdjustment : "ReferenceBaseId"
    ReferenceBase ||--o{ ReferenceBaseError : "ReferenceBaseId"
    BudgetCycle ||--o{ CheckingAccountControlsLocks : "BudgetCycleId"
    BudgetCycle ||--o| BudgetCycleControlsLocks : "BudgetCycleId"
    BudgetCycle ||--o{ BridgeEvent : "BudgetCycleId"
    BridgeEventTypeConfiguration ||--o{ BridgeEvent : "Type"
    BudgetCycle ||--o{ ConciliationEvent : "BudgetCycleId"
```

## 6. Simulacao gerencial

```mermaid
erDiagram
    BudgetCycle ||--o{ SimulationManagement : "BudgetCycleId"
    CompanyGroup ||--o{ SimulationManagement : "CompanyGroupId"
    PermissionDataAccess ||--o{ SimulationManagement : "PermissionDataAccessId"
    SimulationPlanning ||--o{ SimulationManagement : "SimulationPlaninngId"
    SimulationManagement ||--o{ SimulationManagementMonth : "SimulationManagementId"
    SimulationManagement ||--o{ SimulationManagementCollaborator : "SimulationManagementId"
    SimulationManagement ||--o{ SimulationManagementJob : "SimulationManagementId"
    SimulationManagement ||--o{ SimulationManagementSalaryAction : "SimulationManagementId"
    SimulationManagement ||--o{ SimulationManagementOvertime : "SimulationManagementId"
    SimulationManagement ||--o{ SimulationManagementVacationCurve : "SimulationManagementId"
    SimulationManagement ||--o{ SimulationManagementTurnoverCurve : "SimulationManagementId"
    SimulationManagement ||--o{ SimulationManagementAlert : "SimulationManagementId"
    SimulationManagement ||--o{ SimulationManagementError : "SimulationManagementId"
    Employee ||--o{ SimulationManagementCollaborator : "EmployeeId"
```

## 7. Simulacao de planejamento

```mermaid
erDiagram
    BudgetCycle ||--o{ SimulationPlanning : "BudgetCycleId"
    CompanyGroup ||--o{ SimulationPlanning : "CompanyGroupId"
    BudgetPremiseGroup ||--o{ SimulationPlanning : "PremisseGroupId"
    ReferenceBase ||--o{ SimulationPlanning : "ReferenceBaseId"
    SimulationPlanning ||--o{ TurnoverPercent : "SimulationPlanningId"
    SimulationPlanning ||--o{ VacationCurvePercent : "SimulationPlanningId"
    SimulationPlanning ||--o{ SimulationPlanningAlert : "SimulationPlanningId"
    SimulationPlanning ||--o{ SimulationPlanningError : "SimulationPlanningId"
    SimulationPlanning ||--o{ SimulationPlanningNominalValues : "SimulationId"
    SimulationPlanning ||--o{ SimulationPlanningNonNominalValues : "SimulationId"
    SimulationPlanningNominalImport ||--o{ SimulationPlanningNominalValues : "SimulationPlanningNominalImportId"
    SimulationPlanningNonNominalImport ||--o{ SimulationPlanningNonNominalValues : "SimulationPlanningNonNominalImportId"
```

## 8. Beneficios e tabelas de indice

```mermaid
erDiagram
    BenefitPlan ||--o{ EmployeeBenefitPlan : "BenefitPlanId"
    Employee ||--o{ EmployeeBenefitPlan : "EmployeeId"
    Dependent ||--o{ EmployeeBenefitPlan : "DependentId"
    PurposeTable ||--o{ EmployeeBenefitPlan : "PurposeTableId"
    PurposeTable ||--o{ TableIndex : "PurposeTableId"
    TableIndex ||--o{ TableIndexComposition : "TableIndexId"
    CompanyGroup ||--o{ TableIndex : "CompanyGroupId"
    EmployeeBenefitPlanImport ||--o{ EmployeeBenefitPlan : "EmployeeBenefitPlanImportId"
```

## 9. Permissao de acesso

```mermaid
erDiagram
    Person ||--o| PortalUser : "PortalUser (embutido)"
    PortalUser }o--o{ AccessProfile : "ProfileAccessId[]"
    PortalUser }o--o{ PermissionDataAccess : "PermissionDataAccess[]"
    PermissionDataAccess ||--o{ SimulationManagement : "PermissionDataAccessId"
    PermissionDataAccess ||--o{ ExportQueue : "PermissionDataAccessId"
```

`AccessProfile` responde "quais telas", `PermissionDataAccess` responde "quais dados". Sao
independentes e um usuario pode ter varios de cada.

## 10. Fluxo de calculo (processo, nao dado)

```mermaid
flowchart LR
    A[BudgetCycle] --> B[ReferenceBase]
    B --> C[BudgetAllocation]
    C --> D{Simulacao}
    D -->|gerencial| E[SimulationManagement]
    D -->|planejamento| F[SimulationPlanning]
    E --> G[SimulationManagementCalculation*]
    F --> H[SimulationPlanningCalculation*]
    G --> I[FormulatorCalculationExecute]
    H --> I
    I --> J[BudgetAllocationAccounting]
    J --> K[ScenariosConsolidation]
    K --> L[ExportQueue / integracao externa]
```

As colecoes `*Calculation*` e `FormulatorCalculationExecute` sao **filas com TTL**: elas
mostram o que esta rodando agora, nao o que rodou no mes passado. O resultado duravel do
calculo esta em `BudgetAllocation` / `BudgetAllocationAccounting`.
