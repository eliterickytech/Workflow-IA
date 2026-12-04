using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.Playbook;

/// <summary>
/// Playbook (memoria procedural): o passo a passo reutilizavel para um tipo de demanda do
/// projeto. Cadastro CURADO por pessoa, por projeto, na colecao <c>playbooks</c>.
///
/// <para>Difere do padrao de solucao no formato: o padrao responde "qual a saida para este
/// problema"; o playbook responde "em que ordem fazer". Por isso os passos sao uma lista
/// ordenada e obrigatoria, com ao menos um item.</para>
///
/// <para>Substitui a lane <c>rag_playbooks</c>, removida pela M004 por nunca ter recebido
/// documento: a promocao automatica dependia de build e teste que nao rodavam.</para>
/// </summary>
public class Playbook : AggregateRoot<Guid>, IProjectScoped
{
  /// <summary>Limite de passos por playbook.</summary>
  public const int MaxSteps = 40;

  /// <summary>Limite de tags por playbook.</summary>
  public const int MaxTags = 12;

  /// <summary>Nome curto do playbook.</summary>
  public string Title { get; private set; } = default!;

  /// <summary>Objetivo: o que o playbook entrega ao final.</summary>
  public string? Objective { get; private set; }

  /// <summary>Gatilho: em que situacao aplicar o playbook.</summary>
  public string? Trigger { get; private set; }

  /// <summary>Passos, na ordem de execucao.</summary>
  public List<string> Steps { get; private set; } = new();

  /// <summary>Etiquetas livres para filtro (modulo, stack, tema).</summary>
  public List<string> Tags { get; private set; } = new();

  /// <summary>ISSUE de onde o playbook saiu (ex.: RIC-282). Rastreabilidade, opcional.</summary>
  public string? SourceIssue { get; private set; }

  /// <summary>Execucao de onde o playbook saiu, quando promovido de uma memoria de execucao.</summary>
  public Guid? SourceExecutionId { get; private set; }

  /// <summary>False = arquivado: sai das listagens padrao, mas o historico fica.</summary>
  public bool IsActive { get; private set; }

  /// <summary>Projeto dono. Sempre preenchido na criacao; nulo so por contrato de <see cref="IProjectScoped"/>.</summary>
  public Guid? ProjectId { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  private Playbook() { }

  /// <summary>Cria um playbook ativo no projeto informado.</summary>
  public static Playbook Create(
    Guid projectId,
    string title,
    string? objective,
    string? trigger,
    IEnumerable<string>? steps,
    IEnumerable<string>? tags,
    string? sourceIssue,
    Guid? sourceExecutionId,
    Guid createdBy)
  {
    if (projectId == Guid.Empty)
      throw new ArgumentException("Projeto do playbook e obrigatorio.", nameof(projectId));

    return new Playbook
    {
      Id = Guid.NewGuid(),
      ProjectId = projectId,
      Title = TextList.Required(title, "Titulo do playbook e obrigatorio.", nameof(title)),
      Objective = TextList.Optional(objective),
      Trigger = TextList.Optional(trigger),
      Steps = RequiredSteps(steps),
      Tags = TextList.Normalize(tags, MaxTags, distinct: true),
      SourceIssue = TextList.IssueKey(sourceIssue),
      SourceExecutionId = sourceExecutionId == Guid.Empty ? null : sourceExecutionId,
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };
  }

  /// <summary>Atualiza o conteudo. Titulo em branco mantem o atual; passos nulos mantem os
  /// atuais, mas uma lista informada precisa ter ao menos um passo.</summary>
  public void Update(
    string? title,
    string? objective,
    string? trigger,
    IEnumerable<string>? steps,
    IEnumerable<string>? tags,
    string? sourceIssue,
    Guid updatedBy)
  {
    if (!string.IsNullOrWhiteSpace(title)) Title = title.Trim();
    Objective = TextList.Optional(objective);
    Trigger = TextList.Optional(trigger);
    if (steps is not null) Steps = RequiredSteps(steps);
    if (tags is not null) Tags = TextList.Normalize(tags, MaxTags, distinct: true);
    SourceIssue = TextList.IssueKey(sourceIssue);
    Touch(updatedBy);
  }

  /// <summary>Arquiva o playbook (exclusao logica).</summary>
  public void Deactivate(Guid updatedBy)
  {
    IsActive = false;
    Touch(updatedBy);
  }

  /// <summary>Reativa um playbook arquivado.</summary>
  public void Activate(Guid updatedBy)
  {
    IsActive = true;
    Touch(updatedBy);
  }

  private void Touch(Guid updatedBy)
  {
    UpdatedBy = updatedBy;
    UpdatedAt = DateTime.UtcNow;
  }

  private static List<string> RequiredSteps(IEnumerable<string>? steps)
  {
    var normalized = TextList.Normalize(steps, MaxSteps, distinct: false);
    return normalized.Count == 0
      ? throw new ArgumentException("O playbook precisa de ao menos um passo.", nameof(steps))
      : normalized;
  }
}
