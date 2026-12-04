using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.User;

/// <summary>
/// Pessoa do sistema (multitenant). A IDENTIDADE e o PERFIL vivem em cada
/// <see cref="UserProjectMembership"/> (projects[]) — a mesma pessoa pode ter
/// email/senha diferentes por empresa/projeto. O login resolve a pessoa + o
/// vinculo pelo email.
///
/// NAO ha mais identidade no nivel pessoa: nao existe User.Email/IsActive/etc.
/// Contextos tenant (auth, gestao) usam o vinculo do projeto via
/// MembershipForProjectOrFirst; contextos NAO-tenant (logs, resolvers de LLM/MCP,
/// metricas por pessoa) usam PrimaryEmail/PrimaryDisplayName/AnyActive (vinculo
/// representativo), explicitos para deixar claro que NAO sao "a" identidade.
/// </summary>
public class User : AggregateRoot<UserId>
{
  private List<UserProjectMembership> _projects = new();
  public IReadOnlyCollection<UserProjectMembership> Projects => _projects.AsReadOnly();


  /// <summary>Provedor LLM preferido da PESSOA (FK -> llm_providers._id, CSUUID).</summary>
  public AiProviderId? DefaultLlmProviderId { get; private set; }

  private Dictionary<string, string> _resolvedToolPaths = new(StringComparer.OrdinalIgnoreCase);

  /// <summary>Caminhos absolutos das ferramentas de CLI/runtime resolvidos NESTA maquina
  /// para esta pessoa (ex.: <c>copilot -> C:\...\copilot.cmd</c>, <c>node -> C:\...\node.exe</c>).
  /// Preenchido pela descoberta pos-login (comando <c>where</c>) e consumido pelo launcher de
  /// CLI antes do PATH. Escopo por-maquina: trocar de maquina invalida os caminhos (RIC-156).</summary>
  public IReadOnlyDictionary<string, string> ResolvedToolPaths => _resolvedToolPaths;

  public DateTime CreatedAt { get; private set; }

  private User() { }

  public static User Create() => new() { Id = UserId.CreateNew(), CreatedAt = DateTime.UtcNow };

  public static User CreateWithMembership(UserProjectMembership membership)
  {
    var user = Create();
    user._projects.Add(membership);
    return user;
  }

  /// <summary>Compat para o sentinela do PasswordHasher e migrations historicas
  /// (so usado para hashing — projectId e irrelevante). Cria um vinculo descartavel.</summary>
  public static User CreateLocal(string email, string displayName, string passwordHash)
    => CreateWithMembership(UserProjectMembership.Create(
         ProjectId.CreateNew(), email, passwordHash, null, displayName));

  public static User CreateGoogle(string googleId, string email, string displayName)
    => CreateWithMembership(UserProjectMembership.Create(
         ProjectId.CreateNew(), email, null, googleId, displayName));

  public void AddMembership(UserProjectMembership membership) => _projects.Add(membership);

  /// <summary>Define o provedor LLM "ligado" (default da pessoa). Single-select: como
  /// e um unico campo, ligar um provedor desliga automaticamente o anterior. Null
  /// desliga o default (nenhum provedor ligado). RIC-139.</summary>
  public void SetDefaultLlmProvider(AiProviderId? providerId) => DefaultLlmProviderId = providerId;

  /// <summary>Substitui o mapa de caminhos de ferramentas resolvidos desta pessoa/maquina.
  /// Chaves normalizadas para minusculas (a ferramenta e case-insensitive). RIC-156.</summary>
  public void SetResolvedToolPaths(IReadOnlyDictionary<string, string> paths)
    => _resolvedToolPaths = paths
      .Where(kvp => !string.IsNullOrWhiteSpace(kvp.Value))
      .ToDictionary(kvp => kvp.Key.Trim().ToLowerInvariant(), kvp => kvp.Value.Trim(), StringComparer.OrdinalIgnoreCase);

  public UserProjectMembership? MembershipByEmail(string email)
  {
    var normalized = email.Trim().ToLowerInvariant();
    return _projects.FirstOrDefault(p => string.Equals(p.Email, normalized, StringComparison.OrdinalIgnoreCase));
  }

  public UserProjectMembership? MembershipByProject(ProjectId projectId)
    => _projects.FirstOrDefault(p => p.ProjectId == projectId);

  public UserProjectMembership? MembershipByGoogleId(string googleId)
    => _projects.FirstOrDefault(p => p.GoogleId == googleId);

  /// <summary>Resolve o vinculo do projeto informado (string id); cai no primeiro
  /// vinculo se o id for invalido/ausente (compat Fase 1).</summary>
  public UserProjectMembership? MembershipForProjectOrFirst(string? projectId)
  {
    if (!string.IsNullOrWhiteSpace(projectId) && Guid.TryParse(projectId, out var g))
    {
      var m = MembershipByProject(new ProjectId(g));
      if (m != null) return m;
    }
    return _projects.FirstOrDefault();
  }

  public int MembershipCount => _projects.Count;

  public bool RemoveMembershipByProject(ProjectId projectId)
  {
    var m = MembershipByProject(projectId);
    if (m is null) return false;
    _projects.Remove(m);
    return true;
  }

  private UserProjectMembership? Primary => _projects.FirstOrDefault();
  public string PrimaryEmail => Primary?.Email ?? string.Empty;
  public string PrimaryDisplayName => Primary?.DisplayName ?? string.Empty;
  public bool AnyActive => _projects.Any(p => p.IsActive);

  /// <summary>Vinculo (por qualquer projeto) do provider LLM default da pessoa, ou null
  /// quando nao ha default ou nenhum vinculo o referencia.</summary>
  public UserLlmProviderRef? DefaultLlmProviderRef => DefaultLlmProviderId is { } pid
    ? _projects.SelectMany(p => p.LlmProviders).FirstOrDefault(r => r.LlmProviderId == pid)
    : null;

  /// <summary>Canal de execucao do provider LLM default: chave de API se cadastrada,
  /// senao a CLI se autenticada, senao <see cref="ELlmChannel.None"/>. Fonte unica para
  /// decidir por onde a LLM da pessoa roda — reutilizar em telas/fluxos.</summary>
  public ELlmChannel ResolveDefaultLlmChannel()
    => DefaultLlmProviderRef?.ResolveChannel() ?? ELlmChannel.None;
}
