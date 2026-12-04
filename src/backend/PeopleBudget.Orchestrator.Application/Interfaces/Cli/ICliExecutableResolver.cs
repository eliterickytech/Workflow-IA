using PeopleBudget.Orchestrator.Domain.Catalogs;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Application.Interfaces.Cli;

/// <summary>
/// RESOLVEDOR UNICO de executaveis de CLI do orquestrador (RIC-135/RIC-156/RIC-174). Todo
/// componente que precisa saber "onde esta o binario desta ferramenta" — launcher de PTY,
/// probe de prontidao, smoke test, descoberta de caminhos — passa por aqui. Nao existe outra
/// varredura de PATH no sistema.
///
/// <para>Com usuario identificado, consulta o cadastro atual na base em cada chamada,
/// limitado ao projeto da execucao. Configuracao ausente ou inacessivel gera erro, sem fallback.
/// Apenas a descoberta sem usuario consulta <c>Cli:Executables</c> e depois o PATH.</para>
///
/// <para>Em todas as origens o candidato passa pela lista fechada de binarios do
/// <see cref="CliToolCatalog"/>: para as 4 CLIs de LLM so <c>claude.exe</c>, <c>copilot.cmd</c>,
/// <c>codex.cmd</c>, <c>gemini.exe</c> e <c>gemini.cmd</c> sao aceitos. Um homonimo instalado
/// por outro produto (ex.: o <c>copilot.bat</c> da extensao do VS Code) nunca e escolhido,
/// independentemente da ordem do PATH.</para>
/// </summary>
public interface ICliExecutableResolver
{
  Task<CliExecutable?> ResolveAsync(string cliTool, CancellationToken ct = default);
  Task<CliExecutable?> ResolveAsync(string cliTool, Guid? userId, CancellationToken ct = default);
  /// <summary>Resolve o executavel para o usuario da sessao corrente, ou null quando a
  /// ferramenta nao esta cadastrada, configurada nem instalada.</summary>
  CliExecutable? Resolve(string cliTool);

  /// <summary>Resolve o executavel para um usuario especifico. <paramref name="userId"/> null
  /// pula a origem <see cref="ECliExecutableSource.User"/>.</summary>
  CliExecutable? Resolve(string cliTool, Guid? userId);
}
