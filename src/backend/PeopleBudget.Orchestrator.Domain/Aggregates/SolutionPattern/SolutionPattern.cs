using PeopleBudget.Orchestrator.Domain.SeedWork;

namespace PeopleBudget.Orchestrator.Domain.Aggregates.SolutionPattern;

/// <summary>
/// Padrao de solucao (memoria semantica): "como problemas deste tipo sao resolvidos neste
/// projeto". Cadastro CURADO por pessoa, por projeto, na colecao <c>solution_patterns</c>.
///
/// <para>A promocao automatica que gravava <c>rag_solution_patterns</c> ao fim de cada execucao
/// foi aposentada pela M004: dependia de build e teste automaticos que nunca rodavam, e a
/// colecao ficou vazia desde sempre. Aqui o padrao nasce de decisao humana, opcionalmente a
/// partir de uma memoria de execucao (<see cref="SourceExecutionId"/>/<see cref="SourceIssue"/>).</para>
/// </summary>
public class SolutionPattern : AggregateRoot<Guid>, IProjectScoped
{
  /// <summary>Limite de tags por padrao.</summary>
  public const int MaxTags = 12;

  /// <summary>Nome curto do padrao.</summary>
  public string Title { get; private set; } = default!;

  /// <summary>O problema recorrente que o padrao resolve.</summary>
  public string Problem { get; private set; } = default!;

  /// <summary>A solucao: o que fazer, em markdown.</summary>
  public string Solution { get; private set; } = default!;

  /// <summary>Quando o padrao se aplica e quando nao (contexto, limites, contraindicacoes).</summary>
  public string? Applicability { get; private set; }

  /// <summary>Etiquetas livres para filtro (modulo, stack, tema).</summary>
  public List<string> Tags { get; private set; } = new();

  /// <summary>ISSUE de onde o padrao saiu (ex.: RIC-282). Rastreabilidade, opcional.</summary>
  public string? SourceIssue { get; private set; }

  /// <summary>Execucao de onde o padrao saiu, quando promovido de uma memoria de execucao.</summary>
  public Guid? SourceExecutionId { get; private set; }

  /// <summary>False = arquivado: sai das listagens padrao, mas o historico fica.</summary>
  public bool IsActive { get; private set; }

  /// <summary>Projeto dono. Sempre preenchido na criacao; nulo so por contrato de <see cref="IProjectScoped"/>.</summary>
  public Guid? ProjectId { get; private set; }

  public DateTime CreatedAt { get; private set; }
  public DateTime? UpdatedAt { get; private set; }
  public Guid CreatedBy { get; private set; }
  public Guid? UpdatedBy { get; private set; }

  private SolutionPattern() { }

  /// <summary>Cria um padrao ativo no projeto informado.</summary>
  public static SolutionPattern Create(
    Guid projectId,
    string title,
    string problem,
    string solution,
    string? applicability,
    IEnumerable<string>? tags,
    string? sourceIssue,
    Guid? sourceExecutionId,
    Guid createdBy)
  {
    if (projectId == Guid.Empty)
      throw new ArgumentException("Projeto do padrao de solucao e obrigatorio.", nameof(projectId));

    return new SolutionPattern
    {
      Id = Guid.NewGuid(),
      ProjectId = projectId,
      Title = TextList.Required(title, "Titulo do padrao de solucao e obrigatorio.", nameof(title)),
      Problem = TextList.Required(problem, "Problema do padrao de solucao e obrigatorio.", nameof(problem)),
      Solution = TextList.Required(solution, "Solucao do padrao de solucao e obrigatoria.", nameof(solution)),
      Applicability = TextList.Optional(applicability),
      Tags = TextList.Normalize(tags, MaxTags, distinct: true),
      SourceIssue = TextList.IssueKey(sourceIssue),
      SourceExecutionId = sourceExecutionId == Guid.Empty ? null : sourceExecutionId,
      IsActive = true,
      CreatedAt = DateTime.UtcNow,
      CreatedBy = createdBy
    };
  }

  /// <summary>Atualiza o conteudo. Campos obrigatorios em branco mantem o valor atual.</summary>
  public void Update(
    string? title,
    string? problem,
    string? solution,
    string? applicability,
    IEnumerable<string>? tags,
    string? sourceIssue,
    Guid updatedBy)
  {
    if (!string.IsNullOrWhiteSpace(title)) Title = title.Trim();
    if (!string.IsNullOrWhiteSpace(problem)) Problem = problem.Trim();
    if (!string.IsNullOrWhiteSpace(solution)) Solution = solution.Trim();
    Applicability = TextList.Optional(applicability);
    if (tags is not null) Tags = TextList.Normalize(tags, MaxTags, distinct: true);
    SourceIssue = TextList.IssueKey(sourceIssue);
    Touch(updatedBy);
  }

  /// <summary>Arquiva o padrao (exclusao logica).</summary>
  public void Deactivate(Guid updatedBy)
  {
    IsActive = false;
    Touch(updatedBy);
  }

  /// <summary>Reativa um padrao arquivado.</summary>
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
}
