# Entrega parcial - base de handoff humano

Destino solicitado: `develop`. Publicacao prevista como PR em rascunho.

O PR anterior 894284 ja foi incorporado em `develop`. Esta entrega parte dessa
referencia e contem somente as alteracoes posteriores e suas evidencias.

## Comportamento implementado no codigo

- Politica opt-in `HumanHandoffsRequired`, ainda desativada nos workflows existentes.
- Checkpoint persistido depois da chamada do agente, com saida, parecer tecnico,
  destino de continuacao e etapa de ajuste.
- Aprovacao com identidade humana: continuar agenda a proxima etapa, ajustar
  retorna ao implementador e rejeitar mantem a decisao de encerramento humano.
- Registro de pendencias tecnicas sem converter reprovacao em aprovacao.
- Encerramento condicionado a aprovacao humana de cada tentativa atual.
- Mapeamento MongoDB e DTOs para checkpoint, aprovacoes e pendencias.
- Recusa das tools de tracking que tentem aprovar ou encerrar execucao com essa politica.
- Projecoes locais dos templates alinhadas ao conteudo ja existente nos seeds e migrations.

## Pendencias antes de disponibilizar a funcionalidade

- [ ] Finalizar a integracao do frontend e apresentar parecer e decisao humana separadamente.
- [ ] Revisar os conflitos das instrucoes e skills de entrega para a nova politica.
- [ ] Implementar a regra de PR em rascunho quando houver reprovacao ou testes pendentes.
- [ ] Adicionar migration de ativacao e distribuicao da nova politica para os workflows.
- [ ] Validar isolamento de handoffs em grafos com ramificacoes paralelas.
- [ ] Validar o fluxo completo pelo Portal, incluindo retomadas, ajuste e rejeicao.

Nenhuma migration nova foi aplicada nesta entrega. A base foi preparada para revisao;
isso nao significa que a nova politica esteja ativa ou pronta para teste no Portal.

## Validacao

Os resultados dos testes desta entrega estao registrados na descricao preparada para o PR.
Os testes de aprovacao cobrem avanco sem repetir o agente, encerramento apos a ultima
aprovacao, rejeicao tecnica sem encerramento automatico e serializacao do checkpoint.

Resultado desta revisao: 1.001 testes do dominio, 1.407 da aplicacao, 615 do Agent
Framework e 1.665 da infraestrutura aprovados. Total: 4.688, sem falhas ou ignorados.
Os projetos envolvidos foram compilados pelos comandos `dotnet test --no-restore`.
Nenhuma validacao de interface ou execucao real de atividade foi realizada.

## Escopo de arquivos

- `docs/documentacao-tecnica/pr-handoff-humano.md`
- `.ai/_shared/templates/agents/guardrails/_shared.guardrails.md`
- `.ai/_shared/templates/agents/prompt/_skeleton.instructions.md`
- `.ai/_shared/templates/agents/result/code-reviewer.review-report.md`
- `.ai/_shared/templates/agents/result/devops-engineer.operations-report.md`
- `.ai/_shared/templates/agents/result/expert-developer.implementation-report.md`
- `.ai/_shared/templates/agents/result/frontend-specialist.implementation-report.md`
- `.ai/_shared/templates/agents/result/product-owner-final.executive-report.md`
- `.ai/_shared/templates/agents/result/product-owner-final.final-checklist.md`
- `.ai/_shared/templates/agents/result/product-owner.acceptance-criteria.md`
- `.ai/_shared/templates/agents/result/product-owner.business-context.md`
- `.ai/_shared/templates/agents/result/requirements-analyst.bdd-requirements.md`
- `.ai/_shared/templates/agents/result/roundtable-facilitator.roundtable-minutes.md`
- `.ai/_shared/templates/agents/result/systems-architect.adr.md`
- `.ai/_shared/templates/agents/result/test-automation.automation-report.md`
- `.ai/_shared/templates/agents/result/testing-specialist.qa-report.md`
- `.ai/_shared/templates/agents/result/testing-validator.validation-report.md`
- `.ai/_shared/templates/agents/runtime/cli-contract-repair.md`
- `.ai/_shared/templates/agents/runtime/cli-step-preamble.md`
- `.ai/_shared/templates/hooks/branch_name_guard/role-block.md`
- `.ai/_shared/templates/hooks/delivery_coverage_gate/line-no-pr.md`
- `.ai/_shared/templates/hooks/delivery_coverage_gate/line-not-pushed.md`
- `.ai/_shared/templates/hooks/delivery_coverage_gate/line-uncommitted.md`
- `.ai/_shared/templates/hooks/delivery_coverage_gate/line-wrong-target.md`
- `docs/documentacao-tecnica/entrega-handoff-humano.md`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Executors/WorkflowExecutorBase.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Maf/MafStepExecutor.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Maf/MafWorkflowDefinitionBuilder.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Maf/MafWorkflowExecutor.cs`
- `src/backend/PeopleBudget.Orchestrator.AgentFramework/Runtime/Workflow/Services/WorkflowExecutionLifecycleService.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Commands/Executions/ApproveExecutionStepCommandHandler.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Commands/Executions/Gates/DecideExecutionGateCommandHandler.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/DTOs/ExecutionDtos.cs`
- `src/backend/PeopleBudget.Orchestrator.Application/Mappings/ExecutionMappings.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/Workflow.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/WorkflowExecution.Delivery.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/WorkflowExecution.Gates.cs`
- `src/backend/PeopleBudget.Orchestrator.Domain/Aggregates/Workflow/WorkflowExecution.HumanHandoffs.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Mcp/Native/WorkflowTrackingMcpToolSet.cs`
- `src/backend/PeopleBudget.Orchestrator.Infrastructure/Persistence/MongoClassMapRegistration.cs`
- `tests/PeopleBudget.Orchestrator.AgentFramework.UnitTests/Runtime/Workflow/Maf/MafWorkflowExecutorTests.cs`
- `tests/PeopleBudget.Orchestrator.Domain.UnitTests/Aggregates/Workflow/HumanHandoffTests.cs`
- `tests/PeopleBudget.Orchestrator.Infrastructure.UnitTests/Persistence/HumanHandoffPersistenceTests.cs`
