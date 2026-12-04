using PeopleBudget.Orchestrator.Application.Models.Cli;
namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// Responde "esta CLI aceita este modelo?" — a pergunta que o catalogo do banco NAO
/// responde. Em 11/08 e 19/08 de 2026 oito execucoes morreram com
/// <c>Model "gpt-5-mini" from --model flag is not available</c> tendo esse mesmo modelo
/// cadastrado e marcado como padrao em <c>llm_providers</c>: quem decide o que vale e a
/// ferramenta, nao o cadastro.
///
/// <para>Abstracao IRMA de <see cref="ICliReadinessProbe"/>, nao um metodo dela, porque as
/// duas perguntas tem naturezas diferentes: prontidao e por CLI, barata e consultada a cada
/// carga da tela de providers; validade de modelo e por par (CLI, modelo), CARA — gasta um
/// turno da ferramenta — e por isso vive atras de cache (<see cref="ICliModelValidationCache"/>)
/// e e sondada uma unica vez por processo.</para>
/// </summary>
public interface ICliModelProbe
{
  /// <summary>Sonda o par informado. Nunca lanca: todo imprevisto vira
  /// <see cref="CliModelValidation.Unknown"/>.</summary>
  Task<CliModelValidation> ProbeAsync(string cliTool, string model, CancellationToken ct = default);
}
