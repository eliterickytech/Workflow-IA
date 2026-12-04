using Microsoft.Extensions.AI;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Aggregates.Workflow;
namespace PeopleBudget.Orchestrator.AgentFramework.Runtime.Workflow;

/// <summary>
/// Consumo de um passo: MEDIDO quando a rota reporta, estimado por tamanho de string quando
/// nao (RIC-227, Frente 5 / RIC-65).
///
/// <para>A estimativa antiga — <c>(prompt + saida) / 4</c> — nao enxerga tokens de cache, que
/// sao a maior parte da conta numa CLI que reenvia contexto a cada invocacao: uma chamada
/// trivial medida em 05/08 deu 2 tokens de entrada, 4 de saida e 44.080 de cache. Por isso o
/// numero exibido ficava sempre muito abaixo do real. Ela continua aqui porque nem toda CLI
/// reporta consumo, e um numero grosseiro e melhor que nenhum — mas perde para o medido
/// sempre que houver medicao.</para>
/// </summary>
internal static class LlmUsageEstimator
{
  /// <summary>Tokens do passo: os medidos, ou a estimativa por tamanho.</summary>
  /// <param name="usage">Consumo reportado pela rota, quando houver.</param>
  /// <param name="prompt">Prompt enviado, usado apenas na estimativa.</param>
  /// <param name="output">Saida recebida, usada apenas na estimativa.</param>
  public static int TokensOf(CliUsage? usage, string prompt, string output)
    => usage is null
      ? EstimateTokens(prompt, output)
      : (int)Math.Min(usage.TotalTokens, int.MaxValue);

  /// <summary>
  /// Custo do passo: o reportado pela ferramenta, ou zero quando ela nao reporta.
  ///
  /// <para>Ate a RIC-271 o custo nao reportado vinha de uma tabela de precos de gpt-4o,
  /// gpt-4o-mini e gpt-4-turbo, com US$ 0,000001 por token para qualquer outro modelo. Nenhum
  /// dos quatro providers (claude, codex, gemini, copilot) estava na tabela, entao todo passo
  /// sem medicao recebia um dolar inventado, e o painel somava esse numero ao custo real sem
  /// distinguir um do outro. A execucao e flat-rate via CLI: o que acaba e a cota, e o teto
  /// que protege a cota e o de tokens (<c>MaxExecutionTokens</c>). Por isso o custo nao
  /// reportado agora e zero, e <see cref="IsCostReported"/> diz a UI que ele e desconhecido,
  /// nao gratis.</para>
  ///
  /// <para>Custo zero reportado tambem conta como "nao reportado": o gemini mede tokens pelo
  /// evento de resultado, mas nao informa dolar.</para>
  /// </summary>
  /// <param name="usage">Consumo reportado pela rota, quando houver.</param>
  public static decimal CostOf(CliUsage? usage)
    => IsCostReported(usage) ? usage!.CostUsd : 0m;

  /// <summary>Verdadeiro quando a ferramenta informou o custo em dolar do passo.</summary>
  /// <param name="usage">Consumo reportado pela rota, quando houver.</param>
  public static bool IsCostReported(CliUsage? usage) => usage is { CostUsd: > 0m };

  public static int EstimateTokens(string prompt, string output)
    => (prompt.Length + output.Length) / 4;

  /// <summary>
  /// Consumo REAL devolvido pelo provedor na rota API (<c>ChatResponse.Usage</c> /
  /// <c>AgentResponse.Usage</c> do Microsoft.Extensions.AI), no formato da CLI.
  ///
  /// <para>A rota API so estimava por tamanho de texto, embora toda resposta do provedor
  /// (OpenAI, Azure OpenAI e os compativeis com OpenAI para Anthropic e Gemini) traga a contagem
  /// cobrada. O agente agrega o uso de todas as voltas do loop de ferramentas na resposta final,
  /// entao o numero cobre a etapa inteira.</para>
  ///
  /// <para>No padrao OpenAI a entrada INCLUI os tokens de cache; aqui ela e separada para somar
  /// igual ao <see cref="CliUsage.TotalTokens"/>. Raciocinio ja esta dentro da saida. Sem
  /// nenhuma contagem, devolve null e o chamador cai na estimativa marcada.</para>
  /// </summary>
  /// <param name="usage">Uso informado pelo provedor; nulo quando ele nao informa.</param>
  public static CliUsage? FromProvider(UsageDetails? usage)
  {
    if (usage is null) return null;
    if (usage.InputTokenCount is null && usage.OutputTokenCount is null && usage.TotalTokenCount is null)
      return null;

    var cached = Math.Max(0, usage.CachedInputTokenCount ?? 0);
    var input = usage.InputTokenCount ?? Math.Max(0, (usage.TotalTokenCount ?? 0) - (usage.OutputTokenCount ?? 0));
    var output = usage.OutputTokenCount ?? Math.Max(0, (usage.TotalTokenCount ?? 0) - input);
    return new CliUsage(Math.Max(0, input - cached), Math.Max(0, output), cached, 0, 0m);
  }

  /// <summary>
  /// Detalhe gravado na etapa: a quebra e a fonte do consumo medido, ou a marca de estimativa
  /// quando a rota nao devolveu consumo.
  /// </summary>
  /// <param name="usage">Consumo medido, quando houver.</param>
  /// <param name="source">Rota que mediu (ex.: <c>cli:claude</c>, <c>api:openai</c>).</param>
  public static StepRunUsageDetail Detail(CliUsage? usage, string? source)
    => usage is null
      ? StepRunUsageDetail.Estimate
      : new StepRunUsageDetail(
        usage.InputTokens, usage.OutputTokens, usage.CacheReadTokens, usage.CacheCreationTokens,
        string.IsNullOrWhiteSpace(source) ? "medido" : source);

  /// <summary>Soma dois consumos medidos; nulo quando algum dos dois nao foi medido.</summary>
  /// <param name="left">Acumulado ate aqui.</param>
  /// <param name="right">Consumo da chamada seguinte.</param>
  public static CliUsage? Sum(CliUsage? left, CliUsage? right)
  {
    if (left is null || right is null) return null;
    return new CliUsage(
      left.InputTokens + right.InputTokens,
      left.OutputTokens + right.OutputTokens,
      left.CacheReadTokens + right.CacheReadTokens,
      left.CacheCreationTokens + right.CacheCreationTokens,
      left.CostUsd + right.CostUsd,
      left.Turns is null && right.Turns is null ? null : (left.Turns ?? 0) + (right.Turns ?? 0),
      left.ApiDurationMs is null && right.ApiDurationMs is null ? null : (left.ApiDurationMs ?? 0) + (right.ApiDurationMs ?? 0));
  }
}
