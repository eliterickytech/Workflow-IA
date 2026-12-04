using PeopleBudget.Orchestrator.Application.Interfaces.Approval;
using PeopleBudget.Orchestrator.Application.Models.Approval;
namespace PeopleBudget.Orchestrator.AgentFramework.Approval;

/// <summary>
/// Policy default: escala TODA solicitacao ao gate humano (<see cref="EApprovalPolicyOutcome.Ask"/>).
/// As allow/deny lists centralizadas (espelho das listas por CLI) entram numa evolucao posterior; ate
/// la o comportamento e o mais conservador — nada e liberado sem decisao humana ou timeout (fail-closed).
/// </summary>
public sealed class DefaultApprovalPolicy : IApprovalPolicy
{
  /// <inheritdoc />
  public EApprovalPolicyOutcome Evaluate(ApprovalRequest request) => EApprovalPolicyOutcome.Ask;
}
