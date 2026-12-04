using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
namespace PeopleBudget.Orchestrator.Application.Models.Cli;

/// <summary>
/// Veredito de uma CLI sobre um NOME DE MODELO. Segue o mesmo tri-state de
/// <see cref="CliReadiness"/>: <c>true</c> = a CLI aceitou o modelo;
/// <c>false</c> = a CLI recusou o modelo com todas as letras; <c>null</c> =
/// <b>nao verificavel</b> (a CLI nao recebe <c>--model</c> do orquestrador, a sonda
/// estourou o tempo, ou o erro devolvido nada tem a ver com o modelo).
///
/// <para>A barreira de preflight so pode bloquear em <c>false</c>. Bloquear em
/// <c>null</c> transformaria uma rede lenta, um login vencido ou uma CLI sem forma de
/// checagem em "modelo invalido" e recusaria execucao boa.</para>
/// </summary>
/// <param name="Accepted">Tri-state do veredito.</param>
/// <param name="Detail">Texto acionavel: o que a CLI respondeu, ou por que nao deu pra saber.</param>
public sealed record CliModelValidation(bool? Accepted, string? Detail)
{
  /// <summary>A CLI aceitou o modelo.</summary>
  public static CliModelValidation Valid(string? detail = null) => new(true, detail);

  /// <summary>A CLI disse que NAO conhece (ou nao libera) o modelo.</summary>
  public static CliModelValidation Rejected(string detail) => new(false, detail);

  /// <summary>Nao deu pra saber. NUNCA vira bloqueio.</summary>
  public static CliModelValidation Unknown(string detail) => new(null, detail);
}
