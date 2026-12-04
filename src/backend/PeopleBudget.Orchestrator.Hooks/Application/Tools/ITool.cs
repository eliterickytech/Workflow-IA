namespace PeopleBudget.Orchestrator.Hooks.Application.Tools;

/// <summary>
/// Caso de uso de uma tool imperativa (substitui os scripts de .ai/_shared/tools/*.py).
/// Diferente de <c>IHook</c>: a tool NAO le stdin JSON — recebe os argumentos de
/// linha de comando (tudo apos o nome do subcomando) e escreve seu relatorio no
/// Console, devolvendo o exit code. O <see cref="Name"/> e o subcomando do exe
/// (ma-hooks &lt;name&gt;) e casa com o nome-base do .py original.
/// </summary>
public interface ITool
{
  string Name { get; }
  int Run(IReadOnlyList<string> args);
}
