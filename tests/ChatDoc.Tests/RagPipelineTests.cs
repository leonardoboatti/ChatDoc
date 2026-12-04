using ChatDoc.Api.Chat;
using ChatDoc.Api.Configuration;
using ChatDoc.Api.Documents;
using ChatDoc.Tests.Fakes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace ChatDoc.Tests;

/// <summary>Testa o fluxo completo (indexar um PDF e perguntar) com modelo e banco falsos.</summary>
public class RagPipelineTests
{
    private const int Dimensions = 64;

    private readonly AiOptions _ai = new() { EmbeddingDimensions = Dimensions };
    private readonly RagOptions _rag = new() { ChunkSize = 300, ChunkOverlap = 50, TopK = 2, Temperature = 0.2f };
    private readonly FakeEmbeddingGenerator _embeddings = new(Dimensions);
    private readonly FakeChatClient _chat = new("Você pode trabalhar de casa duas vezes por semana [1].");
    private readonly InMemoryDocumentStore _store = new();

    private DocumentIngestionService CreateIngestion(IEmbeddingGenerator<string, Embedding<float>>? generator = null) => new(
        new PdfTextExtractor(),
        new TextChunker(Options.Create(_rag)),
        generator ?? _embeddings,
        _store,
        Options.Create(_ai),
        NullLogger<DocumentIngestionService>.Instance);

    private ChatService CreateChat() => new(_embeddings, _chat, _store, Options.Create(_ai), Options.Create(_rag));

    private static byte[] SamplePdf() => TestPdf.Create(
        ["Politica de Home Office", "O trabalho remoto e permitido duas vezes por semana."],
        ["Reembolso de despesas", "O limite mensal para reembolso de internet e de 150 reais."]);

    [Fact]
    public async Task Indexa_o_pdf_com_paginas_trechos_e_modelo()
    {
        var document = await CreateIngestion().IngestAsync("politicas.pdf", SamplePdf(), CancellationToken.None);

        Assert.Equal("politicas.pdf", document.FileName);
        Assert.Equal(2, document.PageCount);
        Assert.Equal(2, document.ChunkCount);
        Assert.Equal(_ai.EmbeddingModelId, document.EmbeddingModel);
        Assert.Equal(2, _embeddings.Inputs.Count);
    }

    [Fact]
    public async Task Pdf_sem_texto_gera_erro_de_documento()
    {
        var emptyPdf = TestPdf.Create([]);

        await Assert.ThrowsAsync<DocumentProcessingException>(() =>
            CreateIngestion().IngestAsync("vazio.pdf", emptyPdf, CancellationToken.None));
    }

    [Fact]
    public async Task Vetor_com_tamanho_diferente_do_banco_gera_erro_claro()
    {
        var wrongSize = new FakeEmbeddingGenerator(Dimensions * 2);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateIngestion(wrongSize).IngestAsync("politicas.pdf", SamplePdf(), CancellationToken.None));

        Assert.Contains("dimensões", error.Message);
    }

    [Fact]
    public async Task Sem_documentos_responde_sem_chamar_o_modelo()
    {
        var answer = await CreateChat().AskAsync("Posso trabalhar de casa?", CancellationToken.None);

        Assert.Equal(ChatService.NoDocumentsAnswer, answer.Answer);
        Assert.Empty(answer.Sources);
        Assert.Equal(0, _chat.Calls);
    }

    [Fact]
    public async Task Pergunta_envia_trechos_numerados_e_devolve_as_fontes()
    {
        await CreateIngestion().IngestAsync("politicas.pdf", SamplePdf(), CancellationToken.None);

        var answer = await CreateChat().AskAsync("Quantos dias posso trabalhar de casa?", CancellationToken.None);

        Assert.Equal("Você pode trabalhar de casa duas vezes por semana [1].", answer.Answer);
        Assert.Equal([1, 2], answer.Sources.Select(s => s.Number));
        Assert.All(answer.Sources, s => Assert.Equal("politicas.pdf", s.FileName));

        var system = _chat.ReceivedMessages[0];
        var user = _chat.ReceivedMessages[1];
        Assert.Equal(ChatRole.System, system.Role);
        Assert.Contains("somente os trechos", system.Text);
        Assert.Contains("[1] (arquivo: politicas.pdf, página", user.Text);
        Assert.Contains("[2] (arquivo: politicas.pdf, página", user.Text);
        Assert.EndsWith("Pergunta: Quantos dias posso trabalhar de casa?", user.Text.TrimEnd());
        Assert.Equal(0.2f, _chat.ReceivedOptions?.Temperature);
    }

    [Fact]
    public async Task Ignora_documentos_indexados_com_outro_modelo()
    {
        await CreateIngestion().IngestAsync("politicas.pdf", SamplePdf(), CancellationToken.None);

        var otherModel = new AiOptions { Provider = AiProvider.OpenAI, EmbeddingDimensions = Dimensions };
        var chat = new ChatService(_embeddings, _chat, _store, Options.Create(otherModel), Options.Create(_rag));

        var answer = await chat.AskAsync("Posso trabalhar de casa?", CancellationToken.None);

        Assert.Equal(ChatService.NoDocumentsAnswer, answer.Answer);
    }
}
