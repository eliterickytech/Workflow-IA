using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using PeopleBudget.Orchestrator.Application.Interfaces.Preflight;
using PeopleBudget.Orchestrator.Application.Models.Preflight;
using PeopleBudget.Orchestrator.Application.DTOs;
using PeopleBudget.Orchestrator.Domain.Enums;
using PeopleBudget.Orchestrator.Domain.Interfaces.Repositories;

namespace PeopleBudget.Orchestrator.API.Realtime;

/// <summary>
/// Hub SignalR do preflight do desktop (RIC-139). O cliente invoca
/// <see cref="Install"/> com as chaves dos pre-requisitos faltantes; cada passo e
/// transmitido de volta ao chamador pelo evento <c>PreflightStep</c> (log textual +
/// barra de progressao). A instalacao e user-scoped (sem admin).
///
/// Endpoint: /hubs/preflight
/// Server -> Cliente: evento "PreflightStep" (PreflightStepEvent).
///
/// Auth: exige autenticacao, EXCETO no desktop empacotado
/// (<c>PEOPLEBUDGET_BUNDLED=true</c>), onde a Fase 0 roda antes do login. Nesse caso
/// anonimo a instalacao e restrita a pre-requisitos de <c>Runtime</c> (.NET/Node), nunca CLIs.
/// </summary>
[AllowAnonymous]
public sealed class PreflightHub : Hub
{
  private readonly IInstallerService _installer;
  private readonly IPrerequisiteRepository _prerequisites;

  public PreflightHub(IInstallerService installer, IPrerequisiteRepository prerequisites)
  {
    _installer = installer;
    _prerequisites = prerequisites;
  }

  /// <summary>Instala em sequencia os pre-requisitos informados, emitindo um passo
  /// Running e depois Ok/Failed por item. Retorna o resumo dos resultados. Chamador
  /// nao autenticado so e aceito no desktop empacotado e apenas para itens Runtime.</summary>
  public async Task<IReadOnlyList<InstallResultDto>> Install(string[] keys)
  {
    if (keys is null || keys.Length == 0)
      throw new HubException("Informe ao menos um pre-requisito para instalar.");

    var ct = Context.ConnectionAborted;
    await EnsureAllowedAsync(keys, ct);

    var results = new List<InstallResultDto>(keys.Length);
    var total = keys.Length;

    for (var index = 0; index < keys.Length; index++)
    {
      var key = keys[index];
      await Emit(key, EPreflightStepStatus.Running, index + 1, total, null, ct);

      var result = await _installer.InstallAsync(key, ct);
      results.Add(result);

      var status = result.Success ? EPreflightStepStatus.Ok : EPreflightStepStatus.Failed;
      await Emit(key, status, index + 1, total, result.Detail, ct);
    }

    return results;
  }

  /// <summary>Chamador autenticado pode instalar qualquer item. Nao autenticado so e
  /// aceito no desktop empacotado (pre-login) e, ai, apenas itens de <c>Runtime</c> —
  /// nunca CLIs de provider (que sao user-scoped e vem apos o login).</summary>
  private async Task EnsureAllowedAsync(string[] keys, CancellationToken ct)
  {
    if (Context.User?.Identity?.IsAuthenticated == true)
      return;

    if (Environment.GetEnvironmentVariable("PEOPLEBUDGET_BUNDLED") != "true")
      throw new HubException("Instalacao de pre-requisitos requer autenticacao fora do desktop empacotado.");

    foreach (var key in keys)
    {
      var prereq = await _prerequisites.GetByKeyAsync(key, ct);
      if (prereq is null || prereq.Kind != EPrerequisiteKind.Runtime)
        throw new HubException(
          $"Antes do login so e permitido instalar pre-requisitos de runtime; '{key}' nao e valido.");
    }
  }

  private Task Emit(string key, EPreflightStepStatus status, int index, int total, string? detail, CancellationToken ct)
    => Clients.Caller.SendAsync(
      "PreflightStep",
      new PreflightStepEvent(key, $"Instalando {key}", status.ToString(), index, total, detail),
      ct);
}
