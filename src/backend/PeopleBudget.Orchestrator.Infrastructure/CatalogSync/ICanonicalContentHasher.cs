namespace PeopleBudget.Orchestrator.Infrastructure.CatalogSync;

/// <summary>
/// Hash canonico de conteudo para deteccao de drift (RIC-63). Canonicaliza o
/// texto (UTF-8, EOL LF, sem BOM, ignorando newlines finais) antes do SHA-256,
/// para que diferencas de encoding/quebra-de-linha entre arquivo e DB nao gerem
/// drift falso. O que EXCLUIR do conteudo (header ESPELHO, frontmatter gerado) e
/// responsabilidade de quem chama, nao do hasher.
/// </summary>
public interface ICanonicalContentHasher
{
  /// <summary>Normaliza o texto (BOM/EOL/trailing) sem calcular hash.</summary>
  string Canonicalize(string? content);

  /// <summary>SHA-256 (hex minusculo) do conteudo canonicalizado.</summary>
  string ComputeHash(string? content);
}
