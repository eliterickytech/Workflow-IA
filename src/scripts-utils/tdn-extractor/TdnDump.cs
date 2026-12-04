using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PeopleBudget.ScriptsUtils.TdnExtractor;

/// <summary>
/// Dump intermediario entre a extracao e as demais etapas. Mesmo formato (schema_version 2)
/// que o extract.py gravava, para que dumps antigos continuem convertendo.
/// </summary>
internal sealed class TdnDump
{
    public int SchemaVersion { get; set; } = 2;

    public List<string> RootIds { get; set; } = [];

    /// <summary>Primeira raiz, mantida por compatibilidade com dumps de raiz unica.</summary>
    public string? RootId { get; set; }

    public string BaseUrl { get; set; } = TdnClient.DefaultBaseUrl;

    public string? ExtractedAt { get; set; }

    public string? UserAgent { get; set; }

    public Dictionary<string, TdnPage> Pages { get; set; } = [];

    public List<TdnAttachment> Attachments { get; set; } = [];

    /// <summary>
    /// Corpo das paginas alvo de macro include, por chave "espaco::titulo". Opcional: a
    /// conversao so o usa quando o dump o traz.
    /// </summary>
    public Dictionary<string, string>? Includes { get; set; }

    public TdnDumpStats? Stats { get; set; }

    /// <summary>Opcoes de serializacao: snake_case e acentos legiveis no arquivo.</summary>
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Le um dump do disco.</summary>
    /// <param name="path">Caminho do arquivo JSON.</param>
    public static TdnDump Load(string path)
        => JsonSerializer.Deserialize<TdnDump>(File.ReadAllText(path), JsonOptions)
           ?? throw new InvalidDataException($"dump vazio: {path}");

    /// <summary>Grava o dump no disco, criando a pasta se preciso.</summary>
    /// <param name="path">Caminho do arquivo JSON.</param>
    public void Save(string path)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
    }
}

/// <summary>Uma pagina do Confluence, ja reduzida ao que a conversao usa.</summary>
internal sealed class TdnPage
{
    public string? Id { get; set; }

    public string? Title { get; set; }

    public string? Type { get; set; }

    public string? SpaceKey { get; set; }

    public string? RootId { get; set; }

    public List<TdnAncestor> Ancestors { get; set; } = [];

    public TdnVersion? Version { get; set; }

    public List<string?> Labels { get; set; } = [];

    public string? BodyStorage { get; set; }

    [JsonPropertyName("_links")]
    public JsonElement? Links { get; set; }
}

/// <summary>Pagina-pai na cadeia ate a raiz do espaco.</summary>
internal sealed class TdnAncestor
{
    public string? Id { get; set; }

    public string? Title { get; set; }
}

/// <summary>Versao corrente da pagina.</summary>
internal sealed class TdnVersion
{
    public int? Number { get; set; }

    public string? When { get; set; }

    public string? By { get; set; }
}

/// <summary>Metadados de um anexo de pagina.</summary>
internal sealed class TdnAttachment
{
    public string? PageId { get; set; }

    public string? Id { get; set; }

    public string? Title { get; set; }

    public string? MediaType { get; set; }

    public long? FileSize { get; set; }

    public string? DownloadPath { get; set; }

    public string? VersionWhen { get; set; }
}

/// <summary>Totais do dump, para leitura rapida.</summary>
internal sealed class TdnDumpStats
{
    public int TotalPages { get; set; }

    public int TotalAttachments { get; set; }

    public int TotalRoots { get; set; }
}
