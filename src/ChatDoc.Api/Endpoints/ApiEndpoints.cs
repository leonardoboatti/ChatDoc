using ChatDoc.Api.Chat;
using ChatDoc.Api.Configuration;
using ChatDoc.Api.Documents;
using ChatDoc.Api.Storage;
using Microsoft.Extensions.Options;

namespace ChatDoc.Api.Endpoints;

public sealed record ChatRequest(string? Question);

public sealed record ApiInfo(string Provider, string ChatModel, string EmbeddingModel, string EmbeddingModelId);

public static class ApiEndpoints
{
    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();

    public static void MapApiEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/info", (IOptions<AiOptions> ai) => new ApiInfo(
            ai.Value.Provider.ToString(),
            ai.Value.ChatModel,
            ai.Value.EmbeddingModel,
            ai.Value.EmbeddingModelId));

        api.MapGet("/documents", (IDocumentStore store, CancellationToken ct) => store.ListAsync(ct));

        api.MapPost("/documents", UploadAsync)
            // API sem cookies de autenticação: a proteção antiforgery não se aplica aqui.
            .DisableAntiforgery();

        api.MapDelete("/documents/{id:guid}", async (Guid id, IDocumentStore store, CancellationToken ct) =>
            await store.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

        api.MapPost("/chat", AskAsync);
    }

    private static async Task<IResult> UploadAsync(
        IFormFile? file,
        DocumentIngestionService ingestion,
        IOptions<RagOptions> rag,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return Problem("Envie um arquivo PDF no campo 'file'.");
        }

        var maxBytes = rag.Value.MaxUploadMegabytes * 1024L * 1024L;
        if (file.Length > maxBytes)
        {
            return Problem($"O arquivo passa do limite de {rag.Value.MaxUploadMegabytes} MB.");
        }

        if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return Problem("Apenas arquivos .pdf são aceitos.");
        }

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();

        if (!bytes.AsSpan().StartsWith(PdfSignature))
        {
            return Problem("O arquivo não é um PDF válido.");
        }

        var fileName = Path.GetFileName(file.FileName);
        var document = await ingestion.IngestAsync(fileName, bytes, ct);
        return Results.Created($"/api/documents/{document.Id}", document);
    }

    private static async Task<IResult> AskAsync(
        ChatRequest request,
        ChatService chat,
        IOptions<RagOptions> rag,
        CancellationToken ct)
    {
        var question = request.Question?.Trim();
        if (string.IsNullOrEmpty(question))
        {
            return Problem("Escreva uma pergunta.");
        }

        if (question.Length > rag.Value.MaxQuestionLength)
        {
            return Problem($"A pergunta pode ter no máximo {rag.Value.MaxQuestionLength} caracteres.");
        }

        return Results.Ok(await chat.AskAsync(question, ct));
    }

    private static IResult Problem(string detail) =>
        Results.Problem(detail, statusCode: StatusCodes.Status400BadRequest, title: "Requisição inválida");
}
