using ChatDoc.Api.Storage;

namespace ChatDoc.Tests.Fakes;

/// <summary>Implementação em memória do <see cref="IDocumentStore"/>, com busca por similaridade de cosseno.</summary>
public sealed class InMemoryDocumentStore : IDocumentStore
{
    private readonly List<(DocumentSummary Document, IReadOnlyList<ChunkToStore> Chunks)> _documents = [];

    public Task InitializeAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<DocumentSummary> SaveAsync(
        string fileName,
        int pageCount,
        string embeddingModel,
        IReadOnlyList<ChunkToStore> chunks,
        CancellationToken cancellationToken)
    {
        var document = new DocumentSummary(Guid.NewGuid(), fileName, pageCount, chunks.Count, embeddingModel, DateTimeOffset.UtcNow);
        _documents.Add((document, chunks));
        return Task.FromResult(document);
    }

    public Task<IReadOnlyList<DocumentSummary>> ListAsync(CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<DocumentSummary>>(_documents.Select(d => d.Document).ToList());

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(_documents.RemoveAll(d => d.Document.Id == id) > 0);

    public Task<IReadOnlyList<ChunkSearchResult>> SearchAsync(
        ReadOnlyMemory<float> queryEmbedding,
        string embeddingModel,
        int topK,
        CancellationToken cancellationToken)
    {
        var results = _documents
            .Where(d => d.Document.EmbeddingModel == embeddingModel)
            .SelectMany(d => d.Chunks.Select(c => new ChunkSearchResult(
                d.Document.Id,
                d.Document.FileName,
                c.PageNumber,
                c.Content,
                CosineSimilarity(queryEmbedding.Span, c.Embedding.Span))))
            .OrderByDescending(r => r.Score)
            .Take(topK)
            .ToList();

        return Task.FromResult<IReadOnlyList<ChunkSearchResult>>(results);
    }

    private static double CosineSimilarity(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        return normA == 0 || normB == 0 ? 0 : dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }
}
