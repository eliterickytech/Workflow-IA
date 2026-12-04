namespace PeopleBudget.Orchestrator.Domain.Enums;

/// <summary>
/// Tipo de uma memoria do operador (RIC-80), espelhando o campo metadata.type do
/// frontmatter de data/memory/&lt;name&gt;.md. Persistido como string (convencao global
/// de enums). Project e o default quando o frontmatter traz um tipo desconhecido.
/// </summary>
public enum EMemoryType
{
  /// <summary>Fato sobre o operador (papel, preferencias, expertise).</summary>
  User = 1,

  /// <summary>Diretriz de como trabalhar dada pelo operador.</summary>
  Feedback = 2,

  /// <summary>Trabalho em andamento, metas ou restricoes do projeto.</summary>
  Project = 3,

  /// <summary>Ponteiro para recurso externo (URL, ticket, dashboard).</summary>
  Reference = 4
}
