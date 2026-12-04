using System.Globalization;

namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>
/// Opcoes de linha de comando. Mesmos nomes do run.py que este utilitario substitui, para
/// que quem ja usava a skill nao precise reaprender.
/// </summary>
internal sealed class ExtractorOptions
{
    public List<string> PageIds { get; } = [];

    public string? Output { get; set; }

    public string? Dump { get; set; }

    public string? Cookie { get; set; }

    public string? UserAgent { get; set; }

    public string? Template { get; set; }

    public int MaxDepth { get; set; } = 10;

    public double ThrottleSeconds { get; set; }

    public bool SkipExtract { get; set; }

    public bool SkipDownload { get; set; }

    public bool SkipConvert { get; set; }

    public bool NoAttachments { get; set; }

    public bool AllAttachments { get; set; }

    public bool Help { get; set; }

    /// <summary>Etapas que falam com o TDN e por isso exigem cookie.</summary>
    public bool NeedsCookie => !SkipExtract || !SkipDownload;

    /// <summary>Texto de ajuda.</summary>
    public const string Usage = """
        tdn-extractor - extrai paginas do TDN (Confluence) para Markdown v2

        Uso:
          dotnet run --project src/scripts-utils/tdn-extractor -- --page-id <id> [<id> ...] --output <pasta> [opcoes]

        Obrigatorios:
          --page-id <id...>     Um ou mais pageIds raiz; cada um vira uma raiz independente
          --output <pasta>      Destino dos .md (ex.: .ai/<slug>/stack/business-rules)

        Opcoes:
          --cookie <valor>      Cookie de sessao (padrao: env TDN_COOKIE, senao pergunta)
          --user-agent <ua>     User-Agent do navegador que gerou o cf_clearance (env TDN_USER_AGENT)
          --dump <arquivo>      JSON intermediario (padrao: pasta temporaria)
          --template <arquivo>  Envelope do .md (padrao: template.md da skill)
          --max-depth <n>       Profundidade maxima (padrao: 10)
          --throttle <seg>      Pausa antes de cada requisicao, contra o rate limit (env TDN_THROTTLE)
          --no-attachments      Nao coleta metadados de anexos
          --all-attachments     Baixa todos os anexos, nao so imagens
          --skip-extract        Reaproveita o dump existente
          --skip-download       Nao baixa anexos
          --skip-convert        Nao gera os .md
        """;

    /// <summary>Interpreta os argumentos. Devolve a mensagem de erro, ou null se validos.</summary>
    /// <param name="args">Argumentos da linha de comando.</param>
    /// <param name="environment">Leitura de variavel de ambiente; os testes a substituem.</param>
    /// <param name="options">Opcoes interpretadas.</param>
    public static string? TryParse(IReadOnlyList<string> args, Func<string, string?> environment, out ExtractorOptions options)
    {
        options = new ExtractorOptions
        {
            Cookie = NullIfBlank(environment("TDN_COOKIE")),
            UserAgent = NullIfBlank(environment("TDN_USER_AGENT")),
        };

        if (double.TryParse(environment("TDN_THROTTLE"), NumberStyles.Float, CultureInfo.InvariantCulture, out double envThrottle))
        {
            options.ThrottleSeconds = envThrottle;
        }

        for (int index = 0; index < args.Count; index++)
        {
            string argument = args[index];
            switch (argument)
            {
                case "--page-id":
                    while (index + 1 < args.Count && !args[index + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        options.PageIds.Add(args[++index]);
                    }

                    break;
                case "--output":
                case "--dump":
                case "--cookie":
                case "--user-agent":
                case "--template":
                case "--max-depth":
                case "--throttle":
                    if (index + 1 >= args.Count)
                    {
                        return $"{argument} exige um valor.";
                    }

                    string? error = Assign(options, argument, args[++index]);
                    if (error is not null)
                    {
                        return error;
                    }

                    break;
                case "--skip-extract":
                    options.SkipExtract = true;
                    break;
                case "--skip-download":
                    options.SkipDownload = true;
                    break;
                case "--skip-convert":
                    options.SkipConvert = true;
                    break;
                case "--no-attachments":
                    options.NoAttachments = true;
                    break;
                case "--all-attachments":
                    options.AllAttachments = true;
                    break;
                case "--help" or "-h":
                    options.Help = true;
                    return null;
                default:
                    return $"argumento desconhecido: {argument}";
            }
        }

        if (options.PageIds.Count == 0)
        {
            return "--page-id e obrigatorio.";
        }

        if (string.IsNullOrWhiteSpace(options.Output))
        {
            return "--output e obrigatorio: o destino depende do projeto ativo (.ai/<slug>/stack/business-rules).";
        }

        return null;
    }

    private static string? Assign(ExtractorOptions options, string argument, string value)
    {
        switch (argument)
        {
            case "--output":
                options.Output = value;
                break;
            case "--dump":
                options.Dump = value;
                break;
            case "--cookie":
                options.Cookie = value;
                break;
            case "--user-agent":
                options.UserAgent = value;
                break;
            case "--template":
                options.Template = value;
                break;
            case "--max-depth":
                if (!int.TryParse(value, out int depth) || depth < 0)
                {
                    return $"--max-depth invalido: {value}";
                }

                options.MaxDepth = depth;
                break;
            case "--throttle":
                if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) || seconds < 0)
                {
                    return $"--throttle invalido: {value}";
                }

                options.ThrottleSeconds = seconds;
                break;
        }

        return null;
    }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
