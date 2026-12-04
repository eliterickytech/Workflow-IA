namespace PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

/// <summary>
/// Carimbos de tempo do binario ma-hooks EM EXECUCAO e do fonte mais recente do
/// projeto de hooks (RIC-180). O binario e publicado a mao em <c>.ai/hooks/bin/</c>
/// (gitignored): quando alguem entrega mudanca de hook sem republicar, o harness
/// segue rodando a versao antiga e o sintoma aparece longe da causa — foi o que
/// aconteceu com o gate de workflow, que continuou lendo <c>workflows.catalog</c>
/// do config.json depois que a RIC-110 moveu o catalogo para a API e removeu a
/// secao do arquivo.
/// </summary>
public interface IHooksBuild
{
  /// <summary>Quando o binario em execucao foi gerado. Null se indeterminavel.</summary>
  DateTime? BinaryUtc { get; }

  /// <summary>Alteracao mais recente entre os fontes do projeto de hooks. Null
  /// quando os fontes nao estao acessiveis (binario rodando fora do repo).</summary>
  DateTime? NewestSourceUtc { get; }
}
