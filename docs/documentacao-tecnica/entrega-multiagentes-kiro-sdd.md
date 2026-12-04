# Entrega consolidada do multiagentes: Kiro, sincronizacao e SDD

## Escopo autorizado

Entrega solicitada pelo operador em 09/11/2026: commit, push e PR de todas as alteracoes deste repositorio. Branch ricardo-perdigao-kiro, criada por solicitacao do operador; destino develop, confirmado pela base Git e pelo historico de PRs do repositorio. Sem ISSUE propria: SEM-ISSUE. Os repositorios do produto fora deste checkout nao integram a entrega.

## Mudancas

- Integra Kiro CLI ao catalogo, configuracao pessoal, execucao local e execucao via Worker. Modela capacidades e prontidao por canal, eventos, consumo, sessoes duraveis e recuperacao com identidade do executor. Gera MCP, recursos e hooks a partir das fontes do projeto.
- Retira memorias da sincronizacao; mantem licoes aprendidas e recorta a sincronizacao pelo projeto autorizado. Apenas administrador global seleciona outro projeto permitido.
- Separa planos, CAs, tarefas, evidencias e aprovacoes de backend e frontend. Mantem o escopo aprovado por etapa e o repositorio resolvido pelo runtime; protege retomadas e gravacoes concorrentes contra perda de decisoes ou execucoes duplicadas.
- Atualiza SDD para iniciar no RequirementsAnalyst, reutilizar a certeza persistida do Refinamento a partir de 80%, abrir backend/frontend em paralelo por escopo, convergir antes da revisao e exigir handoffs humanos. Retira arquiteto e mesa redonda deste fluxo.
- Atualiza interfaces e testes do Portal para configuracao do Kiro, progresso, sincronizacao e checklists por agente. Documenta implementacao, ativacao e limites de validacao.

## Migrations

Aplicar pelo runner padrao, em ordem: M100 (1.99.0), M101 (1.100.0), M102 (1.101.0), M103 (1.102.0). Os seeds e as migrations sao as fontes versionadas; as projecoes geradas nao integram este commit.

No ambiente local, 1.99.0 ja estava aplicada; 1.100.0, 1.101.0 e 1.102.0 foram aplicadas com backup verificado em 08/11/2026. API, RAG, Portal e Worker foram reiniciados. A M103 recusa renumerar um SDD com execucao ativa; o encerramento depende de decisao humana. Preservar historico e aprovacoes.

## Validacao desta entrega

- [x] Suite completa backend: 6.175 testes aprovados, sem falhas ou ignorados.
- [x] Frontend: 227 testes aprovados em 46 arquivos.
- [x] Build do Portal aprovado; projetos backend compilados pela execucao dos testes.
- [x] Diff conferido e sem erros de whitespace.
- [x] Verificacao dos arquivos da entrega sem chave Kiro real, token GitHub ou chave privada.
- [x] Manifesto de arquivos abaixo corresponde ao escopo autorizado.
- [ ] Piloto SDD real com backend/frontend e conferencia visual do Portal.
- [ ] Teste integrado de nova sessao do Kiro IDE/CLI com os recursos sincronizados.
- [ ] Provisionamento e teste de maquina remota, ainda nao definida pelo operador.

A API direta do Kiro depende de endpoint e documentacao que o operador ainda esta levantando; nao e apresentada como integracao concluida. Os testes isolados nao substituem os pilotos acima. O PR sera aberto em rascunho para revisao humana.

Evidencias locais: logs/checkin-20261109-backend-tests.log, logs/checkin-20261109-frontend-tests.log e logs/checkin-20261109-frontend-build.log. Credenciais, backups, logs e binarios gerados permanecem fora do Git.

## Arquivos incluidos

- `.gitignore`
- `docs/documentacao-tecnica/entrega-multiagentes-kiro-sdd.md`
- `docs/documentacao-tecnica/guia-skills-agentes-tools.md`
- `docs/documentacao-tecnica/plano-criterios-por-agente.md`
- `docs/documentacao-tecnica/plano-integracao-kiro.md`
- `docs/documentacao-tecnica/sincronizacao-projeto-licoes.md`
- `docs/documentacao-tecnica/workflow-sdd-requisitos-paralelos.md`
- `src/backend/PeopleBudget.Orchestrator.API/Controllers/Sync/CatalogSyncController.Activity.cs`
- `src/backend/PeopleBudget.Orchestrator.API/Controllers/Sync/CatalogSyncController.DbToFile.cs`
- `src/backend/PeopleBudget.Orchestrator.API/Controllers/Sync/CatalogSyncController.FileToDb.cs`
- `src/backend/PeopleBudget.Orchestrator.API/Controllers/Sync/CatalogSyncController.Projection.cs`
- `src/backend/PeopleBudget.Orchestrator.API/Controllers/Sync/CatalogSyncController.cs`
- `src/backend/PeopleBudget.Orchestrator.API/Controllers/Sync/EnvironmentSyncController.cs`
- `src/backend/PeopleBudget.Orchestrator.API/Realtime/CliHub.cs`
- `src/backend/PeopleBudget.Orchestrator.API/Realtime/EnvironmentSyncHub.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Providers/Cli/CliChatClient.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Execution/MicrosoftAgentFrameworkExecutionBackend.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Execution/Policies/AgentExecutionBackendNameResolver.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Execution/Routing/ChatClientRouter.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Maf/MafStepExecutor.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Maf/MafWorkflowDefinitionBuilder.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Maf/MafWorkflowExecutor.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Services/WorkflowStepRuntimeService.AcceptanceCriteria.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Services/WorkflowStepRuntimeService.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Commands/Activities/ExecuteActivityCommandHandler.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Commands/Executions/ApproveExecutionStepCommandHandler.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Commands/Executions/Gates/DecideExecutionGateCommandHandler.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/DTOs/ActivityDtos.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/DTOs/ExecutionChecklistDtos.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/DTOs/LlmProviderDtos.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Interfaces/Cli/ICliConversationStore.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Interfaces/Cli/ICliDurableSessionStore.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Interfaces/Execution/IAgentWorkspaceEnvelope.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Interfaces/Execution/IExecutionChecklistService.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Cli/CliAgentResources.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Cli/CliAutoApprovalArgs.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Cli/CliDurableSession.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Cli/CliExecutionTargetScope.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Cli/CliExecutionTransfer.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Cli/CliProviderLaunchScope.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Cli/CliUsage.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Models/Execution/ExecutionProgressSnapshot.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Services/AcceptanceScopeDecision.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Services/ExecutionChecklistService.AgentPlans.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Services/ExecutionChecklistService.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Services/ExecutionProgressScope.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Services/LlmProviderReadinessService.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Services/SddRefinementContext.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Services/SynchronizationProjectScope.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/ExecutionChecklist.AcceptanceScope.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/ExecutionChecklist.AgentPlans.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/ExecutionChecklist.Stages.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/ExecutionChecklist.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/ExecutionGate.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/WorkflowExecution.Gates.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/WorkflowExecution.HumanHandoffs.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/WorkflowExecution.Lifecycle.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/WorkflowExecution.Records.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/WorkflowExecution.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/WorkflowHandoffPolicy.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Catalogs/CliToolCatalog.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Exceptions/DuplicateExecutionException.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Interfaces/Repositories/ISpecRefinementRepository.cs`
- `src/backend/PeopleBudget.Orchestrator.Hooks/Application/Hooks/DeliveryCoverageGateHook.cs`
- `src/backend/PeopleBudget.Orchestrator.Hooks/Application/Hooks/SessionContextHook.cs`
- `src/backend/PeopleBudget.Orchestrator.Hooks/Infrastructure/Harness/HarnessCommand.cs`
- `src/backend/PeopleBudget.Orchestrator.Hooks/Infrastructure/Harness/KiroHookEventCommand.cs`
- `src/backend/PeopleBudget.Orchestrator.Hooks/Infrastructure/Harness/KiroSessionStartCommand.cs`
- `src/backend/PeopleBudget.Orchestrator.Hooks/Infrastructure/Protocol/HookProtocol.cs`
- `src/backend/PeopleBudget.Orchestrator.Hooks/Program.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/CatalogSync/ActivityFamilies.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/CatalogSync/CatalogFamilyDefaults.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/CatalogSync/CatalogFilesSyncFamily.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/CatalogSync/HarnessMcpConfigRenderer.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/CatalogSync/KiroHookConfigRenderer.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/CatalogSync/LessonsLearnedCatalogSyncFamily.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/CatalogSync/McpConfigCatalogSyncFamily.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliApprovalLaunch.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliConversationStore.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliJsonRunOutput.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliMcpGatewayLaunch.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliModelProbe.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliProgressObserver.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliReadinessProbe.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliSessionManager.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliSmokeTester.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/CliTurnCounter.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/KiroLaunchProfile.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/KiroResourceBundle.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/KiroRunOutput.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/KiroSessionJournal.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Cli/UserToolPaths.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/DependencyInjection.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/EnvironmentSync/SyncProcessRunners.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/ChecklistMcpToolSet.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Persistence/MongoClassMapRegistration.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Persistence/Repositories/MongoCliDurableSessionStore.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Persistence/Repositories/MongoExecutionProgressStore.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Persistence/Repositories/MongoSpecRefinementRepository.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Persistence/Repositories/MongoWorkflowExecutionRepository.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Persistence/Repositories/ScopedCliDurableSessionStore.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Workspace/AgentWorkspaceEnvelope.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Workspace/ExecutionChecklistPlanWriter.cs`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Program.cs`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Scripts/M100_KiroCliProvider.cs`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Scripts/M101_SyncLessonsWithoutMemories.cs`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Scripts/M102_AgentDevelopmentPlans.cs`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Scripts/M103_SddRequirementsFirst.cs`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/agents.json`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/llm_providers.json`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/prerequisites.json`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/runtime-templates/agent-development-plans.md`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/runtime-templates/sdd-requirements-routing.md`
- `src/backend/PeopleBudget.Orchestrator.Migrations/Seed/workflows.json`
- `src/backend/PeopleBudget.Orchestrator.Shared/Integrations/IntegrationEnvironment.cs`
- `src/backend/PeopleBudget.Orchestrator.Worker/ExecutionWorker.cs`
- `src/frontend/src/components/settings/LlmConfigSlider.tsx`
- `src/frontend/src/components/settings/LlmProvidersModule.test.tsx`
- `src/frontend/src/components/settings/LlmProvidersModule.tsx`
- `src/frontend/src/hooks/useActivities.ts`
- `src/frontend/src/hooks/useCatalogSync.ts`
- `src/frontend/src/hooks/useEnvironmentSync.test.ts`
- `src/frontend/src/hooks/useEnvironmentSync.ts`
- `src/frontend/src/hooks/useExecutionProgress.test.ts`
- `src/frontend/src/hooks/useExecutionProgress.ts`
- `src/frontend/src/hooks/useLlmProviders.ts`
- `src/frontend/src/hooks/useProjects.ts`
- `src/frontend/src/lib/executionLaunch.test.ts`
- `src/frontend/src/lib/executionLaunch.ts`
- `src/frontend/src/pages/Activities/AcceptancePlanGate.test.tsx`
- `src/frontend/src/pages/Activities/AcceptancePlanGate.tsx`
- `src/frontend/src/pages/Activities/GateTimelinePanel.tsx`
- `src/frontend/src/pages/Activities/LaunchCliModal.test.tsx`
- `src/frontend/src/pages/Activities/LaunchCliModal.tsx`
- `src/frontend/src/pages/Configuracao/PersonalSettingsHubPage.tsx`
- `src/frontend/src/pages/Executions/ExecutionProgressPanel.test.tsx`
- `src/frontend/src/pages/Executions/ExecutionProgressPanel.tsx`
- `src/frontend/src/pages/Executions/StageChecklistPanel.test.tsx`
- `src/frontend/src/pages/Executions/StageChecklistPanel.tsx`
- `src/frontend/src/pages/Executions/StepRunTimeline.tsx`
- `src/frontend/src/pages/Sync/CatalogSyncSection.tsx`
- `src/frontend/src/pages/Sync/SyncEnvironmentPage.test.tsx`
- `src/frontend/src/pages/Sync/SyncEnvironmentPage.tsx`
- `src/frontend/src/pages/Sync/syncLabels.ts`
- `src/frontend/src/styles/llm-module.css`
- `src/frontend/src/types/api.ts`
- `tests/PeopleBudget.Orchestrator.AgentFramework.UnitTests/Providers/Cli/CliChatClientTests.cs`
- `tests/PeopleBudget.Orchestrator.AgentFramework.UnitTests/Runtime/Execution/Routing/ChatClientRouterTests.cs`
- `tests/PeopleBudget.Orchestrator.AgentFramework.UnitTests/Runtime/Workflow/Maf/MafFanOutConcurrencyTests.cs`
- `tests/PeopleBudget.Orchestrator.AgentFramework.UnitTests/Runtime/Workflow/Services/WorkflowStepRuntimeServiceSddTests.cs`
- `tests/PeopleBudget.Orchestrator.Application.UnitTests/Activities/ActivityHandlersTests.cs`
- `tests/PeopleBudget.Orchestrator.Application.UnitTests/Cli/CliToolCatalogTests.cs`
- `tests/PeopleBudget.Orchestrator.Application.UnitTests/Executions/ExecutionChecklistServiceTests.cs`
- `tests/PeopleBudget.Orchestrator.Application.UnitTests/Executions/ParallelHandoffApprovalTests.cs`
- `tests/PeopleBudget.Orchestrator.Application.UnitTests/LlmProviders/LlmProviderModelPreflightTests.cs`
- `tests/PeopleBudget.Orchestrator.Application.UnitTests/Scoping/SynchronizationProjectScopeTests.cs`
- `tests/PeopleBudget.Orchestrator.Application.UnitTests/SpecAssistant/SddRefinementContextTests.cs`
- `tests/PeopleBudget.Orchestrator.Domain.UnitTests/Aggregates/Workflow/HumanHandoffTests.cs`
- `tests/PeopleBudget.Orchestrator.Domain.UnitTests/Executions/AgentDevelopmentPlanTests.cs`
- `tests/PeopleBudget.Orchestrator.Hooks.UnitTests/Coverage/DeliveryCoverageGateTests.cs`
- `tests/PeopleBudget.Orchestrator.Hooks.UnitTests/Harness/HarnessCommandTests.cs`
- `tests/PeopleBudget.Orchestrator.Hooks.UnitTests/Harness/KiroHookEventTests.cs`
- `tests/PeopleBudget.Orchestrator.Hooks.UnitTests/Harness/KiroSessionStartTests.cs`
- `tests/PeopleBudget.Orchestrator.Hooks.UnitTests/KiroHookPayloadTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/CatalogSync/ActivityProjectionIntegrationTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/CatalogSync/KiroSessionHookSyncTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/CatalogSync/LessonsLearnedCatalogSyncFamilyTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/CatalogSync/SyncLessonsMigrationTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/CliExecutableResolverTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/ExecutionProgressTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/KiroCatalogMigrationTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/KiroCompatibilityTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/KiroResourceBundleTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Cli/KiroSessionJournalTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Mcp/AcceptanceScopeApprovalIntegrationTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Persistence/AgentPlanPersistenceTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Persistence/Repositories/CliDurableSessionStoreTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Persistence/Repositories/ExecutionProgressStoreTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Persistence/SddWorkflowMigrationTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Workspace/AgentPlanProjectionTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Workspace/AgentWorkspaceEnvelopeTests.cs`
- `tests/PeopleBudget.Orchestrator.IntegrationTests/Controllers/SyncProjectSelectionTests.cs`
