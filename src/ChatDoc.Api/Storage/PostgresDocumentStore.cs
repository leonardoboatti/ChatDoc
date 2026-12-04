using ChatDoc.Api.Configuration;
using Microsoft.Extensions.Options;
using Npgsql;
using Pgvector;

namespace ChatDoc.Api.Storage;

/// <summary>
/// Armazenamento em PostgreSQL com a extensão pgvector. A busca usa distância de cosseno
/// (operador <c>&lt;=&gt;</c>) com índice HNSW.
/// </summary>
public sealed class PostgresDocumentStore(NpgsqlDataSource dataSource, IOptions<AiOptions> aiOptions) : IDocumentStore
{
    private readonly int _dimensions = aiOptions.Value.EmbeddingDimensions;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        await using (var command = new NpgsqlCommand("CREATE EXTENSION IF NOT EXISTS vector", connection))
        {
            await command.ExecuteNonQueryAsync(cancellationToken);
            await connection.ReloadTypesAsync(cancellationToken);
        }

        // _dimensions é um int validado na inicialização, por isso pode entrar direto no DDL.
        var schema = $"""
            CREATE TABLE IF NOT EXISTS documents (
                id              uuid PRIMARY KEY,
                file_name       text        NOT NULL,
                page_count      int         NOT NULL,
                embedding_model text        NOT NULL,
                uploaded_at     timestamptz NOT NULL DEFAULT now()
            );

            CREATE TABLE IF NOT EXISTS chunks (
                id          bigserial PRIMARY KEY,
                document_id uuid NOT NULL REFERENCES documents (id) ON DELETE CASCADE,
                page_number int  NOT NULL,
                chunk_index int  NOT NULL,
                content     text NOT NULL,
                embedding   vector({_dimensions}) NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_chunks_document ON chunks (document_id);
            CREATE INDEX IF NOT EXISTS ix_chunks_embedding ON chunks USING hnsw (embedding vector_cosine_ops);
            """;

        await using (var connection = await dataSource.OpenConnectionAsync(cancellationToken))
        {
            await using (var command = new NpgsqlCommand(schema, connection))
            {
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await EnsureDimensionsMatchAsync(connection, cancellationToken);
        }
    }

    public async Task<DocumentSummary> SaveAsync(
        string fileName,
        int pageCount,
        string embeddingModel,
        IReadOnlyList<ChunkToStore> chunks,
        CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        DateTimeOffset uploadedAt;
        await using (var command = new NpgsqlCommand(
            """
            INSERT INTO documents (id, file_name, page_count, embedding_model)
            VALUES (@id, @file_name, @page_count, @embedding_model)
            RETURNING uploaded_at
            """, connection, transaction))
        {
            command.Parameters.AddWithValue("id", id);
            command.Parameters.AddWithValue("file_name", fileName);
            command.Parameters.AddWithValue("page_count", pageCount);
            command.Parameters.AddWithValue("embedding_model", embeddingModel);
            uploadedAt = (DateTime)(await command.ExecuteScalarAsync(cancellationToken))!;
        }

        await using (var command = new NpgsqlCommand(
            """
            INSERT INTO chunks (document_id, page_number, chunk_index, content, embedding)
            VALUES (@document_id, @page_number, @chunk_index, @content, @embedding)
            """, connection, transaction))
        {
            var documentId = command.Parameters.AddWithValue("document_id", id);
            var pageNumber = command.Parameters.Add(new NpgsqlParameter<int>("page_number", 0));
            var chunkIndex = command.Parameters.Add(new NpgsqlParameter<int>("chunk_index", 0));
            var content = command.Parameters.Add(new NpgsqlParameter<string>("content", string.Empty));
            var embedding = command.Parameters.AddWithValue("embedding", new Vector(new float[_dimensions]));
            await command.PrepareAsync(cancellationToken);

            foreach (var chunk in chunks)
            {
                pageNumber.Value = chunk.PageNumber;
                chunkIndex.Value = chunk.ChunkIndex;
                content.Value = chunk.Content;
                embedding.Value = new Vector(chunk.Embedding);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);

        return new DocumentSummary(id, fileName, pageCount, chunks.Count, embeddingModel, uploadedAt);
    }

    public async Task<IReadOnlyList<DocumentSummary>> ListAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT d.id, d.file_name, d.page_count, count(c.id)::int, d.embedding_model, d.uploaded_at
            FROM documents d
            LEFT JOIN chunks c ON c.document_id = d.id
            GROUP BY d.id
            ORDER BY d.uploaded_at DESC
            """;

        await using var command = dataSource.CreateCommand(sql);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var documents = new List<DocumentSummary>();
        while (await reader.ReadAsync(cancellationToken))
        {
            documents.Add(new DocumentSummary(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetInt32(3),
                reader.GetString(4),
                reader.GetFieldValue<DateTimeOffset>(5)));
        }

        return documents;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand("DELETE FROM documents WHERE id = @id");
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<IReadOnlyList<ChunkSearchResult>> SearchAsync(
        ReadOnlyMemory<float> queryEmbedding,
        string embeddingModel,
        int topK,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT c.document_id, d.file_name, c.page_number, c.content, 1 - (c.embedding <=> @query) AS score
            FROM chunks c
            JOIN documents d ON d.id = c.document_id
            WHERE d.embedding_model = @embedding_model
            ORDER BY c.embedding <=> @query
            LIMIT @top_k
            """;

        await using var command = dataSource.CreateCommand(sql);
        command.Parameters.AddWithValue("query", new Vector(queryEmbedding));
        command.Parameters.AddWithValue("embedding_model", embeddingModel);
        command.Parameters.AddWithValue("top_k", topK);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        var results = new List<ChunkSearchResult>();
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new ChunkSearchResult(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetString(3),
                reader.GetDouble(4)));
        }

        return results;
    }

    /// <summary>Evita erro confuso na hora do upload se a tabela foi criada com outro tamanho de vetor.</summary>
    private async Task EnsureDimensionsMatchAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(
            """
            SELECT atttypmod
            FROM pg_attribute
            WHERE attrelid = 'chunks'::regclass AND attname = 'embedding'
            """, connection);

        var existing = (int)(await command.ExecuteScalarAsync(cancellationToken))!;
        if (existing != _dimensions)
        {
            throw new InvalidOperationException(
                $"A tabela chunks usa vetores de {existing} dimensões, mas Ai:EmbeddingDimensions está em {_dimensions}. " +
                "Ajuste a configuração ou recrie o banco.");
        }
    }
}
