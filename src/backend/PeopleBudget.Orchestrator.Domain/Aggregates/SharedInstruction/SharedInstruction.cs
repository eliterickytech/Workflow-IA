using PeopleBudget.Orchestrator.Domain.Exceptions;
using PeopleBudget.Orchestrator.Domain.SeedWork;
using PeopleBudget.Orchestrator.Domain.ValueObjects;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.SharedInstruction;

/// <summary>
/// Bloco de instrucao que vale para VARIOS agentes e por isso vive em UMA copia
/// (RIC-213). E o caso dos guardrails globais — 1.453 caracteres identicos em 12
/// agentes — e dos guardrails de projeto: replicados, exigiam 13 escritas para
/// uma correcao de uma linha, e bastava uma delas falhar para os agentes
/// passarem a divergir em silencio.
///
/// Nao confundir com o bloco proprio do papel (`guardrails`), que e mesmo
/// diferente em cada agente e continua no documento do agente.
/// </summary>
public class SharedInstruction : AggregateRoot<SharedInstructionId>
{
  /// <summary>Categoria com que o bloco entra no prompt (`global-guardrails`,
  /// `project-guardrails`) — o mesmo rotulo que o agente usava.</summary>
  public string Category { get; private set; } = default!;

  /// <summary>Projeto ao qual o bloco se aplica. Null = vale para todos.</summary>
  public Guid? ProjectId { get; private set; }

  public string Content { get; private set; } = default!;

  /// <summary>Posicao entre os blocos do agente, preservando a ordem que o
  /// prompt tinha antes da extracao.</summary>
  public int Order { get; private set; }

  public bool IsActive { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime UpdatedAt { get; private set; }

  private SharedInstruction() { }

  public static SharedInstruction Create(
    string category,
    string content,
    int order,
    Guid? projectId = null)
  {
    if (string.IsNullOrWhiteSpace(category))
      throw new DomainException("Categoria da instrucao compartilhada e obrigatoria.");

    if (string.IsNullOrWhiteSpace(content))
      throw new DomainException("Conteudo da instrucao compartilhada e obrigatorio.");

    var now = DateTime.UtcNow;
    return new SharedInstruction
    {
      Id = SharedInstructionId.CreateNew(),
      Category = category.Trim(),
      Content = content,
      Order = order,
      ProjectId = projectId,
      IsActive = true,
      CreatedAt = now,
      UpdatedAt = now,
    };
  }

  public void UpdateContent(string content)
  {
    if (string.IsNullOrWhiteSpace(content))
      throw new DomainException("Conteudo da instrucao compartilhada e obrigatorio.");

    Content = content;
    UpdatedAt = DateTime.UtcNow;
  }

  /// <summary>Vale para a execucao deste projeto? Bloco sem projeto vale para
  /// todos — mesma regra que <c>Agent.ScopeToProject</c> aplica aos blocos do
  /// agente.</summary>
  public bool AppliesTo(Guid? executionProjectId)
    => IsActive && (ProjectId is null || ProjectId == executionProjectId);
}
