using ChatDoc.Api.Configuration;
using ChatDoc.Api.Storage;
using Microsoft.Extensions.Options;
using Npgsql;
using Pgvector.Npgsql;

namespace ChatDoc.Tests;

/// <summary>Roda só quando a variável CHATDOC_TEST_POSTGRES aponta para um PostgreSQL com pgvector.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public const string Variable = "CHATDOC_TEST_POSTGRES";

    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
        {
            Skip = $"Defina {Variable} para rodar os testes com PostgreSQL.";
        }
    }
}

public class PostgresDocumentStoreTests
{
    private const int Dimensions = 3;
    private const string Model = "teste:modelo";

    private static async Task<PostgresDocumentStore> CreateStoreAsync()
    {
        var builder = new NpgsqlDataSourceBuilder(Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable));
        builder.UseVector();
        var dataSource = builder.Build();

        // Banco de teste descartável: recria as tabelas com o tamanho de vetor deste teste.
        await using (var command = dataSource.CreateCommand("DROP TABLE IF EXISTS chunks; DROP TABLE IF EXISTS documents;"))
        {
            await command.ExecuteNonQueryAsync();
        }

        var store = new PostgresDocumentStore(dataSource, Options.Create(new AiOptions { EmbeddingDimensions = Dimensions }));
        await store.InitializeAsync(CancellationToken.None);
        return store;
    }

    [PostgresFact]
    public async Task Grava_lista_busca_e_apaga_documentos()
    {
        var store = await CreateStoreAsync();

        var saved = await store.SaveAsync("politicas.pdf", 2, Model,
        [
            new ChunkToStore(1, 0, "home office", new float[] { 1, 0, 0 }),
            new ChunkToStore(2, 1, "reembolso", new float[] { 0, 1, 0 })
        ], CancellationToken.None);

        var listed = Assert.Single(await store.ListAsync(CancellationToken.None));
        Assert.Equal(saved.Id, listed.Id);
        Assert.Equal(2, listed.ChunkCount);

        var results = await store.SearchAsync(new float[] { 0.1f, 0.9f, 0 }, Model, 1, CancellationToken.None);
        var best = Assert.Single(results);
        Assert.Equal("reembolso", best.Content);
        Assert.Equal(2, best.PageNumber);
        Assert.True(best.Score > 0.9);

        Assert.Empty(await store.SearchAsync(new float[] { 0, 1, 0 }, "outro:modelo", 5, CancellationToken.None));

        Assert.True(await store.DeleteAsync(saved.Id, CancellationToken.None));
        Assert.Empty(await store.ListAsync(CancellationToken.None));
        Assert.Empty(await store.SearchAsync(new float[] { 0, 1, 0 }, Model, 5, CancellationToken.None));
    }

    [PostgresFact]
    public async Task Avisa_quando_o_banco_usa_outro_tamanho_de_vetor()
    {
        await CreateStoreAsync();

        var builder = new NpgsqlDataSourceBuilder(Environment.GetEnvironmentVariable(PostgresFactAttribute.Variable));
        builder.UseVector();
        var otherSize = new PostgresDocumentStore(builder.Build(), Options.Create(new AiOptions { EmbeddingDimensions = 768 }));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => otherSize.InitializeAsync(CancellationToken.None));
        Assert.Contains("3 dimensões", error.Message);
    }
}
