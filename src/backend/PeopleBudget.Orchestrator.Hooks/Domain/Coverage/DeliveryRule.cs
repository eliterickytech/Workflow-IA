namespace PeopleBudget.Orchestrator.Hooks.Domain.Coverage;

/// <summary>Motivo de uma pendencia de entrega (push e PR).</summary>
public enum EDeliveryPendingKind
{
  /// <summary>Base registrada diverge da base mais proxima pelo merge-base.</summary>
  BaseDivergent = 0,
  /// <summary>Base de origem nao determinada (sem registro e merge-base ambiguo ou ausente).</summary>
  BaseUnknown = 1,
  /// <summary>Alteracao rastreada sem commit.</summary>
  Uncommitted = 2,
  /// <summary>Branch sem push ou com commits locais a frente do remoto.</summary>
  NotPushed = 3,
  /// <summary>Nao ha PR ativo ou concluido da branch.</summary>
  NoPullRequest = 4,
  /// <summary>Ha PR da branch, mas para outro destino.</summary>
  WrongTarget = 5,
  /// <summary>A API/provedor nao respondeu: o PR nao foi verificado.</summary>
  PullRequestUnverifiable = 6,
}

/// <summary>Pendencia de entrega num repositorio.</summary>
/// <param name="Repo">Repositorio.</param>
/// <param name="Kind">Motivo.</param>
/// <param name="Branch">Branch da ISSUE no repositorio.</param>
/// <param name="Base">Base de origem (destino exigido do PR), quando conhecida.</param>
/// <param name="Detail">Complemento: numero e destino do PR errado, bases candidatas, motivo da falha.</param>
/// <param name="PullRequestId">PR envolvido, quando houver.</param>
public sealed record DeliveryPending(
  string Repo, EDeliveryPendingKind Kind, string Branch, string? Base, string? Detail, int? PullRequestId = null)
{
  /// <summary>Chave estavel para o hash anti-loop.</summary>
  public string Key => $"{Repo}|{Kind}|{Branch}|{Base}|{PullRequestId}|{Detail}";
}

/// <summary>Base resolvida de um repositorio.</summary>
/// <param name="Base">Branch base (sem origin/), null quando indeterminada.</param>
/// <param name="Pending">Divergencia ou indeterminacao, quando houver.</param>
public sealed record ResolvedBase(string? Base, DeliveryPending? Pending);

/// <summary>Estado de entrega de um repositorio, ja lido do git e da API.</summary>
/// <param name="Repo">Repositorio.</param>
/// <param name="Branch">Branch da ISSUE.</param>
/// <param name="Base">Base de origem resolvida.</param>
/// <param name="HasUncommitted">Ha alteracao rastreada sem commit.</param>
/// <param name="RemoteBranchExists">Branch existe no origin.</param>
/// <param name="AheadOfRemote">Commits locais nao enviados.</param>
public sealed record RepoDelivery(
  string Repo, string Branch, string Base, bool HasUncommitted, bool RemoteBranchExists, int AheadOfRemote);

/// <summary>Um PR como a regra o enxerga.</summary>
/// <param name="Id">Numero.</param>
/// <param name="Status">active, completed ou abandoned.</param>
/// <param name="SourceBranch">Origem.</param>
/// <param name="TargetBranch">Destino.</param>
public sealed record PullRequestView(int Id, string Status, string SourceBranch, string TargetBranch);

/// <summary>
/// Regra da entrega (PURA): o PR de cada repositorio alterado tem que existir, ativo ou concluido,
/// da branch da ISSUE para a MESMA base de onde ela saiu. Hotfix criado de master vai para master;
/// branch criada de develop vai para develop.
///
/// <para>Base: o registro (<see cref="BranchBaseRegistry"/>) manda; sem registro vale a base mais
/// proxima pelo merge-base. Registro que nao esta entre as bases mais proximas e divergencia
/// explicita, e empate sem registro e base indeterminada: o destino do PR nao se adivinha.</para>
/// </summary>
public static class DeliveryRule
{
  /// <summary>Base de origem do repositorio.</summary>
  /// <param name="repo">Repositorio.</param>
  /// <param name="branch">Branch da ISSUE.</param>
  /// <param name="recorded">Base registrada, quando houver.</param>
  /// <param name="candidates">Bases candidatas (ref, distancia) vindas do git.</param>
  public static ResolvedBase ResolveBase(
    string repo, string branch, BranchBase? recorded, IReadOnlyList<(string Ref, int Ahead)> candidates)
  {
    var nearest = candidates.Count == 0
      ? []
      : candidates.Where(c => c.Ahead == candidates.Min(x => x.Ahead))
        .Select(c => BranchBaseRegistry.Short(c.Ref)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    if (recorded is not null)
    {
      var registered = BranchBaseRegistry.Short(recorded.Base);
      var diverges = nearest.Count > 0 && !nearest.Contains(registered, StringComparer.OrdinalIgnoreCase);
      return new ResolvedBase(registered, diverges
        ? new DeliveryPending(repo, EDeliveryPendingKind.BaseDivergent, branch, registered, string.Join("/", nearest))
        : null);
    }

    return nearest.Count == 1
      ? new ResolvedBase(nearest[0], null)
      : new ResolvedBase(null, new DeliveryPending(repo, EDeliveryPendingKind.BaseUnknown, branch, null,
          nearest.Count == 0 ? "nenhuma base remota encontrada" : string.Join("/", nearest)));
  }

  /// <summary>Pendencias de push do repositorio.</summary>
  /// <param name="delivery">Estado do repositorio.</param>
  public static IReadOnlyList<DeliveryPending> PushPendings(RepoDelivery delivery)
  {
    var pending = new List<DeliveryPending>();
    if (delivery.HasUncommitted)
      pending.Add(new DeliveryPending(delivery.Repo, EDeliveryPendingKind.Uncommitted, delivery.Branch, delivery.Base, null));
    if (!delivery.RemoteBranchExists)
      pending.Add(new DeliveryPending(delivery.Repo, EDeliveryPendingKind.NotPushed, delivery.Branch, delivery.Base, "branch sem push"));
    else if (delivery.AheadOfRemote > 0)
      pending.Add(new DeliveryPending(delivery.Repo, EDeliveryPendingKind.NotPushed, delivery.Branch, delivery.Base,
        $"{delivery.AheadOfRemote} commit(s) a frente do remoto"));
    return pending;
  }

  /// <summary>PR ativo ou concluido da branch para a base de origem; null quando nao ha.</summary>
  /// <param name="delivery">Estado do repositorio.</param>
  /// <param name="pullRequests">PRs da branch.</param>
  public static PullRequestView? MatchingPullRequest(RepoDelivery delivery, IReadOnlyList<PullRequestView> pullRequests)
    => pullRequests
      .Where(pr => pr.Status is "active" or "completed")
      .Where(pr => string.Equals(pr.SourceBranch, delivery.Branch, StringComparison.OrdinalIgnoreCase))
      .FirstOrDefault(pr => string.Equals(pr.TargetBranch, delivery.Base, StringComparison.OrdinalIgnoreCase));

  /// <summary>Pendencia de PR do repositorio, ou null quando ha PR certo.</summary>
  /// <param name="delivery">Estado do repositorio.</param>
  /// <param name="pullRequests">PRs da branch (abandonados sao ignorados).</param>
  public static DeliveryPending? PullRequestPending(RepoDelivery delivery, IReadOnlyList<PullRequestView> pullRequests)
  {
    var live = pullRequests
      .Where(pr => pr.Status is "active" or "completed")
      .Where(pr => string.Equals(pr.SourceBranch, delivery.Branch, StringComparison.OrdinalIgnoreCase))
      .ToList();

    if (live.Any(pr => string.Equals(pr.TargetBranch, delivery.Base, StringComparison.OrdinalIgnoreCase)))
      return null;

    if (live.Count > 0)
    {
      var wrong = live[0];
      return new DeliveryPending(delivery.Repo, EDeliveryPendingKind.WrongTarget, delivery.Branch, delivery.Base,
        wrong.TargetBranch, wrong.Id);
    }
    return new DeliveryPending(delivery.Repo, EDeliveryPendingKind.NoPullRequest, delivery.Branch, delivery.Base, null);
  }
}
