using PeopleBudget.Orchestrator.Application.Interfaces.Execution;
namespace PeopleBudget.Orchestrator.Application.Models.Execution;

/// <summary>
/// Estado do refinamento tecnico da atividade no momento em que o prompt de um step vai ser
/// montado (RIC-233).
/// </summary>
/// <param name="SddPresent">Ha pacote SDD materializado para esta atividade.</param>
/// <param name="Adherence">
/// Nota de aderencia que o step ANTERIOR atribuiu ao refinamento, de 0 a 100. Nulo quando
/// nenhum step se pronunciou — que e diferente de zero: zero e "o refinamento nao serve",
/// nulo e "ninguem avaliou".
/// </param>
/// <param name="SddPath">Pasta onde o pacote foi encontrado, para citar no prompt em vez de
/// deixar o agente procurar.</param>
public sealed record RefinementReadiness(bool SddPresent, int? Adherence, string? SddPath)
{
  /// <summary>Nao ha refinamento aproveitavel — o step trabalha do zero.</summary>
  public static readonly RefinementReadiness None = new(false, null, null);

  /// <summary>
  /// O refinamento existe E alcanca o limiar, entao o step pode se limitar a validar e
  /// rotear em vez de produzir o documento de novo.
  ///
  /// <para>Exige as DUAS condicoes. Pacote presente com aderencia baixa significa que o
  /// refinamento nao cobre a demanda, e ai refazer e o trabalho certo; aderencia alta sem
  /// pacote em disco significa que o agente nao tem o que ler.</para>
  /// </summary>
  public bool AllowsShortPath(int threshold)
    => SddPresent && Adherence is { } value && value >= threshold;
}

/// <summary>Inventario da pasta da atividade.</summary>
/// <param name="Entries">Arquivos listados, ja dentro do teto.</param>
/// <param name="Total">Quantos existem de fato. Maior que <c>Entries.Count</c> significa que
/// a lista foi cortada — e o prompt precisa DIZER isso, porque lista truncada em silencio faz
/// o agente concluir que viu tudo e parar de procurar o que falta.</param>
public sealed record ActivityArtifacts(
  IReadOnlyList<ActivityArtifactEntry> Entries,
  int Total)
{
  public static readonly ActivityArtifacts Empty = new([], 0);

  public bool Truncated => Total > Entries.Count;
}

/// <param name="Name">Nome do arquivo, sem caminho.</param>
/// <param name="Bytes">Tamanho, para o agente julgar o que vale abrir.</param>
public sealed record ActivityArtifactEntry(string Name, long Bytes);
