using System.Text;

namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>Localizacao dos arquivos da skill e leitura do cookie pelo console.</summary>
internal static class SkillFiles
{
    /// <summary>Caminho do template dentro da pasta de skills de um projeto
    /// (<c>.ai/&lt;slug&gt;/skills/tdn-business-rules-extractor/template.md</c>, RIC-281).</summary>
    public static readonly string TemplateRelativePath = Path.Combine("skills", "tdn-business-rules-extractor", "template.md");

    /// <summary>
    /// Sobe a partir de <paramref name="startDirectory"/> ate achar um repositorio com <c>.ai/</c>
    /// e devolve o template da skill no primeiro projeto que o tenha materializado.
    /// Devolve null fora do repositorio ou sem sincronizacao feita.
    /// </summary>
    /// <param name="startDirectory">Pasta de partida, normalmente a atual.</param>
    public static string? FindTemplate(string startDirectory)
    {
        for (DirectoryInfo? directory = new(startDirectory); directory is not null; directory = directory.Parent)
        {
            string aiRoot = Path.Combine(directory.FullName, ".ai");
            if (!Directory.Exists(aiRoot))
            {
                continue;
            }

            string? candidate = Directory.GetDirectories(aiRoot)
                .Select(area => Path.Combine(area, TemplateRelativePath))
                .OrderBy(path => path, StringComparer.Ordinal)
                .FirstOrDefault(File.Exists);
            if (candidate is not null)
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Pede o cookie sem ecoar o que e digitado. Com a entrada redirecionada, le a linha
    /// inteira: nao ha teclado para esconder.
    /// </summary>
    public static string PromptCookie()
    {
        Console.WriteLine(
            "\nCookie de sessao TDN nao encontrado em --cookie nem em TDN_COOKIE.\n"
            + "Cole o cookie agora (input ocultado). Para obter:\n"
            + "  1. Chrome -> https://tdn.totvs.com (logado)\n"
            + "  2. F12 -> Application -> Cookies -> https://tdn.totvs.com\n"
            + "  3. Copie pares 'nome=valor' (JSESSIONID, CF_Authorization, cf_clearance, seraph.confluence)\n");
        Console.Write("Cookie: ");

        if (Console.IsInputRedirected)
        {
            return (Console.ReadLine() ?? string.Empty).Trim();
        }

        StringBuilder cookie = new();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                break;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (cookie.Length > 0)
                {
                    cookie.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                cookie.Append(key.KeyChar);
            }
        }

        Console.WriteLine();
        return cookie.ToString().Trim();
    }
}
