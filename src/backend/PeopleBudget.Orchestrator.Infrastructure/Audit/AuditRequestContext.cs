using PeopleBudget.Orchestrator.Application.Interfaces.Audit;
using PeopleBudget.Orchestrator.Domain.Aggregates.Audit;
namespace PeopleBudget.Orchestrator.Infrastructure.Audit;

/// <summary>
/// Implementacao scoped do contexto de auditoria por requisicao HTTP. Uma
/// instancia por requisicao: o middleware preenche os campos e o
/// AuditLogService os consome/atualiza dentro da mesma requisicao.
/// </summary>
public sealed class AuditRequestContext : IAuditRequestContext
{
  public bool IsEligible { get; set; }
  public string? Request { get; set; }
  public string? Response { get; set; }
  public int? StatusCode { get; set; }
  public string? Error { get; set; }
  public AuditHttpSnapshot? Http { get; set; }
  public string? RecordedHttpLogId { get; set; }
  public bool DomainRecorded { get; private set; }

  public void MarkDomainRecorded() => DomainRecorded = true;
}
