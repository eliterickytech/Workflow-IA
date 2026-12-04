using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Notification;

/// <summary>
/// Notificacao endereada a um usuario dentro de um projeto (RIC-96). Persistida na
/// collection `notifications` (workflow-ai). E lida no icone de sino do Portal Admin
/// e recebe push em tempo real via SignalR ao ser criada.
///
/// Cenario principal: quando o agente finaliza a implementacao de uma atividade, o
/// orquestrador cria uma notificacao <see cref="ENotificationCategory.Success"/> para
/// o dono da atividade (<c>UserId</c>).
///
/// Multi-project: cada notificacao pertence a UM projeto (<c>ProjectId</c> obrigatorio,
/// FK -&gt; projects) e a UM destinatario (<c>UserId</c>, FK -&gt; users). Gravados como
/// BinData CSUUID, igual aos demais Guids do schema.
/// </summary>
public class Notification : AggregateRoot<NotificationId>
{
  /// <summary>FK obrigatoria para `projects._id` (projeto ao qual a notificacao pertence).</summary>
  public Guid ProjectId { get; private set; }

  /// <summary>FK obrigatoria para `users._id` (destinatario da notificacao).</summary>
  public Guid UserId { get; private set; }

  /// <summary>Titulo curto exibido em destaque no sino.</summary>
  public string Title { get; private set; } = default!;

  /// <summary>Corpo da mensagem.</summary>
  public string Content { get; private set; } = default!;

  /// <summary>Categoria semantica (Info/Success/Warning/Error). Persistida como string.</summary>
  public ENotificationCategory Category { get; private set; }

  /// <summary>Origem estavel para notificacoes de SISTEMA (ex.: "catalog-drift",
  /// "index-health"). Permite deduplicar: uma unica notificacao ativa por
  /// (usuario, origem), atualizada em vez de recriada. Null para notificacoes
  /// pontuais (ex.: fim de atividade).</summary>
  public string? SourceKey { get; private set; }

  /// <summary>Rota do Portal para onde o clique no sino leva (RIC-280), ex.: <c>/sync</c>.
  /// Sempre relativa e comecando com barra: a notificacao aponta para dentro do Portal, nunca
  /// para fora. Null = clicar so marca como lida.</summary>
  public string? ActionRoute { get; private set; }

  /// <summary>Notificacao visivel/ativa. Soft-delete: <c>false</c> some da listagem.</summary>
  public bool IsActive { get; private set; }

  /// <summary>Marca se o destinatario ja leu a notificacao.</summary>
  public bool IsRead { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime UpdatedAt { get; private set; }

  private Notification() { }

  public static Notification Create(
    Guid projectId,
    Guid userId,
    string title,
    string content,
    ENotificationCategory category,
    string? sourceKey = null,
    string? actionRoute = null)
  {
    if (projectId == Guid.Empty)
      throw new ArgumentException("projectId required", nameof(projectId));
    if (userId == Guid.Empty)
      throw new ArgumentException("userId required", nameof(userId));
    if (string.IsNullOrWhiteSpace(title))
      throw new ArgumentException("title required", nameof(title));

    var now = DateTime.UtcNow;
    return new Notification
    {
      Id = NotificationId.CreateNew(),
      ProjectId = projectId,
      UserId = userId,
      Title = title.Trim(),
      Content = content?.Trim() ?? string.Empty,
      Category = category,
      SourceKey = string.IsNullOrWhiteSpace(sourceKey) ? null : sourceKey.Trim(),
      ActionRoute = NormalizeRoute(actionRoute),
      IsActive = true,
      IsRead = false,
      CreatedAt = now,
      UpdatedAt = now
    };
  }

  /// <summary>Atualiza o conteudo de uma notificacao ja existente (ex.: contagem
  /// mudou numa notificacao de sistema deduplicada). Nao mexe em IsRead para nao
  /// re-badgear o sino a cada atualizacao; o push em tempo real ainda reflete.
  /// A rota so e trocada quando informada: null preserva a atual.</summary>
  public void Refresh(string title, string content, ENotificationCategory category, string? actionRoute = null)
  {
    if (string.IsNullOrWhiteSpace(title))
      throw new ArgumentException("title required", nameof(title));
    Title = title.Trim();
    Content = content?.Trim() ?? string.Empty;
    Category = category;
    if (actionRoute is not null)
      ActionRoute = NormalizeRoute(actionRoute);
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Marca como lida (idempotente). Bumpa <see cref="UpdatedAt"/> apenas na transicao.</summary>
  public void MarkAsRead()
  {
    if (IsRead) return;
    IsRead = true;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Desativa (soft-delete): deixa de aparecer na listagem do sino.</summary>
  public void Deactivate()
  {
    if (!IsActive) return;
    IsActive = false;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Rota valida = texto nao vazio comecando com <c>/</c> e sem esquema de URL. Qualquer
  /// outra coisa vira null, porque uma rota externa ou mal formada no sino e pior do que nenhuma.</summary>
  public static string? NormalizeRoute(string? actionRoute)
  {
    if (string.IsNullOrWhiteSpace(actionRoute))
      return null;

    var route = actionRoute.Trim();
    if (!route.StartsWith('/') || route.StartsWith("//", StringComparison.Ordinal))
      return null;
    if (route.Contains("://", StringComparison.Ordinal))
      return null;

    return route;
  }
}
