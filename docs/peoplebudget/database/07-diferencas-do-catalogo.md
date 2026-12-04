# Diferencas do catalogo de colecoes

Revisao: 18/10/2026. O guia anterior declarava 162 colecoes de tenant e 7 de controle. O criador de indices do checkout atual declara 135 de tenant e 5 de controle. Os numeros representam evidencias diferentes; nao comprovam remocao de dados ou colecoes de um cliente.

## Nomes do catalogo anterior ausentes no criador de indices atual

- `CostCenterTransfer`
- `CostCenterTransferEnsemble`
- `CostCenterTransferExecution`
- `CostCenterTransferError`
- `RequestHistory`
- `CancelAccountingLotProcessingLog`
- `BudgetCycleControlsLocksProcessing`
- `CheckingAccountControlsLocks`
- `ReferenceBaseError`
- `SimulationManagementJobIntegration`
- `FormulatorManagement`
- `SimulationManagementCalculationBridge`
- `SimulationManagementCalculationConciliation`
- `CostCenterGroupImportLineErrors`
- `SimulationPlanningNominalImport`
- `SimulationPlanningNominalValues`
- `SimulationPlanningNonNominalImport`
- `SimulationPlanningNonNominalValues`
- `DataLoadErrorCatalog`
- `DataLoadEntityTdnMap`
- `ExportQueueConsolidated`
- `ScenariosConsolidationExport`
- `ScenariosConsolidationCopy`
- `ScenariosConsolidationExportError`
- `ProcessingCenter`
- `TenantCompanyRelationship`
- `PersonCompanyRelationship`
- `PartnerAccess`
- `B2B`
- `FormulaInformation`

A ausencia nesta lista de indices nao comprova ausencia de persistencia. Repositorios genericos podem criar colecoes pelo nome da entidade sem um indice especifico. Preserve os guias de dominio como orientacao funcional e confirme o mapeamento no repositorio antes de montar consultas.

## Evidencia atual

- [Declaracoes de colecoes e indices](02-catalogo-collections.md)
- [Campos e fontes por entidade](05-campos-e-indices-auditados.md)
- [Enumeradores e status](06-enumeradores-auditados.md)

Quatro nomes presentes nos indices nao tiveram entidade homonima localizada: AuthorizationUsePersonalDataLog, FileRead, Position e Registration. Nao inferir seus campos pelo nome.
