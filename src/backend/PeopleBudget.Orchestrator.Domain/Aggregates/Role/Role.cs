using System.Text;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Role;

/// <summary>Funcao/papel organizacional do catalogo (Administrador, Desenvolvedor,
/// Gestor, P.O...). Cor/icone sao usados pela UI (chip do PortalAdmin).</summary>
public class Role : AggregateRoot<RoleId>, IProjectScoped
{
  public string Name { get; private set; } = default!;

  /// <summary>Slug estavel e imutavel usado como identidade de RBAC
  /// (ex.: "administrador", "desenvolvedor", "qa"). Distinto do <see cref="Name"/>
  /// (exibicao, editavel na tela Funcoes). Derivado do nome na criacao e NAO alterado em Update.</summary>
  public string Code { get; private set; } = default!;
  public string? Description { get; private set; }
  public string? Color { get; private set; }
  public string? Icon { get; private set; }
  public bool IsActive { get; private set; }

  /// <summary>Perfil de RBAC associado (RIC-107): define o que a funcao enxerga no
  /// Portal. Associavel pelo admin na tela Funcoes — roles customizadas deixam de
  /// depender de slug reconhecido em codigo. Null = sem perfil: o usuario cai no
  /// default-deny (piso minimo de areas). Para as roles do seed o valor e
  /// backfillado da <see cref="Code"/> pela migration M172.</summary>
  public ERbacProfile? Profile { get; private set; }

  /// <summary>Projeto dono (RIC-87). Null = catalogo compartilhado (ex.: papeis
  /// seed como "Administrador Global" ficam null = visiveis a todos).</summary>
  public Guid? ProjectId { get; private set; }
  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  private Role() { }

  public static Role Create(string name, string? description, string? color, string? icon, Guid createdBy)
  {
    if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Nome da funcao e obrigatorio.", nameof(name));
    return new Role
    {
      Id = RoleId.CreateNew(),
      Name = name.Trim(),
      Code = Slugify(name),
      Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
      Color = string.IsNullOrWhiteSpace(color) ? null : color.Trim(),
      Icon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim(),
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };
  }

  public void Update(string name, string? description, string? color, string? icon, Guid updatedBy)
  {
    if (!string.IsNullOrWhiteSpace(name)) Name = name.Trim();
    Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
    Color = string.IsNullOrWhiteSpace(color) ? null : color.Trim();
    Icon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim();
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Deactivate(Guid updatedBy)
  {
    IsActive = false;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  public void Activate(Guid updatedBy)
  {
    IsActive = true;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Associa/limpa o perfil de RBAC da funcao (RIC-107). Null = sem perfil
  /// (usuario com apenas esta role cai no piso minimo do default-deny).</summary>
  public void SetProfile(ERbacProfile? profile, Guid updatedBy)
  {
    Profile = profile;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Define/limpa o projeto dono. Null = compartilhado.</summary>
  public void AssignProject(Guid? projectId, Guid updatedBy)
  {
    ProjectId = projectId;
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Deriva um slug estavel (ASCII minusculo, separado por '-') a partir do nome.
  /// Mesma regra usada pela migration de backfill do <see cref="Code"/>.</summary>
  public static string Slugify(string value)
  {
    if (string.IsNullOrWhiteSpace(value)) return "role";
    var sb = new StringBuilder(value.Length);
    var lastDash = false;
    foreach (var ch in value.Trim().ToLowerInvariant())
    {
      if (char.IsLetterOrDigit(ch)) { sb.Append(ch); lastDash = false; }
      else if (!lastDash && sb.Length > 0) { sb.Append('-'); lastDash = true; }
    }
    var slug = sb.ToString().Trim('-');
    return slug.Length == 0 ? "role" : slug;
  }
}
