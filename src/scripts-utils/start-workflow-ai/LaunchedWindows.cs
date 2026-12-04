using System.Diagnostics;
using System.Globalization;

namespace PeopleBudget.ScriptsUtils.StartWorkflowAi;

/// <summary>
/// Janelas de console que este utilitario abriu, uma por servico, guardadas em
/// <c>~/.peoplebudget/start-workflow-ai/windows.txt</c> para a proxima subida derruba-las.
///
/// <para>Derrubar so quem escuta na porta encerra o servico, mas deixa a janela do <c>cmd /k</c>
/// aberta e vazia: como toda subida agora reinicia tudo, cada execucao somaria quatro janelas
/// mortas. Encerrar a arvore do <c>cmd</c> que o proprio utilitario abriu leva junto o
/// <c>dotnet run</c>, o servico e a janela.</para>
///
/// <para>O PID sozinho nao prova nada: o Windows reaproveita numeros. A entrada so vale quando o
/// processo com aquele PID e um <c>cmd</c> e comecou no mesmo instante gravado; qualquer outra
/// coisa e tratada como janela que ja nao existe.</para>
/// </summary>
internal sealed class LaunchedWindows
{
    private static readonly TimeSpan StartTimeTolerance = TimeSpan.FromSeconds(1);

    private readonly string _path;
    private readonly Dictionary<string, (int ProcessId, DateTime StartedAtUtc)> _entries;

    private LaunchedWindows(string path, Dictionary<string, (int, DateTime)> entries)
    {
        _path = path;
        _entries = entries;
    }

    /// <summary>Le o registro; arquivo ausente ou ilegivel vira registro vazio.</summary>
    public static LaunchedWindows Load()
    {
        string path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".peoplebudget", "start-workflow-ai", "windows.txt");
        Dictionary<string, (int, DateTime)> entries = new(StringComparer.Ordinal);

        try
        {
            if (File.Exists(path))
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length == 3
                        && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int processId)
                        && long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks))
                    {
                        entries[parts[0]] = (processId, new DateTime(ticks, DateTimeKind.Utc));
                    }
                }
            }
        }
        catch (Exception)
        {
            entries.Clear();
        }

        return new LaunchedWindows(path, entries);
    }

    /// <summary>A janela aberta para o servico na subida anterior, se ela ainda existe.</summary>
    /// <param name="key">Chave do servico.</param>
    public Process? Find(string key)
    {
        if (!_entries.TryGetValue(key, out (int ProcessId, DateTime StartedAtUtc) entry))
            return null;

        try
        {
            Process process = Process.GetProcessById(entry.ProcessId);
            bool same = process.ProcessName.Equals("cmd", StringComparison.OrdinalIgnoreCase)
                && (process.StartTime.ToUniversalTime() - entry.StartedAtUtc).Duration() <= StartTimeTolerance;

            if (same)
                return process;

            process.Dispose();
            return null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Guarda a janela recem-aberta do servico.</summary>
    /// <param name="key">Chave do servico.</param>
    /// <param name="process">Processo do <c>cmd</c> aberto.</param>
    public void Record(string key, Process process)
    {
        try
        {
            _entries[key] = (process.Id, process.StartTime.ToUniversalTime());
            Save();
        }
        catch (Exception)
        {
            _entries.Remove(key);
        }
    }

    /// <summary>Esquece a janela do servico, depois de derrubada.</summary>
    /// <param name="key">Chave do servico.</param>
    public void Forget(string key)
    {
        if (_entries.Remove(key))
            Save();
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllLines(_path, _entries.Select(entry =>
                string.Create(CultureInfo.InvariantCulture, $"{entry.Key} {entry.Value.ProcessId} {entry.Value.StartedAtUtc.Ticks}")));
        }
        catch (Exception)
        {
        }
    }
}
