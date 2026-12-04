using ChatDoc.Api.Configuration;
using ChatDoc.Api.Storage;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace ChatDoc.Api.Chat;

public sealed record SourceReference(int Number, Guid DocumentId, string FileName, int PageNumber, string Excerpt, double Score);

public sealed record ChatAnswer(string Answer, IReadOnlyList<SourceReference> Sources);

/// <summary>
/// Responde uma pergunta com RAG: transforma a pergunta em vetor, busca os trechos mais
/// parecidos no banco e pede ao modelo uma resposta baseada só nesses trechos.
/// </summary>
public sealed class ChatService(
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IChatClient chatClient,
    IDocumentStore store,
    IOptions<AiOptions> aiOptions,
    IOptions<RagOptions> ragOptions)
{
    public const string NoDocumentsAnswer =
        "Não encontrei documentos para consultar. Envie um PDF antes de fazer perguntas.";

    private const int ExcerptLength = 300;

    public async Task<ChatAnswer> AskAsync(string question, CancellationToken cancellationToken)
    {
        var queryEmbedding = await embeddingGenerator.GenerateVectorAsync(question, cancellationToken: cancellationToken);

        var results = await store.SearchAsync(
            queryEmbedding,
            aiOptions.Value.EmbeddingModelId,
            ragOptions.Value.TopK,
            cancellationToken);

        if (results.Count == 0)
        {
            return new ChatAnswer(NoDocumentsAnswer, []);
        }

        var response = await chatClient.GetResponseAsync(
            PromptBuilder.Build(question, results),
            new ChatOptions { Temperature = ragOptions.Value.Temperature },
            cancellationToken);

        var sources = results
            .Select((result, index) => new SourceReference(
                index + 1,
                result.DocumentId,
                result.FileName,
                result.PageNumber,
                Truncate(result.Content, ExcerptLength),
                Math.Round(result.Score, 3)))
            .ToList();

        return new ChatAnswer(response.Text.Trim(), sources);
    }

    private static string Truncate(string text, int length) =>
        text.Length <= length ? text : string.Concat(text.AsSpan(0, length).TrimEnd(), "...");
}
