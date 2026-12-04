using FluentValidation;
using PeopleBudget.Orchestrator.Application.Commands.Workflows;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Application.Validators.Workflows;

public class SaveWorkflowGraphCommandValidator : AbstractValidator<SaveWorkflowGraphCommand>
{
  public SaveWorkflowGraphCommandValidator()
  {
    RuleFor(x => x.Id).NotEmpty().Must(BeGuid).WithMessage("Id de workflow invalido.");

    RuleFor(x => x.Request.Steps)
      .NotNull().Must(s => s is { Count: > 0 }).WithMessage("O grafo precisa de ao menos um step.");

    RuleForEach(x => x.Request.Steps).ChildRules(step =>
    {
      step.RuleFor(s => s.Id).NotEmpty().Must(BeGuid).WithMessage("Id de step invalido (esperado CSUUID).");
      step.RuleFor(s => s.AgentId)
        .NotEmpty().Must(BeGuid)
        .When(s => !string.Equals(s.StepType, nameof(EStepType.Join), StringComparison.OrdinalIgnoreCase))
        .WithMessage("AgentId invalido.");
      step.RuleFor(s => s.Order).GreaterThanOrEqualTo(0);
      step.RuleFor(s => s.TimeoutMinutes).GreaterThan(0).WithMessage("Timeout deve ser maior que zero.");
      step.RuleFor(s => s.MaxRetries).GreaterThanOrEqualTo(0);
      step.RuleFor(s => s.StepType)
        .Must(t => string.IsNullOrWhiteSpace(t) || Enum.TryParse<EStepType>(t, true, out _))
        .WithMessage("StepType invalido (Normal | GroupChat | ConditionalRoute | Join).");
      step.RuleFor(s => s.JoinPolicy)
        .Must(p => string.IsNullOrWhiteSpace(p) || Enum.TryParse<EJoinPolicy>(p, true, out _))
        .WithMessage("JoinPolicy invalida (AllOf | AnyOf).");
      step.RuleFor(s => s.ConditionalField)
        .NotEmpty()
        .When(s => string.Equals(s.StepType, nameof(EStepType.ConditionalRoute), StringComparison.OrdinalIgnoreCase))
        .WithMessage("Step de condicao exige um campo de roteamento (conditionalField).");
      step.RuleFor(s => s.Routes)
        .Must(HaveAtMostOneDefault).WithMessage("Step tem mais de uma rota default.")
        .Must(HaveValidOperators).WithMessage("Operador de rota invalido (Equals | NotEquals | Contains | NotContains | Exists | NotExists).")
        .Must(HaveTargets).WithMessage("Rota sem step alvo valido (esperado CSUUID).")
        .Must(HaveFieldOrVerdictOnConditionalRoutes).WithMessage("Rota nao-default exige um campo ou um veredito.")
        .Must(HaveValueWhenOperatorCompares).WithMessage("Rota com operador comparativo exige um valor.")
        .Must(HaveValidVerdicts).WithMessage("Veredito de rota invalido (ENTREGUE | AJUSTAR | BLOQUEADO).")
        .Must(HaveNonNegativeMaxIterations).WithMessage("MaxIterations de rota nao pode ser negativo.")
        .When(s => s.Routes is { Count: > 0 });
    });

    RuleFor(x => x.Request.Steps)
      .Must(HaveUniqueIds).WithMessage("Ha steps com o mesmo id no grafo.")
      .Must(HaveUniqueOrders).WithMessage("Ha steps com a mesma ordem no grafo.")
      .Must(HaveValidEdges).WithMessage("Ha aresta apontando para um step inexistente no grafo.")
      .Must(HaveValidRouteTargets).WithMessage("Ha rota apontando para um step inexistente no grafo.")
      .Must(JoinsHaveTwoInboundEdges).WithMessage("Step de Join precisa de ao menos duas arestas de entrada.")
      .When(x => x.Request.Steps is { Count: > 0 });
  }

  private static bool BeGuid(string? v) => Guid.TryParse(v, out _);

  private static bool HaveUniqueIds(List<GraphStepRequest> steps)
    => steps.Select(s => s.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == steps.Count;

  private static bool HaveUniqueOrders(List<GraphStepRequest> steps)
    => steps.Select(s => s.Order).Distinct().Count() == steps.Count;

  private static bool HaveValidEdges(List<GraphStepRequest> steps)
  {
    var ids = steps.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
    return steps.All(s =>
      (string.IsNullOrWhiteSpace(s.NextStepIdOnSuccess) || ids.Contains(s.NextStepIdOnSuccess!)) &&
      (string.IsNullOrWhiteSpace(s.NextStepIdOnFailure) || ids.Contains(s.NextStepIdOnFailure!)));
  }

  private static bool HaveValidRouteTargets(List<GraphStepRequest> steps)
  {
    var ids = steps.Select(s => s.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
    return steps.All(s => s.Routes is null
      || s.Routes.All(route => !string.IsNullOrWhiteSpace(route.TargetStepId) && ids.Contains(route.TargetStepId)));
  }

  /// <summary>Conta arestas de entrada (sucesso + falha + alvos de rota) de
  /// todos os steps e exige que cada Join tenha ao menos duas.</summary>
  private static bool JoinsHaveTwoInboundEdges(List<GraphStepRequest> steps)
  {
    var inbound = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    void Bump(string? target)
    {
      if (string.IsNullOrWhiteSpace(target))
        return;
      inbound[target] = inbound.GetValueOrDefault(target) + 1;
    }

    foreach (var step in steps)
    {
      Bump(step.NextStepIdOnSuccess);
      Bump(step.NextStepIdOnFailure);
      if (step.Routes is null)
        continue;
      foreach (var route in step.Routes)
        Bump(route.TargetStepId);
    }

    return steps
      .Where(s => string.Equals(s.StepType, nameof(EStepType.Join), StringComparison.OrdinalIgnoreCase))
      .All(s => inbound.GetValueOrDefault(s.Id) >= 2);
  }

  private static bool HaveAtMostOneDefault(List<WorkflowStepRouteDto>? routes)
    => routes is null || routes.Count(route => route.IsDefault) <= 1;

  private static bool HaveValidOperators(List<WorkflowStepRouteDto>? routes)
    => routes is null || routes.All(route =>
      route.IsDefault || Enum.TryParse<EWorkflowRouteOperator>(route.Operator, true, out _));

  private static bool HaveTargets(List<WorkflowStepRouteDto>? routes)
    => routes is null || routes.All(route => BeGuid(route.TargetStepId));

  private static bool IsVerdictRoute(WorkflowStepRouteDto route) => !string.IsNullOrWhiteSpace(route.Verdict);

  private static bool HaveFieldOrVerdictOnConditionalRoutes(List<WorkflowStepRouteDto>? routes)
    => routes is null || routes.All(route =>
      route.IsDefault || IsVerdictRoute(route) || !string.IsNullOrWhiteSpace(route.Field));

  /// <summary>Exists e NotExists nao comparam valor; rota de veredito nao usa
  /// valor; os demais operadores exigem.</summary>
  private static bool HaveValueWhenOperatorCompares(List<WorkflowStepRouteDto>? routes)
    => routes is null || routes.All(route =>
    {
      if (route.IsDefault || IsVerdictRoute(route) || !Enum.TryParse<EWorkflowRouteOperator>(route.Operator, true, out var op))
        return true;

      var comparesValue = op is not (EWorkflowRouteOperator.Exists or EWorkflowRouteOperator.NotExists);
      return !comparesValue || !string.IsNullOrWhiteSpace(route.Value);
    });

  /// <summary>Aceita o vocabulario de fronteira (ENTREGUE/AJUSTAR/BLOQUEADO) e o
  /// nome do enum; ambos passam pelo StepVerdictReader.</summary>
  private static bool HaveValidVerdicts(List<WorkflowStepRouteDto>? routes)
    => routes is null || routes.All(route =>
      !IsVerdictRoute(route) || StepVerdictReader.Parse(route.Verdict) != EStepVerdict.None);

  private static bool HaveNonNegativeMaxIterations(List<WorkflowStepRouteDto>? routes)
    => routes is null || routes.All(route => route.MaxIterations >= 0);
}
