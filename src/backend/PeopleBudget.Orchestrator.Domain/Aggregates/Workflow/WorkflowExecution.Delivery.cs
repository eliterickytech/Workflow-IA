using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

public partial class WorkflowExecution
{
  /// <summary>Confere o ultimo resultado de cada etapa; uma tentativa posterior pode resolver a pendencia.</summary>
  public void EnsureDeliveryAccepted()
  {
    if (HumanHandoffsRequired) return;
    var latest = Steps.Where(s => s.RanAgent).GroupBy(s => s.StepOrder).Select(g => g.Last()).ToList();
    var negative = latest.FirstOrDefault(s => EffectiveVerdict(s) is EStepVerdict.Blocked or EStepVerdict.Adjust);
    if (negative is not null)
    {
      FinalVerdict = StepVerdictReader.ExternalName(EffectiveVerdict(negative));
      throw new DomainException($"Entrega nao aceita: etapa {negative.StepOrder} ({negative.AgentName}) retornou {FinalVerdict}. Resolver a pendencia antes de concluir.");
    }
  }

  public void RecordFinalDecision(EStepVerdict verdict) => FinalVerdict = StepVerdictReader.ExternalName(verdict);

  private static EStepVerdict EffectiveVerdict(ExecutionStepResult step)
  {
    var fieldsVerdict = StepVerdictReader.Read(step.Fields);
    return fieldsVerdict is EStepVerdict.Blocked or EStepVerdict.Adjust ? fieldsVerdict : step.Verdict;
  }

  private void ValidateCompletion(string? explicitVerdict = null)
  {
    if (HumanHandoffsRequired)
    {
      ValidateHumanCompletion();
      return;
    }
    EnsureDeliveryAccepted();
    var explicitDecision = StepVerdictReader.Parse(explicitVerdict);
    if (explicitDecision is EStepVerdict.Blocked or EStepVerdict.Adjust)
      throw new DomainException("Um veredito de ajuste ou bloqueio nao pode concluir a execucao.");
    var latest = Steps.Where(s => s.RanAgent).LastOrDefault();
    FinalVerdict = explicitVerdict ?? (latest is null ? null : StepVerdictReader.ExternalName(EffectiveVerdict(latest)));
  }
}
