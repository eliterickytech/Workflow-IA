using System.Globalization;
using PeopleBudget.ScriptsUtils.StartWorkflowAi;

string? installTarget = args
    .FirstOrDefault(argument => argument.StartsWith(SelfUpdater.InstallOverSwitch, StringComparison.OrdinalIgnoreCase))
    ?[SelfUpdater.InstallOverSwitch.Length..];

if (!string.IsNullOrWhiteSpace(installTarget))
{
    string? afterProcess = args
        .FirstOrDefault(argument => argument.StartsWith(SelfUpdater.AfterProcessSwitch, StringComparison.OrdinalIgnoreCase))
        ?[SelfUpdater.AfterProcessSwitch.Length..];

    _ = int.TryParse(afterProcess, NumberStyles.Integer, CultureInfo.InvariantCulture, out int afterProcessId);

    return SelfUpdater.InstallOver(installTarget, afterProcessId);
}

string? explicitRoot = args.FirstOrDefault(argument => argument.StartsWith("--root=", StringComparison.OrdinalIgnoreCase))?["--root=".Length..];
string? repositoryRoot = RepositoryLocator.Resolve(explicitRoot);

if (repositoryRoot is null)
{
    Console.Error.WriteLine("Nao encontrei PeopleBudget.Orchestrator.sln. Use --root=<caminho do repositorio>.");
    return 2;
}

IReadOnlyList<ServiceDefinition> catalog = ServiceLauncher.BuildCatalog(repositoryRoot);
HashSet<string> selectors = args
    .Where(argument => !argument.StartsWith("--", StringComparison.Ordinal))
    .Select(argument => argument.ToLowerInvariant())
    .ToHashSet();

List<ServiceDefinition> selected = selectors.Count == 0
    ? [.. catalog]
    : [.. catalog.Where(service => selectors.Contains(service.Key))];

if (selected.Count == 0)
{
    Console.Error.WriteLine($"Uso: start-workflow-ai.exe [api] [rag] [front] [worker] [--root=<caminho>] [--no-publish] [--desktop]   (padrao: {string.Join(" ", catalog.Select(service => service.Key))})");
    return 2;
}

Console.WriteLine($"Iniciando servicos do workflow-ai em {repositoryRoot}");

bool skipPublish = args.Any(argument => argument.Equals("--no-publish", StringComparison.OrdinalIgnoreCase));
bool fullBundle = args.Any(argument => argument.Equals("--desktop", StringComparison.OrdinalIgnoreCase));

UpdateSelf(repositoryRoot, skipPublish);

LaunchedWindows windows = LaunchedWindows.Load();
if (!fullBundle)
{
    StopServices(selected, windows);
}

PublishArtifacts(repositoryRoot, skipPublish, fullBundle);

if (fullBundle)
{
    Console.WriteLine("Modo --desktop: publicacao concluida. Nenhum servico foi iniciado.");
    return 0;
}

WarnMissingFrontendDependencies(repositoryRoot, selected);

List<ServiceStartResult> results = [];
foreach (ServiceDefinition service in selected)
{
    Console.WriteLine(service.Port > 0
        ? $"  {service.DisplayName}: aguardando porta {service.Port}..."
        : $"  {service.DisplayName}: iniciando...");
    ServiceStartResult result = ServiceLauncher.Start(service, windows);
    results.Add(result);

    if (result.Started)
    {
        Console.WriteLine($"  {service.DisplayName}: no ar em {service.Url}");
    }
    else
    {
        Console.Error.WriteLine($"  {service.DisplayName}: falhou - {result.Error}");
    }
}

if (results.Exists(result => result.Started && result.Service.Key == "api"))
{
    WorkspaceMaterializer.Run(repositoryRoot);
}

bool hasFailure = results.Exists(result => !result.Started);
Console.WriteLine(hasFailure ? "Concluido com falhas." : "Concluido. As janelas dos servicos seguem abertas.");
return hasFailure ? 1 : 0;

/// <summary>
/// Derruba os servicos selecionados que estiverem de pe, antes da publicacao: a subida seguinte
/// sempre roda o codigo atual, nunca um processo antigo preservado por "ja estava no ar".
/// </summary>
static void StopServices(IReadOnlyList<ServiceDefinition> selected, LaunchedWindows windows)
{
    Console.WriteLine("  Derrubando os servicos que estiverem de pe...");

    foreach (ServiceDefinition service in selected)
    {
        if (!ServiceStopper.Stop(service, windows))
        {
            Console.Error.WriteLine($"  {service.DisplayName}: segue de pe depois da tentativa de derrubar.");
        }
    }
}

/// <summary>
/// Keeps this utility current before it publishes anything else. It republishes ma-hooks and
/// ma-hooks on every start exactly so no stale binary keeps running old behaviour — the same
/// rule has to apply to itself, or the tool that guards against rot is the one that rots.
/// </summary>
static void UpdateSelf(string repositoryRoot, bool skipPublish)
{
    SelfUpdateDecision decision = SelfUpdater.Decide(repositoryRoot, Environment.ProcessPath);

    if (!decision.Needed || decision.ExecutablePath is null)
    {
        return;
    }

    if (skipPublish)
    {
        Console.WriteLine(
            $"  Utilitario de inicializacao: fontes de {decision.NewestSourceWrittenAt:dd/MM HH:mm} sao mais novos que "
            + $"o executavel de {decision.ExecutableWrittenAt:dd/MM HH:mm}; --no-publish mantem o antigo.");
        return;
    }

    Console.WriteLine(
        $"  Utilitario de inicializacao: executavel de {decision.ExecutableWrittenAt:dd/MM HH:mm} esta atras dos "
        + $"fontes de {decision.NewestSourceWrittenAt:dd/MM HH:mm}; republicando...");

    string? error = SelfUpdater.Republish(repositoryRoot, decision.ExecutablePath);

    Console.WriteLine(error is null
        ? "  Utilitario de inicializacao: nova versao publicada. A troca do executavel acontece quando esta execucao terminar; a proxima ja usa a nova."
        : $"  Utilitario de inicializacao: nao consegui atualizar - {error}. Seguindo com o executavel atual.");
}

/// <summary>
/// Publica os binarios que processos externos consomem. Em <paramref name="fullBundle"/> —
/// modo <c>--desktop</c> — publica tambem backend, worker e o build de producao do frontend:
/// o pacote leva binario, e "compila ao subir" nao serve para a maquina do usuario.
/// </summary>
static void PublishArtifacts(string repositoryRoot, bool skipPublish, bool fullBundle = false)
{
    IReadOnlyList<ArtifactDefinition> artifacts = ArtifactPublisher.BuildCatalog(repositoryRoot, fullBundle);

    if (fullBundle)
        Console.WriteLine($"  Modo --desktop: publicando {artifacts.Count} artefatos (backend, worker, frontend, ma-hooks).");

    if (skipPublish)
    {
        Console.WriteLine("  publicacao pulada (--no-publish); os binarios em disco seguem os da ultima publicacao.");
        foreach (ArtifactDefinition artifact in artifacts)
        {
            DateTime? existing = ArtifactPublisher.ExistingTimestamp(artifact);
            Console.WriteLine(existing is null
                ? $"    {artifact.DisplayName}: ausente"
                : $"    {artifact.DisplayName}: de {existing:dd/MM/yyyy HH:mm}");
        }

        return;
    }

    foreach (ArtifactDefinition artifact in artifacts)
    {
        Console.WriteLine($"  {artifact.DisplayName}: publicando...");
        ArtifactPublishResult result = ArtifactPublisher.Publish(artifact, repositoryRoot);

        if (result.Published)
        {
            Console.WriteLine($"  {artifact.DisplayName}: publicado em {result.WrittenAt:dd/MM/yyyy HH:mm}");
            continue;
        }

        Console.Error.WriteLine($"  {artifact.DisplayName}: falhou - {result.Error}");
        if (artifact.FailureHint is not null)
        {
            Console.Error.WriteLine($"    {artifact.FailureHint}");
        }

        DateTime? stale = ArtifactPublisher.ExistingTimestamp(artifact);
        Console.Error.WriteLine(stale is null
            ? "    ATENCAO: nao ha binario publicado; o recurso ficara indisponivel."
            : $"    ATENCAO: seguira valendo o binario antigo, de {stale:dd/MM/yyyy HH:mm}.");
    }
}

static void WarnMissingFrontendDependencies(string repositoryRoot, IReadOnlyList<ServiceDefinition> selected)
{
    bool frontendSelected = selected.Any(service => service.Key == "front");
    if (!frontendSelected)
    {
        return;
    }

    string modules = Path.Combine(repositoryRoot, "src", "frontend", "node_modules");
    if (!Directory.Exists(modules))
    {
        Console.WriteLine("  aviso: src/frontend/node_modules ausente; rode 'npm install' antes do vite subir.");
    }
}
