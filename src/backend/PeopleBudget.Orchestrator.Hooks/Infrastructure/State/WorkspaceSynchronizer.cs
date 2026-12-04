using PeopleBudget.Orchestrator.Hooks.Application.Abstractions;

namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.State;

/// <summary>
/// Subcomando <c>ma-hooks sync-workspace</c> (RIC-219): le na API o repositorio que
/// centraliza a IA do projeto ativo — o subprojeto marcado como centralizador (RIC-235) e,
/// na falta dele, o subprojeto padrao do catalogo — e materializa o caminho em
/// <c>~/.peoplebudget/workspace.json</c>.
///
/// E o UNICO ponto do sistema que fala com a rede para descobrir a raiz do repositorio.
/// Roda no start do ambiente (start-workflow-ai), quando ha token e API no ar; dali em
/// diante os hooks leem so o arquivo. Nunca falha o processo que o chamou: sem token,
/// sem API ou sem caminho cadastrado, explica o que falta e sai com 0 — o guardrail
/// continua com os fallbacks que ja tinha.
/// </summary>
public static class WorkspaceSynchronizer
{
  public static int Run(IOrchestratorApi api, Func<string> nowUtc)
  {
    var info = api.GetMyWorkspace();
    if (info is null)
    {
      Console.WriteLine(
        "[sync-workspace] Nao consegui ler o workspace na API (sem token, API fora do ar "
        + "ou projeto ativo sem centralizador de IA nem subprojeto padrao). "
        + "Caminho anterior mantido.");
      return 0;
    }

    if (string.IsNullOrWhiteSpace(info.Path))
    {
      Console.WriteLine(
        $"[sync-workspace] A raiz de IA de '{info.ProjectName}' e '{info.SubProjectName}', "
        + "mas voce nao cadastrou o caminho dele nesta maquina. "
        + "Cadastre em Configuracao pessoal > Caminhos de subprojetos e marque ali o "
        + "repositorio centralizador de IA.");
      return 0;
    }

    if (!WorkspaceFile.IsUsable(info.Path))
    {
      Console.WriteLine(
        $"[sync-workspace] O caminho cadastrado para '{info.SubProjectName}' nao serve nesta "
        + $"maquina: '{info.Path}' nao existe ou nao tem uma pasta .ai/. Marque em "
        + "Configuracao pessoal qual subprojeto e o repositorio centralizador de IA (o que tem "
        + ".ai/ e data/). Caminho anterior mantido.");
      return 0;
    }

    var record = new WorkspaceRecord(
      info.ProjectId, info.ProjectName, info.SubProjectId, info.SubProjectName, info.Path, nowUtc());

    if (!WorkspaceFile.Write(record))
    {
      Console.WriteLine($"[sync-workspace] Falha ao gravar {WorkspaceFile.FilePath}.");
      return 0;
    }

    Console.WriteLine(
      $"[sync-workspace] {info.ProjectName} / {info.SubProjectName} -> {info.Path}");
    return 0;
  }
}
