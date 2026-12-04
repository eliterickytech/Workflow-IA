using System.Security.Cryptography;
using System.Text;
using PeopleBudget.Orchestrator.Application.Interfaces.Cli;
using PeopleBudget.Orchestrator.Application.Models.Cli;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>Reconcilia antes de iniciar. Estado incerto nunca provoca repeticao automatica.</summary>
public sealed class KiroSessionJournal(ICliDurableSessionStore store)
{
  public async Task<CliDurableSession> OpenAsync(string tag, string repository, CancellationToken ct)
  {
    var id = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("kiro|" + tag))[..16]);
    var target = CliExecutionTargetScope.Current;
    var binding = $"{target?.Channel ?? "Local"}|{Environment.MachineName}|{Environment.UserName}|{Path.GetFullPath(repository)}|{CliSessionUserScope.CurrentUserId}|{CliSessionUserScope.CurrentProjectId}";
    var existing = await store.GetAsync(id, ct);
    if (existing is not null) return Verify(existing, binding);
    var created = new CliDurableSession {
      Id = id, ConversationId = Guid.NewGuid(), Binding = binding,
      Channel = target?.Channel ?? "Local", Executor = Environment.MachineName,
      Repository = Path.GetFullPath(repository), UserId = CliSessionUserScope.CurrentUserId,
      ProjectId = CliSessionUserScope.CurrentProjectId, Revision = 1, UpdatedAt = DateTime.UtcNow,
      Transfer = CliExecutionTransfer.PortalSnapshot(CliProviderLaunchScope.Current?.Resources?.Skills.Select(skill => skill.Name).ToArray() ?? [])
    };
    if (await store.SaveAsync(created, 0, ct)) return created;
    return Verify(await store.GetAsync(id, ct) ?? throw new InvalidOperationException("Vinculo Kiro indisponivel apos concorrencia."), binding);
  }

  public async Task<CliDurableSession> BeginAsync(CliDurableSession state, string prompt, string? model, string? context, CancellationToken ct, string? invocationId = null)
  {
    var operation = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{invocationId}|{model}|{context}|{prompt}")));
    var current = await store.GetAsync(state.Id, ct) ?? state;
    if (current.Operation == operation && current.Status == "Completed" && current.Result is not null) return current;
    if (current.Status is "Starting" or "Running" or "Uncertain")
      throw new InvalidOperationException($"Sessao Kiro {current.ExternalSessionId ?? current.ConversationId.ToString()} com estado {current.Status}. Consulte a execucao existente; nenhum novo processo foi iniciado.");
    if (current.ExternalSessionId is null && current.Status != "Idle")
      throw new InvalidOperationException("Inicio Kiro anterior sem ID externo confirmado. Requer reconciliacao humana; tarefa nao sera reenviada.");
    return await SaveAsync(current with { Status = "Starting", Operation = operation, Result = null,
      Transfer = CliExecutionTransfer.PortalSnapshot(CliProviderLaunchScope.Current?.Resources?.Skills.Select(skill => skill.Name).ToArray() ?? []) }, ct);
  }

  public async Task<CliDurableSession> SaveAsync(CliDurableSession state, CancellationToken ct)
  {
    var next = state with { Revision = state.Revision + 1, UpdatedAt = DateTime.UtcNow };
    if (!await store.SaveAsync(next, state.Revision, ct))
      throw new InvalidOperationException("Sessao Kiro alterada por outro executor. Consulte o estado antes de continuar; nao repetir o inicio.");
    return next;
  }

  private static CliDurableSession Verify(CliDurableSession state, string binding)
    => state.Binding == binding ? state : throw new InvalidOperationException("Sessao Kiro pertence a outro canal, executor, usuario ou repositorio. Nao reutilizar nem criar sessao substituta automaticamente.");
}
