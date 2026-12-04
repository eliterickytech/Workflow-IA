namespace PeopleBudget.Orchestrator.Hooks.Infrastructure.Build;

/// <summary>
/// Publica o <c>ma-hooks</c> como .dll framework-dependent em <c>.ai/hooks/bin/</c>.
/// Rodar da raiz do repo, com o .NET SDK presente:
/// <code>dotnet run --project src/backend/PeopleBudget.Orchestrator.Hooks -- publish</code>
///
/// <para>Aceita um RID como argumento para produzir o pacote de outra plataforma —
/// <c>-- publish linux-x64</c> ao preparar a VPS. Sem argumento, publica portavel:
/// o mesmo <c>ma-hooks.dll</c> serve Windows e Linux, porque quem executa e o
/// <c>dotnet</c> instalado na maquina.</para>
///
/// <para>Nao exige mais o workload de C++ do Visual Studio. Isso era requisito do
/// Native AOT, que precisava do <c>link.exe</c> do MSVC — e era um passo a mais para
/// quem clonava o repo em maquina sem VS.</para>
///
/// <para>O publish sai numa pasta temporaria e e instalado pelo
/// <see cref="PublishedFilesInstaller"/>: a pasta de destino costuma ter o
/// <c>ma-hooks.dll</c> em uso por uma ponte <c>mcp-proxy</c>, e publicar direto nela
/// falharia sempre que houvesse uma CLI aberta.</para>
/// </summary>
public static class HooksPublisher
{
  private const string ProjectRelative =
    "src/backend/PeopleBudget.Orchestrator.Hooks/PeopleBudget.Orchestrator.Hooks.csproj";
  private const string OutputRelative = ".ai/hooks/bin";
  private const string Artifact = "ma-hooks.dll";

  /// <summary>Executa o publish. Retorna 0 em sucesso, !=0 em falha.</summary>
  /// <param name="args">RID opcional na primeira posicao (ex.: <c>linux-x64</c>).</param>
  public static int Run(string[] args)
  {
    var repoRoot = BuildEnvironment.FindRepoRoot();
    if (repoRoot is null)
    {
      Console.Error.WriteLine($"publish: raiz do repo nao encontrada (marcador '{BuildEnvironment.RepoRootMarker}' ausente).");
      return 1;
    }

    var project = Path.Combine(repoRoot, BuildEnvironment.Localize(ProjectRelative));
    var outDir = Path.Combine(repoRoot, BuildEnvironment.Localize(OutputRelative));
    var rid = args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]) ? args[0].Trim() : null;

    var staging = Path.Combine(Path.GetTempPath(), $"ma-hooks-publish-{Guid.NewGuid():N}");

    var command = new List<string>
      { "publish", project, "-c", "Release", "-o", staging, "--nologo", "-v", "q" };
    if (rid is not null)
    {
      command.Add("-r");
      command.Add(rid);
      command.Add("--self-contained");
      command.Add("false");
    }

    Console.WriteLine($"Publicando ma-hooks ({rid ?? "portavel"}) -> {outDir}");
    try
    {
      var exit = BuildEnvironment.Run("dotnet", repoRoot, [.. command]);
      if (exit != 0)
      {
        Console.Error.WriteLine($"dotnet publish falhou ({exit}).");
        return exit;
      }

      if (!File.Exists(Path.Combine(staging, Artifact)))
      {
        Console.Error.WriteLine($"{Artifact} nao foi gerado pelo publish.");
        return 1;
      }

      var setAside = PublishedFilesInstaller.Install(staging, outDir);
      if (setAside > 0)
        Console.WriteLine(
          $"{setAside} arquivo(s) estavam em uso e foram postos de lado; o novo binario vale a partir da proxima execucao.");

      Console.WriteLine($"OK: {Path.Combine(outDir, Artifact)}");
      return 0;
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      Console.Error.WriteLine($"instalacao do publish falhou: {exception.Message}");
      return 1;
    }
    finally
    {
      TryDelete(staging);
    }
  }

  private static void TryDelete(string directory)
  {
    try
    {
      if (Directory.Exists(directory))
        Directory.Delete(directory, recursive: true);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
    {
      Console.Error.WriteLine($"pasta temporaria do publish nao removida: {directory}");
    }
  }
}
