using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>
/// Escopo ambiente do dono da sessao, para processos SEM requisicao HTTP — o worker de
/// execucao, que reivindica a execucao e so entao sabe de quem ela e.
///
/// <see cref="AsyncLocal{T}"/> flui pelos <c>await</c> da cadeia, entao o valor sobrevive
/// ate o spawn la dentro do MAF sem ninguem precisar propagar parametro.
/// </summary>
public static class CliSessionUserScope
{
  private static readonly AsyncLocal<Guid?> Current = new();
  private static readonly AsyncLocal<Guid?> Project = new();
  public static Guid? CurrentProjectId => Project.Value;

  /// <summary>Usuario do escopo ambiente atual, se houver.</summary>
  public static Guid? CurrentUserId => Current.Value;

  /// <summary>Abre um escopo; o <c>Dispose</c> restaura o valor anterior.</summary>
  public static IDisposable Begin(Guid userId, Guid? projectId = null)
  {
    var previous = Current.Value;
    var previousProject = Project.Value;
    Current.Value = userId;
    Project.Value = projectId;
    return new Scope(previous, previousProject);
  }

  private sealed class Scope(Guid? previous, Guid? previousProject) : IDisposable
  {
    public void Dispose() { Current.Value = previous; Project.Value = previousProject; }
  }
}
