using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Catalog;

/// <summary>
/// Definicao de uma familia de catalogo sincronizavel (ADR-001, RIC-176):
/// a politica (direcao da verdade, gatilho, ativo) vive no banco, nunca no codigo.
/// O codigo registra apenas o adapter (scanner/applier) pelo <see cref="Name"/>.
/// Conteudo de sistema: nasce por migration e e editada pelo Portal; NUNCA e alvo
/// do proprio sincronizador.
/// </summary>
public class CatalogFamily : AggregateRoot<CatalogFamilyId>
{
  /// <summary>Chave tecnica imutavel, identica a string do adapter (kebab-case, ex.: "subproject-instructions").</summary>
  public string Name { get; private set; } = default!;

  /// <summary>Rotulo exibido no Portal (ex.: "Habilidades").</summary>
  public string DisplayName { get; private set; } = default!;

  /// <summary>Lado que vence toda divergencia no Apply.</summary>
  public ESyncDirection Direction { get; private set; }

  /// <summary>Quando a familia entra no plano de sync.</summary>
  public ESyncTrigger Trigger { get; private set; }

  /// <summary>Desligada, a familia e pulada pelo motor sem erro.</summary>
  public bool IsActive { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  private CatalogFamily() { }

  public static CatalogFamily Create(
    string name,
    string displayName,
    ESyncDirection direction,
    ESyncTrigger trigger,
    Guid createdBy)
  {
    if (string.IsNullOrWhiteSpace(name))
      throw new ArgumentException("Nome tecnico da familia e obrigatorio.", nameof(name));
    if (string.IsNullOrWhiteSpace(displayName))
      throw new ArgumentException("Rotulo da familia e obrigatorio.", nameof(displayName));

    return new CatalogFamily
    {
      Id = CatalogFamilyId.CreateNew(),
      Name = name.Trim(),
      DisplayName = displayName.Trim(),
      Direction = direction,
      Trigger = trigger,
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };
  }

  /// <summary>Atualiza rotulo/direcao/gatilho. O <see cref="Name"/> e imutavel: renomear quebraria o historico de runs.</summary>
  public void UpdateDefinition(string displayName, ESyncDirection direction, ESyncTrigger trigger, Guid updatedBy)
  {
    if (!string.IsNullOrWhiteSpace(displayName))
      DisplayName = displayName.Trim();
    Direction = direction;
    Trigger = trigger;
    Touch(updatedBy);
  }

  public void Activate(Guid updatedBy)
  {
    IsActive = true;
    Touch(updatedBy);
  }

  public void Deactivate(Guid updatedBy)
  {
    IsActive = false;
    Touch(updatedBy);
  }

  private void Touch(Guid actor)
  {
    UpdatedBy = actor;
    UpdatedAt = DateTime.UtcNow;
  }
}
