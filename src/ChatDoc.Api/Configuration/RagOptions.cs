namespace ChatDoc.Api.Configuration;

/// <summary>Parâmetros do RAG: como o texto é dividido e quantos trechos vão para o modelo.</summary>
public sealed class RagOptions
{
    public const string SectionName = "Rag";

    /// <summary>Tamanho máximo de cada trecho, em caracteres.</summary>
    public int ChunkSize { get; set; } = 1000;

    /// <summary>Quantos caracteres do fim de um trecho se repetem no começo do próximo.</summary>
    public int ChunkOverlap { get; set; } = 200;

    /// <summary>Quantos trechos mais parecidos com a pergunta são enviados ao modelo.</summary>
    public int TopK { get; set; } = 5;

    public float Temperature { get; set; } = 0.2f;

    public int MaxUploadMegabytes { get; set; } = 20;

    public int MaxQuestionLength { get; set; } = 2000;
}
