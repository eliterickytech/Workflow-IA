using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PeopleBudget.Orchestrator.Application.Models.Cli;
using PeopleBudget.Orchestrator.Domain.Aggregates.Skill;

namespace PeopleBudget.Orchestrator.Infrastructure.Cli;

/// <summary>Snapshot privado do contexto atual do Portal; nao descobre arquivos pessoais.</summary>
internal static class KiroResourceBundle
{
  public static KiroPreparedBundle Write(string home, string workingDirectory, CliAgentResources? context)
  {
    var fingerprint = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
      Encoding.UTF8.GetBytes(JsonSerializer.Serialize(context))));
    var root = Path.Combine(home, "bundles", fingerprint[..24]);
    Directory.CreateDirectory(root);
    var resources = new List<string>();
    var bootstrap = Path.Combine(root, "AGENTS.md");
    WriteText(bootstrap, """
      # Execucao de uma etapa do Portal

      O Portal conduz a atividade, o planejamento e a sequencia dos agentes.
      Aprovacoes de ferramentas nao aprovam planejamento, entrega ou handoff.
      Registre pendencias tecnicas com evidencias para decisao humana.
      Use somente as skills explicitamente fornecidas neste perfil.
      Nao importe outro bootstrap, steering pessoal, workflow, spec ou subagente nativo.
      As instrucoes atuais do agente estao no recurso portal-step.md.
      """);
    resources.Add(ResourceUri("file", workingDirectory, bootstrap));
    var steering = Path.Combine(root, "steering", "portal-step.md");
    WriteText(steering, string.IsNullOrWhiteSpace(context?.Instructions)
      ? "Validacao de conexao sem atividade. Siga somente a solicitacao recebida."
      : context.Instructions);
    resources.Add(ResourceUri("file", workingDirectory, steering));
    var names = new HashSet<string>(StringComparer.Ordinal);
    var manifest = new StringBuilder("=== RECURSOS ATUAIS DO PORTAL ===\n");
    manifest.AppendLine("Instrucoes atuais: " + Path.GetRelativePath(workingDirectory, steering).Replace('\\', '/'));
    manifest.AppendLine("Uma skill ja ativada pode conter contexto antigo. Reabra o SKILL.md atual e seus anexos pelos caminhos abaixo; nao reutilize caminhos de snapshots anteriores.");
    foreach (var skill in context?.Skills ?? [])
    {
      if (!Regex.IsMatch(skill.Name, "^[a-z0-9][a-z0-9-]{0,63}$") || !names.Add(skill.Name)
        || string.IsNullOrWhiteSpace(skill.Content))
        throw new InvalidOperationException("Skill Kiro do Portal invalida, duplicada ou sem procedimento.");
      var directory = Path.Combine(root, "skills", skill.Name);
      var file = Path.Combine(directory, "SKILL.md");
      WriteText(file, $"---\nname: {skill.Name}\ndescription: {JsonSerializer.Serialize(skill.Description)}\n---\n\n{skill.Content}");
      var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "SKILL.md" };
      foreach (var attachment in skill.Attachments)
      {
        var relative = SkillAttachment.Normalize(attachment.Path);
        if (!files.Add(relative)) throw new InvalidOperationException("Anexo duplicado no contexto de skill Kiro.");
        var target = Path.GetFullPath(Path.Combine(directory, relative.Replace('/', Path.DirectorySeparatorChar)));
        if (!target.StartsWith(Path.GetFullPath(directory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
          throw new InvalidOperationException("Anexo de skill Kiro fora do contexto autorizado.");
        WriteText(target, attachment.Content);
      }
      resources.Add(ResourceUri("skill", workingDirectory, file));
      manifest.AppendLine($"Skill {skill.Name}: {Path.GetRelativePath(workingDirectory, file).Replace('\\', '/')}");
      foreach (var attachment in skill.Attachments)
        manifest.AppendLine("Anexo: " + Path.GetRelativePath(workingDirectory, Path.Combine(directory, attachment.Path.Replace('/', Path.DirectorySeparatorChar))).Replace('\\', '/'));
    }
    return new(resources.ToArray(), fingerprint, manifest.ToString());
  }

  internal static string ResourceUri(string scheme, string workingDirectory, string file)
  {
    var relative = Path.GetRelativePath(workingDirectory, file).Replace('\\', '/');
    return scheme + "://" + relative;
  }

  private static void WriteText(string file, string content)
  {
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllText(file, content, new UTF8Encoding(false));
  }
}

internal sealed record KiroPreparedBundle(string[] Resources, string Fingerprint, string ResourceManifest);
