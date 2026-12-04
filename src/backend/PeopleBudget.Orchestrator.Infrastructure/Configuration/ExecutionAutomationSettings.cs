namespace PeopleBudget.Orchestrator.Infrastructure.Configuration;

public class ExecutionAutomationSettings
{
  public const string SectionName = "ExecutionAutomation";

  public bool EnableBuild { get; set; } = true;
  public bool EnableTests { get; set; } = true;
  public bool EnableImplementation { get; set; } = true;

  /// <summary>
  /// Materializacao de branch/worktree PELO BACKEND. Desligada por padrao desde a RIC-227
  /// (Frente 1): quem cria a branch da atividade e o agente implementador, pelo guia da skill
  /// <c>git-branch-setup</c> — ele sabe quais repositorios entram, atualiza cada um e nomeia
  /// a branch pelo padrao do ecossistema. Com o backend criando worktree em paralelo havia
  /// dois donos para a mesma decisao, e o do backend nomeava fora do padrao.
  ///
  /// Ligar isto de volta so faz sentido para execucao isolada do checkout do desenvolvedor,
  /// e nesse caso o Arquiteto NAO deve criar branch.
  /// </summary>
  public bool EnableGitBranch { get; set; }
  public int BuildTimeoutMinutes { get; set; } = 10;
  public int TestTimeoutMinutes { get; set; } = 10;
  public int GitTimeoutMinutes { get; set; } = 5;
  /// <summary>
  /// Tamanho do INDICE do repositorio entregue ao agente (RIC-227, Frente 14). Eram 8 porque
  /// cada entrada custava o texto inteiro do arquivo; desde que a entrada virou so o caminho,
  /// uma lista tres vezes maior custa menos que um unico arquivo antigo — e um indice curto
  /// demais devolve o agente a caçar pelo repositorio, que era o problema original.
  /// </summary>
  public int MaxRepositoryContextFiles { get; set; } = 25;
}
