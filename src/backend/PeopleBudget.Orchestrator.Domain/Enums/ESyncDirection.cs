namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Direcao unica da verdade de uma familia de catalogo (ADR-001, RIC-176).
/// Declarada em <c>catalog_families</c>, nunca inferida pelo codigo: o lado
/// declarado vence toda divergencia no Apply.
/// </summary>
public enum ESyncDirection
{
  /// <summary>O arquivo em disco e a verdade; o banco e projecao (ex.: memory).</summary>
  FileToDb = 0,

  /// <summary>O banco e a verdade; o disco e artefato regeravel (ex.: skills).</summary>
  DbToFile = 1,

  /// <summary>Propaga alteracoes de qualquer lado e preserva conflitos.</summary>
  Bidirectional = 2
}
