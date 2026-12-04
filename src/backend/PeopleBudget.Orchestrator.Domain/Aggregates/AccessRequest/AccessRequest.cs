using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.AccessRequest;

/// <summary>
/// Solicitacao de acesso de uma pessoa a uma Area (o `Project`), resolvida pelo
/// slug da URL. E uma entidade propria (nao um flag no usuario): carrega o ciclo
/// Pending -> Approved | Rejected com auditoria completa (quem decidiu e quando).
/// O vinculo (UserProjectMembership) so e criado quando a solicitacao e aprovada.
/// Suporta a mesma pessoa pedir acesso a varias areas sem duplicar conta.
/// </summary>
public class AccessRequest : AggregateRoot<AccessRequestId>
{
  /// <summary>Pessoa solicitante (FK -> users._id, CSUUID). Null enquanto a pessoa
  /// ainda nao tem conta no sistema (solicitacao identificada apenas pelo e-mail).</summary>
  public UserId? UserId { get; private set; }

  /// <summary>E-mail informado na solicitacao (chave de identidade, normalizado).</summary>
  public string Email { get; private set; } = default!;

  /// <summary>Nome informado pelo solicitante.</summary>
  public string DisplayName { get; private set; } = default!;

  /// <summary>Area (Project) resolvida pelo slug da URL — nunca informada manualmente.</summary>
  public ProjectId AreaId { get; private set; } = default!;

  /// <summary>Justificativa opcional escrita pelo solicitante.</summary>
  public string? Justification { get; private set; }

  public EAccessRequestStatus Status { get; private set; }

  /// <summary>Auditoria da decisao: Guid do admin que decidiu (CSUUID). Null enquanto Pending.</summary>
  public Guid? DecidedBy { get; private set; }

  /// <summary>Momento da decisao (UTC). Null enquanto Pending.</summary>
  public DateTime? DecidedAt { get; private set; }

  /// <summary>Motivo opcional informado na recusa.</summary>
  public string? DecisionReason { get; private set; }

  public DateTime CreatedAt { get; private set; }

  private AccessRequest() { }

  public static AccessRequest Create(
    ProjectId areaId,
    string email,
    string displayName,
    UserId? userId = null,
    string? justification = null)
  {
    if (areaId is null) throw new ArgumentNullException(nameof(areaId));
    if (string.IsNullOrWhiteSpace(email))
      throw new ArgumentException("E-mail e obrigatorio.", nameof(email));
    if (string.IsNullOrWhiteSpace(displayName))
      throw new ArgumentException("Nome e obrigatorio.", nameof(displayName));

    return new AccessRequest
    {
      Id = AccessRequestId.CreateNew(),
      AreaId = areaId,
      Email = NormalizeEmail(email),
      DisplayName = displayName.Trim(),
      UserId = userId,
      Justification = string.IsNullOrWhiteSpace(justification) ? null : justification.Trim(),
      Status = EAccessRequestStatus.Pending,
      CreatedAt = DateTime.UtcNow
    };
  }

  /// <summary>Vincula a solicitacao a uma conta (User) — usado quando a pessoa nao
  /// tinha conta no momento da solicitacao e ela foi criada depois.</summary>
  public void AttachUser(UserId userId)
    => UserId = userId ?? throw new ArgumentNullException(nameof(userId));

  /// <summary>Aprova a solicitacao: registra quem decidiu e quando. Idempotencia de
  /// estado garantida — so transita a partir de Pending.</summary>
  public void Approve(Guid decidedBy)
  {
    EnsurePending();
    Status = EAccessRequestStatus.Approved;
    DecidedBy = decidedBy;
    DecidedAt = DateTime.UtcNow;
  }

  /// <summary>Recusa a solicitacao com motivo opcional. So transita a partir de Pending.</summary>
  public void Reject(Guid decidedBy, string? reason = null)
  {
    EnsurePending();
    Status = EAccessRequestStatus.Rejected;
    DecidedBy = decidedBy;
    DecidedAt = DateTime.UtcNow;
    DecisionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
  }

  public bool IsPending => Status == EAccessRequestStatus.Pending;

  private void EnsurePending()
  {
    if (Status != EAccessRequestStatus.Pending)
      throw new DomainException($"Solicitacao ja decidida (status {Status}); nao pode ser alterada.");
  }

  private static string NormalizeEmail(string value) => value.Trim().ToLowerInvariant();
}
