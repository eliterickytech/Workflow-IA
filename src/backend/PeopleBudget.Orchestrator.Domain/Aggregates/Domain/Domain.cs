using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Domain;

/// <summary>Mapeamento de dominios/URLs de entrada para um projeto. Dado uma URL
/// recebida na borda (login, callback, etc.), o orquestrador resolve qual
/// <see cref="ProjectId"/> esta atrelado a ela e a partir dai direciona para o
/// projeto/usuario correto (multi-project, ver memoria multi_project_not_multi_tenant).
///
/// Cardinalidade: 1 documento por projeto (indice unico em projectId), com N
/// URLs embutidas em <see cref="Urls"/>. Cada URL e unica GLOBALMENTE (indice
/// unico multikey em urls.url) — sem isso o roteamento seria ambiguo.</summary>
public class Domain : AggregateRoot<DomainId>
{
  public ProjectId ProjectId { get; private set; } = default!;

  private List<DomainUrl> _urls = new();
  public IReadOnlyCollection<DomainUrl> Urls => _urls.AsReadOnly();

  public bool IsActive { get; private set; }
  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }
  /// <summary>Id do usuario que criou o registro (CSUUID), nao email/nome.</summary>
  public Guid CreatedBy { get; private set; }
  /// <summary>Id do usuario da ultima alteracao (CSUUID). Null enquanto nao houve update.</summary>
  public Guid? UpdatedBy { get; private set; }

  private Domain() { }

  public static Domain Create(ProjectId projectId, Guid createdBy)
  {
    ArgumentNullException.ThrowIfNull(projectId);
    if (createdBy == Guid.Empty)
      throw new ArgumentException("CreatedBy (Id do usuario) e obrigatorio.", nameof(createdBy));

    return new Domain
    {
      Id = DomainId.CreateNew(),
      ProjectId = projectId,
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };
  }

  /// <summary>Adiciona uma URL ao mapeamento. Idempotente: se a URL (normalizada)
  /// ja existe, apenas reativa o elemento existente em vez de duplicar.</summary>
  public DomainUrl AddUrl(string url)
  {
    var normalized = DomainUrl.Normalize(url);

    var existing = _urls.FirstOrDefault(u => u.Url == normalized);
    if (existing is not null)
    {
      existing.Activate();
      UpdatedAt = DateTime.UtcNow;
      return existing;
    }

    var domainUrl = new DomainUrl(DomainUrlId.CreateNew(), normalized);
    _urls.Add(domainUrl);
    UpdatedAt = DateTime.UtcNow;
    return domainUrl;
  }

  public void ActivateUrl(DomainUrlId urlId)
  {
    var target = FindUrl(urlId);
    target.Activate();
    UpdatedAt = DateTime.UtcNow;
  }

  public void DeactivateUrl(DomainUrlId urlId)
  {
    var target = FindUrl(urlId);
    target.Deactivate();
    UpdatedAt = DateTime.UtcNow;
  }

  public void RemoveUrl(DomainUrlId urlId)
  {
    var target = FindUrl(urlId);
    _urls.Remove(target);
    UpdatedAt = DateTime.UtcNow;
  }

  public void Activate(Guid updatedBy)
  {
    IsActive = true;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Deactivate(Guid updatedBy)
  {
    IsActive = false;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  private DomainUrl FindUrl(DomainUrlId urlId)
    => _urls.FirstOrDefault(u => u.Id == urlId)
       ?? throw new InvalidOperationException($"URL '{urlId.Value}' nao encontrada neste dominio.");
}
