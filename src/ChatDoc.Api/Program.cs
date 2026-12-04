using ChatDoc.Api.Ai;
using ChatDoc.Api.Chat;
using ChatDoc.Api.Configuration;
using ChatDoc.Api.Documents;
using ChatDoc.Api.Endpoints;
using ChatDoc.Api.Storage;
using Npgsql;
using Pgvector.Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<AiOptions>()
    .Bind(builder.Configuration.GetSection(AiOptions.SectionName))
    .Validate(o => o.EmbeddingDimensions is > 0 and <= 4096, "Ai:EmbeddingDimensions deve estar entre 1 e 4096.")
    .ValidateOnStart();

builder.Services.AddOptions<RagOptions>()
    .Bind(builder.Configuration.GetSection(RagOptions.SectionName))
    .Validate(o => o.ChunkSize >= 200, "Rag:ChunkSize deve ser de pelo menos 200 caracteres.")
    .Validate(o => o.ChunkOverlap >= 0 && o.ChunkOverlap < o.ChunkSize / 2, "Rag:ChunkOverlap deve ser menor que metade do ChunkSize.")
    .Validate(o => o.TopK is > 0 and <= 20, "Rag:TopK deve estar entre 1 e 20.")
    .ValidateOnStart();

var aiOptions = builder.Configuration.GetSection(AiOptions.SectionName).Get<AiOptions>() ?? new AiOptions();
builder.Services.AddAiProvider(aiOptions);

var connectionString = builder.Configuration.GetConnectionString("ChatDoc")
    ?? throw new InvalidOperationException("Connection string 'ChatDoc' não configurada.");
var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
dataSourceBuilder.UseVector();
builder.Services.AddSingleton(dataSourceBuilder.Build());

builder.Services.AddSingleton<IDocumentStore, PostgresDocumentStore>();
builder.Services.AddSingleton<PdfTextExtractor>();
builder.Services.AddSingleton<TextChunker>();
builder.Services.AddScoped<DocumentIngestionService>();
builder.Services.AddScoped<ChatService>();

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

var app = builder.Build();

app.UseExceptionHandler();
app.MapApiEndpoints();

await app.Services.GetRequiredService<IDocumentStore>().InitializeAsync(CancellationToken.None);

app.Logger.LogInformation(
    "ChatDoc usando {Provider}: chat {ChatModel}, embeddings {EmbeddingModel}",
    aiOptions.Provider, aiOptions.ChatModel, aiOptions.EmbeddingModel);

app.Run();

public partial class Program;
