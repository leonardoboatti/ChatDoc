using ChatDoc.Api.Configuration;
using ChatDoc.Api.Storage;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace ChatDoc.Api.Documents;

/// <summary>
/// Indexa um PDF: extrai o texto, divide em trechos, gera um vetor (embedding) para cada trecho
/// e grava tudo no banco.
/// </summary>
public sealed class DocumentIngestionService(
    PdfTextExtractor extractor,
    TextChunker chunker,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IDocumentStore store,
    IOptions<AiOptions> aiOptions,
    ILogger<DocumentIngestionService> logger)
{
    private const int EmbeddingBatchSize = 32;

    public async Task<DocumentSummary> IngestAsync(string fileName, byte[] pdf, CancellationToken cancellationToken)
    {
        var pages = extractor.Extract(pdf);
        var chunks = chunker.Split(pages);

        if (chunks.Count == 0)
        {
            throw new DocumentProcessingException(
                "O PDF não tem texto que possa ser lido. Se for um documento digitalizado (imagem), ele precisaria de OCR.");
        }

        var expectedDimensions = aiOptions.Value.EmbeddingDimensions;
        var toStore = new List<ChunkToStore>(chunks.Count);

        foreach (var batch in chunks.Chunk(EmbeddingBatchSize))
        {
            var embeddings = await embeddingGenerator.GenerateAsync(
                batch.Select(chunk => chunk.Content),
                cancellationToken: cancellationToken);

            for (var i = 0; i < batch.Length; i++)
            {
                var vector = embeddings[i].Vector;
                if (vector.Length != expectedDimensions)
                {
                    throw new InvalidOperationException(
                        $"O modelo de embeddings gerou vetores de {vector.Length} dimensões, mas o banco espera {expectedDimensions}. " +
                        "Ajuste Ai:EmbeddingDimensions ou use outro modelo.");
                }

                toStore.Add(new ChunkToStore(batch[i].PageNumber, batch[i].ChunkIndex, batch[i].Content, vector));
            }
        }

        var document = await store.SaveAsync(
            fileName,
            pages.Count,
            aiOptions.Value.EmbeddingModelId,
            toStore,
            cancellationToken);

        logger.LogInformation(
            "Documento {FileName} indexado: {Pages} páginas, {Chunks} trechos, modelo {Model}",
            fileName, pages.Count, toStore.Count, aiOptions.Value.EmbeddingModelId);

        return document;
    }
}
