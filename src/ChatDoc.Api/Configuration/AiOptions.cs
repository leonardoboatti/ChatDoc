namespace ChatDoc.Api.Configuration;

public enum AiProvider
{
    Ollama,
    OpenAI
}

/// <summary>
/// Configuração do provedor de IA. Trocar o <see cref="Provider"/> muda o modelo
/// usado no chat e nos embeddings sem alterar código.
/// </summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    public AiProvider Provider { get; set; } = AiProvider.Ollama;

    /// <summary>
    /// Tamanho dos vetores gravados no banco. Os dois provedores precisam gerar
    /// vetores deste tamanho (nomic-embed-text gera 768; a OpenAI aceita 768 por parâmetro).
    /// </summary>
    public int EmbeddingDimensions { get; set; } = 768;

    public OllamaOptions Ollama { get; set; } = new();

    public OpenAIOptions OpenAI { get; set; } = new();

    public string ChatModel => Provider == AiProvider.Ollama ? Ollama.ChatModel : OpenAI.ChatModel;

    public string EmbeddingModel => Provider == AiProvider.Ollama ? Ollama.EmbeddingModel : OpenAI.EmbeddingModel;

    /// <summary>
    /// Identifica de onde vieram os vetores. Vetores de modelos diferentes não são comparáveis,
    /// então a busca considera apenas documentos indexados com o modelo atual.
    /// </summary>
    public string EmbeddingModelId => $"{Provider}:{EmbeddingModel}".ToLowerInvariant();
}

public sealed class OllamaOptions
{
    public string Endpoint { get; set; } = "http://localhost:11434";

    public string ChatModel { get; set; } = "llama3.2:3b";

    public string EmbeddingModel { get; set; } = "nomic-embed-text";

    /// <summary>Modelos locais rodando só em CPU podem demorar para responder.</summary>
    public int TimeoutSeconds { get; set; } = 300;
}

public sealed class OpenAIOptions
{
    /// <summary>Nunca coloque a chave no appsettings. Use a variável de ambiente Ai__OpenAI__ApiKey.</summary>
    public string ApiKey { get; set; } = string.Empty;

    public string ChatModel { get; set; } = "gpt-4.1-mini";

    public string EmbeddingModel { get; set; } = "text-embedding-3-small";
}
