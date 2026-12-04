using PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Parsing;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow.Models;

/// <summary>
/// Resultado de um step. <see cref="Fields"/> carrega os campos estruturados
/// extraidos da saida e as violacoes de contrato encontradas; agente sem
/// contrato declarado recebe <see cref="StepFieldsParseResult.Empty"/>, que nao
/// tem violacao e nao altera o fluxo.
/// </summary>
/// <param name="Turns">Voltas do loop agentico, quando a rota as reporta (RIC-232). Nulo
/// significa "nao medido" — e nao "nao deu volta nenhuma", que seria impossivel para um step
/// que produziu saida.</param>
/// <param name="ApiDurationMs">Parte do tempo do step gasta falando com o modelo, separada do
/// tempo de ferramenta local.</param>
/// <param name="CostReported">Verdadeiro quando a ferramenta informou o custo em dolar. Falso
/// significa custo desconhecido, gravado como zero (RIC-271).</param>
/// <param name="Usage">Fonte, quebra e marca de estimativa do consumo da etapa. Nulo em quem
/// ainda nao informa; o registro fica sem detalhe.</param>
public sealed record WorkflowStepExecutionResult(
  string Output,
  int TokensUsed,
  decimal CostUsd,
  StepFieldsParseResult? Fields = null,
  int? Turns = null,
  long? ApiDurationMs = null,
  bool CostReported = false,
  StepRunUsageDetail? Usage = null,
  ExecutionWorkspaceInfo? Workspace = null,
  bool RepositoryEditedDirectly = false,
  Application.DTOs.AcceptanceScopeDto? AcceptanceScopeApproval = null);
