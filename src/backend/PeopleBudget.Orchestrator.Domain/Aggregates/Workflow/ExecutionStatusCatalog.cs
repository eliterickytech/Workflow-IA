using PeopleBudget.Orchestrator.Domain.Enums;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;

/// <summary>
/// Catalogo deterministico dos status de execucao. Mapeia <see cref="EExecutionStatus"/>
/// para Guids fixos que servem como `_id` da collection `execution_statuses` no Mongo.
///
/// Por que Guid fixo (e nao gerado)? Mantem referencias estaveis entre o codigo C#
/// (enum) e o doc Mongo (FK via statusId). Permite seed idempotente — rodar a M036
/// multiplas vezes nao cria duplicatas.
///
/// Ordem dos bytes: o padrao `0X0X0X0X-...` torna o Guid identificavel visualmente
/// no playground/Compass. Ex.: 0x02 -> Running, 0x03 -> Completed.
/// </summary>
public static class ExecutionStatusCatalog
{
  public static readonly Guid PendingId          = Guid.Parse("01010101-0101-4101-8101-010101010101");
  public static readonly Guid RunningId          = Guid.Parse("02020202-0202-4202-8202-020202020202");
  public static readonly Guid CompletedId        = Guid.Parse("03030303-0303-4303-8303-030303030303");
  public static readonly Guid FailedId           = Guid.Parse("04040404-0404-4404-8404-040404040404");
  public static readonly Guid CancelledId        = Guid.Parse("05050505-0505-4505-8505-050505050505");
  public static readonly Guid AwaitingApprovalId = Guid.Parse("06060606-0606-4606-8606-060606060606");
  public static readonly Guid RejectedId         = Guid.Parse("07070707-0707-4707-8707-070707070707");

  /// <summary>Resolve o Guid do status a partir do enum. Falha alto se o enum
  /// nao tiver entrada catalogada (forca atualizar este catalogo + a M036).</summary>
  public static Guid GetId(EExecutionStatus status) => status switch
  {
    EExecutionStatus.Pending          => PendingId,
    EExecutionStatus.Running          => RunningId,
    EExecutionStatus.Completed        => CompletedId,
    EExecutionStatus.Failed           => FailedId,
    EExecutionStatus.Cancelled        => CancelledId,
    EExecutionStatus.AwaitingApproval => AwaitingApprovalId,
    EExecutionStatus.Rejected         => RejectedId,
    _ => throw new ArgumentOutOfRangeException(
      nameof(status), status,
      $"EExecutionStatus '{status}' nao catalogado. Atualize ExecutionStatusCatalog + M036."),
  };

  /// <summary>Lookup reverso: Guid (statusId) -> enum. Usado pelo ClassMap do
  /// Mongo na desserializacao quando o campo `status` string nao existe mais
  /// no doc — statusId vira source-of-truth.</summary>
  public static EExecutionStatus GetEnum(Guid statusId)
  {
    if (statusId == PendingId)          return EExecutionStatus.Pending;
    if (statusId == RunningId)          return EExecutionStatus.Running;
    if (statusId == CompletedId)        return EExecutionStatus.Completed;
    if (statusId == FailedId)           return EExecutionStatus.Failed;
    if (statusId == CancelledId)        return EExecutionStatus.Cancelled;
    if (statusId == AwaitingApprovalId) return EExecutionStatus.AwaitingApproval;
    if (statusId == RejectedId)         return EExecutionStatus.Rejected;
    throw new ArgumentOutOfRangeException(nameof(statusId), statusId,
      $"Guid '{statusId}' nao corresponde a nenhum status catalogado.");
  }

  /// <summary>Nome do enum (ex.: "Completed") a partir do statusId, tolerante a
  /// null/desconhecido. Usado pela denormalizacao da Activity para projetar o
  /// status legado (string) no DTO a partir do `lastExecutionStatusId`.</summary>
  public static string? GetEnumNameOrNull(Guid? statusId)
  {
    if (statusId is not Guid id) return null;
    if (id == PendingId)          return nameof(EExecutionStatus.Pending);
    if (id == RunningId)          return nameof(EExecutionStatus.Running);
    if (id == CompletedId)        return nameof(EExecutionStatus.Completed);
    if (id == FailedId)           return nameof(EExecutionStatus.Failed);
    if (id == CancelledId)        return nameof(EExecutionStatus.Cancelled);
    if (id == AwaitingApprovalId) return nameof(EExecutionStatus.AwaitingApproval);
    if (id == RejectedId)         return nameof(EExecutionStatus.Rejected);
    return null;
  }

  /// <summary>Nome amigavel (pt-BR) do status. Denormalizado nos docs `executions`
  /// como `statusName` pra evitar lookup no dashboard.</summary>
  public static string GetName(EExecutionStatus status) => status switch
  {
    EExecutionStatus.Pending          => "Pendente",
    EExecutionStatus.Running          => "Em andamento",
    EExecutionStatus.Completed        => "Concluida",
    EExecutionStatus.Failed           => "Falhou",
    EExecutionStatus.Cancelled        => "Cancelada",
    EExecutionStatus.AwaitingApproval => "Aguardando aprovacao",
    EExecutionStatus.Rejected         => "Rejeitada",
    _ => status.ToString(),
  };

  /// <summary>Lista para seed via migration. Tupla (id, enum, code, name, description, order, color).</summary>
  public static IReadOnlyList<ExecutionStatusSeed> AllForSeed() => new[]
  {
    new ExecutionStatusSeed(PendingId,          EExecutionStatus.Pending,          "pending",           "Pendente",            "Atividade registrada mas ainda nao iniciada",     1, "#9CA3AF"),
    new ExecutionStatusSeed(RunningId,          EExecutionStatus.Running,          "running",           "Em andamento",        "Workflow em execucao no momento",                 2, "#3B82F6"),
    new ExecutionStatusSeed(CompletedId,        EExecutionStatus.Completed,        "completed",         "Concluida",           "Workflow terminou com sucesso",                   3, "#10B981"),
    new ExecutionStatusSeed(FailedId,           EExecutionStatus.Failed,           "failed",            "Falhou",              "Workflow encerrou com erro tecnico",              4, "#EF4444"),
    new ExecutionStatusSeed(CancelledId,        EExecutionStatus.Cancelled,        "cancelled",         "Cancelada",           "Operador cancelou o workflow manualmente",        5, "#6B7280"),
    new ExecutionStatusSeed(AwaitingApprovalId, EExecutionStatus.AwaitingApproval, "awaiting_approval", "Aguardando aprovacao","Workflow pausado aguardando decisao humana",      6, "#F59E0B"),
    new ExecutionStatusSeed(RejectedId,         EExecutionStatus.Rejected,         "rejected",          "Rejeitada",           "PO Final emitiu parecer negativo",                7, "#DC2626"),
  };
}

public record ExecutionStatusSeed(
  Guid Id,
  EExecutionStatus Enum,
  string Code,
  string Name,
  string Description,
  int Order,
  string Color);
