using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.PromptForm;

/// <summary>FORMA do prompt de agente (RIC-213): a estrutura em secoes, com os
/// slots que cada agente preenche. Uma unica copia, versionada — antes disso,
/// a mesma estrutura vivia replicada em 13 textos ja renderizados, e melhorar o
/// prompt exigia reescrever os 13.
///
/// Cada secao e FIXA (texto igual para todos, ex.: `#ferramentas`) ou SLOT
/// (preenchida com o dado do agente, ex.: `#papel`). O agente pode ainda
/// sobrescrever pontualmente uma secao fixa quando o papel exigir.</summary>
public class PromptForm : AggregateRoot<PromptFormId>
{
  private List<PromptFormSection> _sections = new();

  public string Name { get; private set; } = default!;
  public string Version { get; private set; } = default!;
  public string? Description { get; private set; }
  public bool IsActive { get; private set; }

  /// <summary>Secoes na ordem de renderizacao. Nao e readonly: o driver Mongo
  /// nao desserializa colecao readonly.</summary>
  public IReadOnlyCollection<PromptFormSection> Sections => _sections.AsReadOnly();

  public DateTime CreatedAt { get; private set; }
  public DateTime UpdatedAt { get; private set; }

  private PromptForm() { }

  public static PromptForm Create(
    string name,
    string version,
    IEnumerable<PromptFormSection> sections,
    string? description = null)
  {
    if (string.IsNullOrWhiteSpace(name))
      throw new DomainException("Nome da forma de prompt e obrigatorio.");

    var ordered = sections.OrderBy(section => section.Order).ToList();
    if (ordered.Count == 0)
      throw new DomainException("Forma de prompt precisa de ao menos uma secao.");

    var duplicated = ordered
      .GroupBy(section => section.Key, StringComparer.OrdinalIgnoreCase)
      .FirstOrDefault(group => group.Count() > 1);
    if (duplicated is not null)
      throw new DomainException($"Secao duplicada na forma de prompt: '{duplicated.Key}'.");

    var now = DateTime.UtcNow;
    return new PromptForm
    {
      Id = PromptFormId.CreateNew(),
      Name = name.Trim(),
      Version = string.IsNullOrWhiteSpace(version) ? "1.0.0" : version.Trim(),
      Description = description,
      IsActive = true,
      _sections = ordered,
      CreatedAt = now,
      UpdatedAt = now
    };
  }

  public void ReplaceSections(IEnumerable<PromptFormSection> sections)
  {
    _sections = sections.OrderBy(section => section.Order).ToList();
    UpdatedAt = DateTime.UtcNow;
  }
}

/// <summary>Uma secao da forma. <see cref="IsSlot"/> = preenchida com dado do
/// agente; caso contrario o <see cref="Template"/> vale igual para todos.</summary>
public class PromptFormSection
{
  public string Key { get; private set; } = default!;
  public int Order { get; private set; }
  public bool IsSlot { get; private set; }

  /// <summary>Texto fixo da secao (quando nao e slot) ou a dica de preenchimento
  /// (quando e slot, serve de documentacao para quem edita no Portal).</summary>
  public string Template { get; private set; } = default!;

  /// <summary>Se a secao e precedida do marcador `#chave` no texto final. Falso
  /// para conteudo que ja traz o proprio cabecalho — o caso do titulo do
  /// documento, que e um H1 markdown e nao uma secao marcada.</summary>
  public bool EmitHeader { get; private set; } = true;

  private PromptFormSection() { }

  public PromptFormSection(string key, int order, bool isSlot, string template, bool emitHeader = true)
  {
    if (string.IsNullOrWhiteSpace(key))
      throw new DomainException("Chave da secao e obrigatoria.");

    Key = key.Trim().ToLowerInvariant();
    Order = order;
    IsSlot = isSlot;
    Template = template ?? string.Empty;
    EmitHeader = emitHeader;
  }
}
