namespace ChatDoc.Api.Storage;

public sealed record DocumentSummary(
    Guid Id,
    string FileName,
    int PageCount,
    int ChunkCount,
    string EmbeddingModel,
    DateTimeOffset UploadedAt);

public sealed record ChunkToStore(int PageNumber, int ChunkIndex, string Content, ReadOnlyMemory<float> Embedding);

public sealed record ChunkSearchResult(Guid DocumentId, string FileName, int PageNumber, string Content, double Score);

/// <summary>Guarda documentos e trechos com seus vetores, e busca os trechos mais parecidos com uma pergunta.</summary>
public interface IDocumentStore
{
    Task InitializeAsync(CancellationToken cancellationToken);

    Task<DocumentSummary> SaveAsync(
        string fileName,
        int pageCount,
        string embeddingModel,
        IReadOnlyList<ChunkToStore> chunks,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<DocumentSummary>> ListAsync(CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Retorna os <paramref name="topK"/> trechos mais próximos, só entre documentos do <paramref name="embeddingModel"/>.</summary>
    Task<IReadOnlyList<ChunkSearchResult>> SearchAsync(
        ReadOnlyMemory<float> queryEmbedding,
        string embeddingModel,
        int topK,
        CancellationToken cancellationToken);
}
