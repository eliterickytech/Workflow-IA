using PeopleBudget.Orchestrator.Application.Models.Mcp;

namespace PeopleBudget.Orchestrator.Infrastructure.Mcp.Native.Connectors;

/// <summary>Mesmo catalogo compilado para execucao, migracao e testes de contrato.</summary>
public static class NativeConnectorCatalog
{
  public static IReadOnlyDictionary<string, IReadOnlyList<NativeMcpTool>> All { get; } = Build();
  private static IReadOnlyDictionary<string, IReadOnlyList<NativeMcpTool>> Build()
  {
    var sets = new Dictionary<string, IReadOnlyList<NativeMcpTool>> {
      ["azure-devops"] = AzureDevOpsNativeTools.CreateCatalog(), ["datadog"] = DatadogNativeTools.CreateCatalog(),
      ["drawio"] = DiagramNativeTools.CreateCatalog(), ["playwright"] = BrowserNativeTools.CreateCatalog(), ["markitdown"] = MarkdownNativeTools.CreateCatalog() };
    foreach (var key in ServiceApiNativeTools.Names.Keys) sets.Add(key, ServiceApiNativeTools.CreateCatalog(key));
    return sets;
  }
}
