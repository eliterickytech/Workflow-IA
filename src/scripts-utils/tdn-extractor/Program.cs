using System.Diagnostics;
using System.Text;
using PeopleBudget.ScriptsUtils.TdnExtractor;

Console.OutputEncoding = Encoding.UTF8;

string? parseError = ExtractorOptions.TryParse(args, Environment.GetEnvironmentVariable, out ExtractorOptions options);
if (options.Help)
{
    Console.WriteLine(ExtractorOptions.Usage);
    return 0;
}

if (parseError is not null)
{
    Console.Error.WriteLine($"ERRO: {parseError}\n");
    Console.Error.WriteLine(ExtractorOptions.Usage);
    return 2;
}

string output = Path.GetFullPath(options.Output!);
string dumpPath = Path.GetFullPath(options.Dump ?? Path.Combine(
    Path.GetTempPath(),
    $"tdn-dump-{options.PageIds[0]}{(options.PageIds.Count > 1 ? $"-multi{options.PageIds.Count}" : string.Empty)}.json"));
string? template = options.Template ?? SkillFiles.FindTemplate(Environment.CurrentDirectory);

Header($"tdn-extractor - raizes: {string.Join(' ', options.PageIds)}");
Console.WriteLine($"Dump JSON:       {dumpPath}");
Console.WriteLine($"MD output:       {output}");
Console.WriteLine($"Template:        {template ?? "(nao encontrado)"}");
Console.WriteLine($"Max depth:       {options.MaxDepth}");

if (!options.SkipConvert && (template is null || !File.Exists(template)))
{
    Console.Error.WriteLine("ERRO: template.md da skill nao encontrado; rode a partir do repositorio ou informe --template.");
    return 2;
}

string cookie = string.Empty;
if (options.NeedsCookie)
{
    cookie = options.Cookie ?? SkillFiles.PromptCookie();
    if (string.IsNullOrWhiteSpace(cookie))
    {
        Console.Error.WriteLine("ERRO: cookie nao informado (use --cookie, env TDN_COOKIE ou o prompt).");
        return 2;
    }
}

using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(60) };
TdnClient client = new(http, cookie, options.UserAgent, TimeSpan.FromSeconds(options.ThrottleSeconds));
List<string> failures = [];
int totalSteps = new[] { options.SkipExtract, options.SkipDownload, options.SkipConvert }.Count(skip => !skip);
int currentStep = 0;

TdnDump dump;
if (!options.SkipExtract)
{
    Step("Extracao via REST API");
    Stopwatch watch = Stopwatch.StartNew();
    dump = await new PageExtractor(client).ExtractAsync(options.PageIds, options.MaxDepth, !options.NoAttachments);
    dump.UserAgent = options.UserAgent ?? TdnClient.DefaultUserAgent;
    dump.Save(dumpPath);
    Console.WriteLine($"\n==> Dump salvo em {dumpPath} ({dump.Pages.Count} paginas, {dump.Attachments.Count} anexos) em {watch.Elapsed.TotalSeconds:0.0}s");
    if (dump.Pages.Count == 0)
    {
        Console.Error.WriteLine("[fatal] nenhuma pagina extraida; confira o cookie, o User-Agent e o pageId.");
        return 1;
    }
}
else if (File.Exists(dumpPath))
{
    Console.WriteLine("[info] etapa de extracao pulada (--skip-extract)");
    dump = TdnDump.Load(dumpPath);
}
else
{
    Console.Error.WriteLine($"[fatal] --skip-extract foi usado mas {dumpPath} nao existe.");
    return 1;
}

string imagesRoot = Path.Combine(output, "assets", "images");
if (!options.SkipDownload)
{
    Step("Download de anexos");
    DownloadSummary summary = await new AttachmentDownloader(client).DownloadAsync(dump, imagesRoot, !options.AllAttachments);
    if (summary.Failures.Count > 0 && summary.Downloaded == 0)
    {
        failures.Add($"download: {summary.Failures.Count} falha(s) e nenhum anexo baixado");
    }
}

if (!options.SkipConvert)
{
    Step("Conversao JSON -> .md v2 (imagens locais)");
    int written = new MarkdownWriter().Write(dump, output, File.ReadAllText(template!));
    if (written < dump.Pages.Count)
    {
        failures.Add($"convert: {dump.Pages.Count - written} pagina(s) nao gravada(s)");
    }
}

Header("Sumario");
Console.WriteLine($"Dump JSON:       {dumpPath}");
Console.WriteLine($"MD output:       {output}");
Console.WriteLine($".md gerados:     {(Directory.Exists(output) ? Directory.EnumerateFiles(output, "*.md", SearchOption.AllDirectories).Count() : 0)}");
Console.WriteLine($"anexos no disco: {(Directory.Exists(imagesRoot) ? Directory.EnumerateFiles(imagesRoot, "*", SearchOption.AllDirectories).Count() : 0)}");

if (failures.Count > 0)
{
    Console.WriteLine($"\nFALHAS ({failures.Count}):");
    failures.ForEach(failure => Console.WriteLine($"  - {failure}"));
    return 1;
}

Console.WriteLine("\nOK - extracao concluida.");
return 0;

void Header(string message)
{
    string line = new('=', 72);
    Console.WriteLine($"\n{line}\n  {message}\n{line}");
}

void Step(string message) => Console.WriteLine($"\n>>> [{++currentStep}/{totalSteps}] {message}\n");
