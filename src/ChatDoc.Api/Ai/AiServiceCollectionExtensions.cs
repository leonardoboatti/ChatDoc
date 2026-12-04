using ChatDoc.Api.Configuration;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OpenAI;

namespace ChatDoc.Api.Ai;

/// <summary>
/// Registra o <see cref="IChatClient"/> e o <see cref="IEmbeddingGenerator{TInput,TEmbedding}"/>
/// do provedor configurado. O resto da aplicação depende apenas dessas abstrações
/// (Microsoft.Extensions.AI), então trocar de provedor é só configuração.
/// </summary>
public static class AiServiceCollectionExtensions
{
    public static IServiceCollection AddAiProvider(this IServiceCollection services, AiOptions options)
    {
        switch (options.Provider)
        {
            case AiProvider.Ollama:
                var endpoint = new Uri(options.Ollama.Endpoint);
                var timeout = TimeSpan.FromSeconds(options.Ollama.TimeoutSeconds);

                services.AddChatClient(_ => new OllamaApiClient(
                    new HttpClient { BaseAddress = endpoint, Timeout = timeout },
                    options.Ollama.ChatModel));

                services.AddEmbeddingGenerator(_ => new OllamaApiClient(
                    new HttpClient { BaseAddress = endpoint, Timeout = timeout },
                    options.Ollama.EmbeddingModel));
                break;

            case AiProvider.OpenAI:
                if (string.IsNullOrWhiteSpace(options.OpenAI.ApiKey))
                {
                    throw new InvalidOperationException(
                        "Provedor OpenAI selecionado sem chave. Defina a variável de ambiente Ai__OpenAI__ApiKey.");
                }

                var client = new OpenAIClient(options.OpenAI.ApiKey);

                services.AddChatClient(client.GetChatClient(options.OpenAI.ChatModel).AsIChatClient());

                // A OpenAI permite escolher o tamanho do vetor; usamos o mesmo do banco.
                services.AddEmbeddingGenerator(client
                    .GetEmbeddingClient(options.OpenAI.EmbeddingModel)
                    .AsIEmbeddingGenerator(options.EmbeddingDimensions));
                break;

            default:
                throw new InvalidOperationException($"Provedor de IA não suportado: {options.Provider}.");
        }

        return services;
    }
}
