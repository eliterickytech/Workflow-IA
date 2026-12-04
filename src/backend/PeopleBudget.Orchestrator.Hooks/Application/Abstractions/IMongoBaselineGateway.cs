namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>Situacao da linha de base devolvida pela API, ou consulta nao verificada.</summary>
/// <param name="Verified">A API respondeu.</param>
/// <param name="State">review-missing, review-pending, no-impact, complete ou captures-incomplete.</param>
/// <param name="Reason">Explicacao da API, ou o motivo de nao ter verificado.</param>
/// <param name="Gaps">Consultas alteradas sem captura antes, depois ou comparavel.</param>
public sealed record MongoBaselineCheck(bool Verified, string State, string Reason, IReadOnlyList<MongoBaselineGapView> Gaps)
{
  /// <summary>Consulta que nao pode ser feita (sem sessao, sem execucao, API fora).</summary>
  /// <param name="problem">Motivo.</param>
  public static MongoBaselineCheck Unverified(string problem) => new(false, string.Empty, problem, []);
}

/// <summary>Consulta alterada sem evidencia completa.</summary>
/// <param name="Name">Nome da consulta no parecer.</param>
/// <param name="Collection">Colecao.</param>
/// <param name="Missing">before, after ou comparable.</param>
/// <param name="Scenario">Cenario a capturar.</param>
/// <param name="Reason">Motivo.</param>
public sealed record MongoBaselineGapView(string Name, string Collection, string Missing, string Scenario, string Reason);

/// <summary>
/// Linha de base MongoDB pelo orquestrador (<c>GET /api/mongo-reviews/baseline</c>), nunca por
/// arquivo local: o parecer e as capturas vivem no banco. Toda falha vira
/// <see cref="MongoBaselineCheck.Unverified"/>, nunca excecao.
/// </summary>
public interface IMongoBaselineGateway
{
  /// <summary>Situacao do repositorio na atividade da execucao ativa.</summary>
  /// <param name="repo">Repositorio (nome do subprojeto).</param>
  MongoBaselineCheck Check(string repo);
}
